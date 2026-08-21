using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;
using System;

namespace ti_lyricstudio
{
    public class CustomBackgroundDrawOperation : ICustomDrawOperation
    {
        public Rect Bounds => _bounds;
        private readonly Rect _bounds;
        private readonly SKBitmap? _artwork;
        private readonly float _renderScale;
        private readonly float _offset;
        private SKImage? _cache;

        // frame of the reference animation the composition is frozen at. _offset nudges it.
        // if the animation is ever restored, this becomes elapsed time expressed in frames.
        private const float BasePose = 420f;

        // blur sigma at full resolution — scales proportionally with render scale
        private const float BlurSigma = 100f;

        // saturation and brightness multiplier, applied once to the blurred result.
        // brightness is dimmed below 1 to leave the lyric text room to read against.
        private const float sat = 2.75f;
        private const float brightness = 0.78f;

        // twist strength, applied to the whole composition about the centre of the viewport
        private const float TwistAngle = -3.25f;

        // sprite sizes as a fraction of the viewport's short side, and their rotations in
        // radians per frame. the differing rates are what keep the copies out of lockstep.
        private static readonly float[] SpriteScales = { 1.25f, 0.80f, 0.50f, 0.25f };
        private static readonly float[] SpriteRates = { 0.003f, -0.008f, -0.006f, 0.004f };

        // SkSL radial twist shader
        private const string TwistSkSL = @"
            in fragmentProcessor image;
            uniform float2 center;
            uniform float  radius;
            uniform float  angle;

            half4 main(float2 coord) {
                float2 c = coord - center;
                float dist = length(c);
                if (dist < radius) {
                    float t = (radius - dist) / radius;
                    float a = -(t * t * angle);
                    float sinA = sin(a);
                    float cosA = cos(a);
                    c = float2(c.x * cosA - c.y * sinA, c.x * sinA + c.y * cosA);
                }
                return sample(image, c + center);
            }
        ";

        // check if twist effect compiled successfully
        private static SKRuntimeEffect? _twistEffect;
        private static bool _twistEffectFailed;

        private static SKRuntimeEffect? GetTwistEffect()
        {
            if (_twistEffectFailed) return null;
            if (_twistEffect != null) return _twistEffect;

            _twistEffect = SKRuntimeEffect.Create(TwistSkSL, out _);
            if (_twistEffect == null) _twistEffectFailed = true;
            return _twistEffect;
        }

        private readonly Action<bool>? _onIsDarkChanged;

        /// <param name="renderScale">
        /// Fraction of viewport resolution to render at (1.0 = full, 0.25 = quarter).
        /// Blur sigma scales proportionally so the visual result stays consistent.
        /// </param>
        public CustomBackgroundDrawOperation(Rect bounds, SKBitmap? artwork, float renderScale = 1f, float offset = 0f,
            Action<bool> onIsDarkChanged = null)
        {
            _bounds = bounds;
            _artwork = artwork;
            _renderScale = Math.Clamp(renderScale, 0.01f, 1f);
            _offset = offset;
            _onIsDarkChanged = onIsDarkChanged;
        }

        public void Dispose() => _cache?.Dispose();

        public bool Equals(ICustomDrawOperation? other) =>
            other is CustomBackgroundDrawOperation op &&
            (_cache != null && op._cache == _cache ||
             op._bounds == _bounds && op._artwork == _artwork && op._offset == _offset && op._renderScale == _renderScale);

        public bool HitTest(Point p) => false;

        public void Render(ImmediateDrawingContext context)
        {
            ISkiaSharpApiLeaseFeature? feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (feature == null) return;

            using ISkiaSharpApiLease lease = feature.Lease();
            SKCanvas canvas = lease.SkCanvas;

            int w = (int)_bounds.Width;
            int h = (int)_bounds.Height;
            if (w <= 0 || h <= 0) return;
            if (_cache == null && _artwork == null) return;

            // render cached background (if available)
            if (_cache != null)
            {
                RenderCache(canvas, w, h);
                return;
            }

            GRContext? grContext = lease.GrContext;

            double? luminance = null;
            if (grContext != null)
                luminance = RenderGpu(canvas, grContext, w, h);
            else
                luminance = RenderCpuFallback(canvas, w, h);

            // ignore when luminance is not correctly set
            if (luminance == null) return;

            // set dark mode scheme by luminance
            var dark = luminance <= 128;
            _onIsDarkChanged?.Invoke(dark);
        }

        private void RenderCache(SKCanvas canvas, int w, int h)
        {
            canvas.DrawImage(_cache, new SKRect(0, 0, w, h));
        }

