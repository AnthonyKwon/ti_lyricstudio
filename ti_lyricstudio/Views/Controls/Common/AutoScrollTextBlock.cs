using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace ti_lyricstudio.Views.Controls;

public class AutoScrollTextBlock : TemplatedControl
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<AutoScrollTextBlock, string?>(nameof(Text));
    
    public static readonly StyledProperty<TextAlignment> TextAlignmentProperty =
        AvaloniaProperty.Register<AutoScrollTextBlock, TextAlignment>(nameof(TextAlignment), defaultValue: TextAlignment.Left);

    public static readonly StyledProperty<bool> AlwaysAutoScrollProperty =
        AvaloniaProperty.Register<AutoScrollTextBlock, bool>(nameof(AlwaysAutoScroll), defaultValue: false);

    public static readonly StyledProperty<double> ScrollSpeedProperty =
        AvaloniaProperty.Register<AutoScrollTextBlock, double>(nameof(ScrollSpeed), defaultValue: 30.0);

    public static readonly StyledProperty<TimeSpan> PauseDurationProperty =
        AvaloniaProperty.Register<AutoScrollTextBlock, TimeSpan>(nameof(PauseDuration), defaultValue: TimeSpan.FromSeconds(2.5));
    
    public static readonly StyledProperty<bool> IsScrollActiveProperty =
        AvaloniaProperty.Register<AutoScrollTextBlock, bool>(nameof(IsScrollActive), defaultValue: false);

    public static readonly StyledProperty<double> OverflowWidthProperty =
        AvaloniaProperty.Register<AutoScrollTextBlock, double>(nameof(OverflowWidth), defaultValue: 0.0);

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public TextAlignment TextAlignment
    {
        get => GetValue(TextAlignmentProperty);
        set => SetValue(TextAlignmentProperty, value);
    }

    public bool AlwaysAutoScroll
    {
        get => GetValue(AlwaysAutoScrollProperty);
        set => SetValue(AlwaysAutoScrollProperty, value);
    }

    public double ScrollSpeed
    {
        get => GetValue(ScrollSpeedProperty);
        set => SetValue(ScrollSpeedProperty, value);
    }

    public TimeSpan PauseDuration
    {
        get => GetValue(PauseDurationProperty);
        set => SetValue(PauseDurationProperty, value);
    }

    public bool IsScrollActive
    {
        get => GetValue(IsScrollActiveProperty);
        set => SetValue(IsScrollActiveProperty, value);
    }

    public double OverflowWidth
    {
        get => GetValue(OverflowWidthProperty);
        set => SetValue(OverflowWidthProperty, value);
    }

    private enum ScrollState { Idle, ScrollingForward, PausingAtEnd, ScrollingBack, PausingAtStart }

    private ScrollViewer? _scrollViewer;
    private Panel? _content;
    private TextBlock? _text;
    private DispatcherTimer? _timer;
    private ScrollState _state = ScrollState.Idle;
    private DateTime _lastTick;
    private TimeSpan _pauseElapsed;

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        // Don't let the inner ScrollViewer handle wheel events;
        // let them bubble up to the parent (e.g. EditorScroll).
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
        _content = e.NameScope.Find<Panel>("PART_Content");
        _text = e.NameScope.Find<TextBlock>("PART_Text");

        if (_scrollViewer == null) return;

        _scrollViewer.SizeChanged += (_, _) =>
        {
            if (_content != null)
                _content.MinWidth = _scrollViewer.Viewport.Width;
            EvaluateScroll();
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TextProperty)
        {
            // Reset scroll state when text changes (e.g. ItemsRepeater recycling)
            StopTimer();
            if (_scrollViewer != null)
                _scrollViewer.Offset = new Vector(0, _scrollViewer.Offset.Y);
            if (_text != null)
                _text.Margin = new Thickness(0);

            // Force re-measure with new text, then evaluate after layout completes
            _text?.InvalidateMeasure();
            Dispatcher.UIThread.Post(EvaluateScroll, DispatcherPriority.Background);
        }
        else if (change.Property == IsScrollActiveProperty)
        {
            if (!IsScrollActive && !AlwaysAutoScroll)
            {
                StopTimer();
                if (_scrollViewer != null)
                    _scrollViewer.Offset = new Vector(0, _scrollViewer.Offset.Y);
            }
            else
            {
                Dispatcher.UIThread.Post(EvaluateScroll, DispatcherPriority.Background);
            }
        }
        else if (change.Property == OverflowWidthProperty)
        {
            Dispatcher.UIThread.Post(EvaluateScroll, DispatcherPriority.Background);
        }
    }

    private double GetMaxOffset()
    {
        if (_scrollViewer == null)
            return 0;

        return Math.Max(0, _scrollViewer.Extent.Width - _scrollViewer.Viewport.Width);
    }

    private void EvaluateScroll()
    {
        // ignore when textblock is not valid
        if (_scrollViewer == null || _text == null || _content == null) return;

        double viewportWidth = _scrollViewer.Viewport.Width;

        // Get natural text width by subtracting any margins we previously applied
        double textWidth = _text.DesiredSize.Width - _text.Margin.Left - _text.Margin.Right;
        
        // threshold to allow text to be clipped
        double threshold = 5.0d;

        // Text is visually centered via left margin, so its right edge is at
        // (viewport + textWidth) / 2. It overlaps the overflow area when
        // textWidth > viewport - 2 * OverflowWidth.
        bool textOverflowed = TextAlignment switch
        {
            TextAlignment.Center => textWidth > viewportWidth - (2 * OverflowWidth) + threshold,
            _ => textWidth > viewportWidth - OverflowWidth + threshold
        };
        
        // get offset of the text based on the alignment
        double textOffset = TextAlignment switch
        {
            TextAlignment.Center => Math.Max(0, (viewportWidth - textWidth) / 2),
            TextAlignment.Right => Math.Max(0, viewportWidth - OverflowWidth - textWidth),
            _ => 0
        };

        // Extend scrollable area via right margin; apply margins
        // (setting the same value is a no-op and won't trigger layout)
        double rightMargin = textOverflowed ? OverflowWidth : 0;
        _text.Margin = new Thickness(textOffset, 0, rightMargin, 0);

        // Decide based on naturalOverflow directly — GetMaxOffset() may be stale
        // until layout processes the margin change, but OnTick always reads fresh.
        bool shouldScroll = AlwaysAutoScroll || (textOverflowed && IsScrollActive);

        if (!shouldScroll)
        {
            StopTimer();
            _scrollViewer.Offset = new Vector(0, _scrollViewer.Offset.Y);
        }
        else
        {
            StartTimer();
        }
    }

    private void StartTimer()
    {
        if (_timer != null && _timer.IsEnabled)
            return;

        _state = ScrollState.PausingAtStart;
        _pauseElapsed = TimeSpan.Zero;
        _lastTick = DateTime.UtcNow;

        _timer ??= new DispatcherTimer { Interval = TimeSpan.FromTicks(333333) };
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void StopTimer()
    {
        _timer?.Stop();
        _state = ScrollState.Idle;
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_scrollViewer == null) return;

        var now = DateTime.UtcNow;
        double elapsed = (now - _lastTick).TotalSeconds;
        _lastTick = now;

        double maxOffset = GetMaxOffset();
        double absoluteSpeed = maxOffset * (ScrollSpeed / 100);

        switch (_state)
        {
            case ScrollState.ScrollingForward:
            {
                double newX = _scrollViewer.Offset.X + absoluteSpeed * elapsed;
                if (newX >= maxOffset)
                {
                    newX = maxOffset;
                    _state = ScrollState.PausingAtEnd;
                    _pauseElapsed = TimeSpan.Zero;
                }
                _scrollViewer.Offset = new Vector(newX, _scrollViewer.Offset.Y);
                break;
            }
            case ScrollState.PausingAtEnd:
            {
                _pauseElapsed += TimeSpan.FromSeconds(elapsed);
                if (_pauseElapsed >= PauseDuration)
                    _state = ScrollState.ScrollingBack;
                break;
            }
            case ScrollState.ScrollingBack:
            {
                double newX = _scrollViewer.Offset.X - absoluteSpeed * elapsed;
                if (newX <= 0)
                {
                    newX = 0;
                    _state = ScrollState.PausingAtStart;
                    _pauseElapsed = TimeSpan.Zero;
                }
                _scrollViewer.Offset = new Vector(newX, _scrollViewer.Offset.Y);
                break;
            }
            case ScrollState.PausingAtStart:
            {
                _pauseElapsed += TimeSpan.FromSeconds(elapsed);
                if (_pauseElapsed >= PauseDuration)
                    _state = ScrollState.ScrollingForward;
                break;
            }
        }
    }
}