        private double? RenderGpu(SKCanvas canvas, GRContext grContext, int w, int h)
        {
            int rw = Math.Max(1, (int)(w * _renderScale));
            int rh = Math.Max(1, (int)(h * _renderScale));
            float blurSigma = BlurSigma * _renderScale;

            // ---- pass 1: the artwork copies, composited sharp and ungraded ----
            using SKSurface? spriteSurface = SKSurface.Create(grContext, false, new SKImageInfo(rw, rh));
            if (spriteSurface == null) return null;

            SKCanvas off = spriteSurface.Canvas;

            // the copies are square and rotate, so they do not reliably cover the corners
            // of a square viewport on their own — fill first so nothing shows through.
            off.Clear(AverageColor(_artwork!));

            float cx = rw * 0.5f;
            float cy = rh * 0.5f;
            float side = Math.Min(rw, rh);
            float frames = BasePose + _offset;

            for (int i = 0; i < SpriteScales.Length; i++)
            {
                float rot = SpriteRates[i] * frames;
                float size = side * SpriteScales[i];

                float px = cx;
                float py = cy;
                switch (i)
                {
                    case 1:
                        px = rw / 2.5f;
                        py = rh / 2.5f;
                        break;
                    case 2:
                        px = cx + side * 0.25f * (float)Math.Cos(rot * 0.75f);
                        py = cy + side * 0.25f * (float)Math.Sin(rot * 0.75f);
                        break;
                    case 3:
                        px = cx + side * 0.05f + side * 0.25f * (float)Math.Cos(rot * 0.75f);
                        py = cy + side * 0.05f + side * 0.25f * (float)Math.Sin(rot * 0.75f);
                        break;
                }

                DrawSprite(off, _artwork!, px, py, size, rot * 180f / (float)Math.PI);
            }

            using SKImage composite = spriteSurface.Snapshot();

            // ---- pass 2: twist the whole composition, then blur it, then saturate it ----
            using SKSurface? finalSurface = SKSurface.Create(grContext, false, new SKImageInfo(rw, rh));
            if (finalSurface == null) return null;

            using SKColorFilter satFilter = SKColorFilter.CreateColorMatrix(ColorMatrix());
            using SKImageFilter blur = SKImageFilter.CreateBlur(blurSigma, blurSigma);
            using SKImageFilter blurThenSaturate = SKImageFilter.CreateColorFilter(satFilter, blur);
            using SKShader compositeShader = composite.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp);

            SKShader? twisted = null;
            SKRuntimeEffect? effect = GetTwistEffect();
            if (effect != null)
            {
                SKRuntimeEffectUniforms uniforms = new(effect);
                uniforms["center"] = new[] { cx, cy };
                // reach past the corners so no part of the viewport escapes the twist
                uniforms["radius"] = (float)Math.Sqrt(rw * (double)rw + rh * (double)rh) * 0.68f;
                uniforms["angle"] = TwistAngle;

                SKRuntimeEffectChildren children = new(effect);
                children["image"] = compositeShader;

                twisted = effect.ToShader(false, uniforms, children);
            }

            // if the shader failed to compile, still blur and saturate so the background
            // degrades to an untwisted wash rather than disappearing
            using (SKPaint gradePaint = new()
                   {
                       Shader = twisted ?? compositeShader,
                       ImageFilter = blurThenSaturate
                   })
            {
                finalSurface.Canvas.DrawRect(0, 0, rw, rh, gradePaint);
            }

            twisted?.Dispose();

            using SKImage result = finalSurface.Snapshot();
            canvas.DrawImage(result, new SKRect(0, 0, w, h));

            // save result to cache
            _cache = result.ToRasterImage();

            // calculate luminance from cached image
            using var bitmap = SKBitmap.FromImage(_cache);
            var color = AverageColor(bitmap);
            return 0.2126 * color.Red +
                   0.7152 * color.Green +
                   0.0722 * color.Blue;
        }

        private double? RenderCpuFallback(SKCanvas canvas, int w, int h)
        {
            SKColor color = AverageColor(_artwork!);
            using SKPaint paint = new() { Color = color };
            canvas.DrawRect(0, 0, w, h, paint);

            // calculate luminance from color
            return 0.2126 * color.Red +
                   0.7152 * color.Green +
                   0.0722 * color.Blue;
        }

        private static SKColor AverageColor(SKBitmap bitmap)
        {
            SKColor[] pixels = bitmap.Pixels;
            long r = 0, g = 0, b = 0;
            foreach (SKColor c in pixels) { r += c.Red; g += c.Green; b += c.Blue; }
            int n = pixels.Length;
            return new SKColor((byte)(r / n), (byte)(g / n), (byte)(b / n));
        }

        // saturation matrix, scaled by brightness so it dims proportionally
        // rather than crushing every channel by a fixed offset
        private static float[] ColorMatrix()
        {
            float k = brightness;

            return new[]
            {
                k * (0.213f + 0.787f * sat), k * (0.715f - 0.715f * sat), k * (0.072f - 0.072f * sat), 0f, 0f,
                k * (0.213f - 0.213f * sat), k * (0.715f + 0.285f * sat), k * (0.072f - 0.072f * sat), 0f, 0f,
                k * (0.213f - 0.213f * sat), k * (0.715f - 0.715f * sat), k * (0.072f + 0.928f * sat), 0f, 0f,
                0f, 0f, 0f, 1f, 0f
            };
        }

        private static void DrawSprite(SKCanvas canvas, SKBitmap source,
            float centerX, float centerY, float size, float rotationDeg)
        {
            SKRect dest = new(
                centerX - size * 0.5f, centerY - size * 0.5f,
                centerX + size * 0.5f, centerY + size * 0.5f);

            using SKPaint paint = new() { FilterQuality = SKFilterQuality.Low };

            canvas.Save();
            canvas.RotateDegrees(rotationDeg, centerX, centerY);
            canvas.DrawBitmap(source, dest, paint);
            canvas.Restore();
        }
    }
}
