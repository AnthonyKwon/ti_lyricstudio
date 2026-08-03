using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Codecs.FFMpeg;
using SoundFlow.Components;
using SoundFlow.Enums;
using SoundFlow.Modifiers;
using SoundFlow.Providers;
using SoundFlow.Structs;
using ti_lyricstudio.States;

namespace ti_lyricstudio.Models;

public class AudioPlayer
{
    // SoundFlow and related objects used the for audio player
    private readonly MiniAudioEngine _engine = new();
    private readonly FFmpegCodecFactory _ffmpeg = new();
    private StreamDataProvider? _provider;
    private SoundPlayer? _player;
    private AudioPlaybackDevice? _device;
    private FileStream? _file;

    // Get or set synchronise offset. (in milliseconds)
    private static long SyncOffset => AppConfig.Data.Player.SyncOffset;

    // workaround: use separate Stopwatch timer to track playback audio duration
    //     update speed of the libVLCsharp is slow, which makes not appropriate for tracking time.
    private readonly OffsetStopwatch _sw = new();

    /// <summary>
    /// Get the audio duration of the audio player. (in milliseconds)
    /// </summary>
    public long Duration { get; private set; } = -1;

    /// <summary>
    /// Indicates whether the system supports high-resolution solution to track playback audio duration.<br/>
    /// If it does not, it will retrieve time directly from player which is slow and unreliable.
    /// </summary>
    public static bool HighResolutionTimeSupported => Stopwatch.IsHighResolution;

    // current state of the audio player
    public PlayerState State { get; private set; } = PlayerState.Nothing;

    /// <summary>
    /// Gets or sets the Mute state of the audio player.
    /// </summary>
    public bool Mute
    {
        get => _player?.Mute ?? AppConfig.Data.Player.Mute;
        set
        {
            if (_player == null) return;
            _player.Mute = value;
            AppConfig.Data.Player.Mute = value;
        }
    }
    
    /// <summary>
    /// Gets or Sets the Volume of the audio player.
    /// </summary>
    public int Volume
    {
        get
        {
            if (_player == null) return AppConfig.Data.Player.Volume;
            return (int)Math.Floor(_player.Volume * 100);
        }
        set
        {
            if (_player == null) return;
            _player.Volume = (float)value / 100;
            AppConfig.Data.Player.Volume = value;
        }
    }

    /// <summary>
    /// Media playing state of the player has changed<br/>
    /// Previous <see cref="PlayerState"/> is provided as parameter.
    /// </summary>
    public event EventHandler<PlayerState>? StateChangedEvent;
    private void StateChanged(PlayerState newState)
    {
        // store old state to variable
        PlayerState oldState = State;

        // change the player state to new one
        State = newState;

        // raise the player state changed event with old state
        StateChangedEvent?.Invoke(this, oldState);
    }
        
    /// <summary>
    /// Get or set the time position of the audio player(in milliseconds).
    /// </summary>
    public long Time
    {
        get => (long)(_player?.Time * 1000 ?? 0f);
        set
        {
            if (_player == null) throw new InvalidOperationException("Player time cannot be set when player is not initialized.");

            // set playback audio duration of the VLC player
            _player.Seek((float)value / 1000);
        }
    }

    public AudioPlayer()
    {
        // register FFmpeg as codec
        _engine.RegisterCodecFactory(_ffmpeg);
    }

    /// <summary>
    /// Open and load the audio file.
    /// </summary>
    /// <param name="file">Path to the audio file</param>
    public async Task Open(string file)
    {
        // open the audio stream and get audio format
        _file = new FileStream(file, FileMode.Open, FileAccess.Read);
        var decoder = _engine.CreateDecoder(_file, out AudioFormat audioFormat);
        decoder.Dispose();
        _file.Seek(0, SeekOrigin.Begin);
        Console.WriteLine($"Audio Format: {audioFormat}");
        
        // get audio device for playback
        //TODO: make playback device selectable
        _engine.UpdateAudioDevicesInfo();
        var defaultDevice = _engine.PlaybackDevices.FirstOrDefault(x => x.IsDefault);
        
        // set fallback supported format as playback device's first format
        //TODO: this is heavily unreliable, implement proper method
        AudioFormat supportedFormat = new AudioFormat
        {
            Channels = (int)defaultDevice.SupportedDataFormats[0].Channels,
            Format = SampleFormat.F32,
            Layout = (ChannelLayout)defaultDevice.SupportedDataFormats[0].Channels,
            SampleRate = (int)defaultDevice.SupportedDataFormats[0].SampleRate
        };
        
        // check if device supports audio sample rate
        foreach (var f in defaultDevice.SupportedDataFormats)
        {
            Console.WriteLine($"Supported Format: {f}");
            if (f.SampleRate != audioFormat.SampleRate) continue;
            supportedFormat = new AudioFormat
            {
                Channels = (int)f.Channels,
                Format = SampleFormat.F32,
                Layout = (ChannelLayout)f.Channels,
                SampleRate = (int)f.SampleRate
            };
            break;
        }
        Console.WriteLine($"Player Format: {supportedFormat}");
        
        // initialize audio engine and player
        _device = _engine.InitializePlaybackDevice(defaultDevice, supportedFormat);
        _provider = new StreamDataProvider(_engine, supportedFormat, _file);
        _player = new(_engine, supportedFormat, _provider);
        
        // create resampler to match playback speed
        var resampler = new ResamplerModifier
        {
            ResampleFactor = (float)audioFormat.SampleRate / supportedFormat.SampleRate
        };
        _player.AddModifier(resampler);
        Console.WriteLine($"Resampler: {resampler.ResampleFactor}");

        // set duration of the current audio
        Duration = (long)Math.Floor(_player.Duration * 1000);

        // register player to mixer
        _device.MasterMixer.AddComponent(_player);
        _device.Start();

        // change player state to stopped
        StateChanged(PlayerState.Stopped);
    }

    /// <summary>
    /// Unload the audio and reset the player to uninitialized state.
    /// </summary>
    public void Close()
    {
        if (_player != null)
        {
            // destroy and unset the player session
            _player.Dispose();
            _player = null;
        }
        
        if (_provider != null)
        {
            // destroy and unset the player session
            _provider.Dispose();
            _provider = null;
        }
        
        if (_device != null)
        {
            //
            if (_device.IsRunning) _device.Stop();

            // destroy and unset the player session
            _device.Dispose();
            _device = null;
        }

        if (_file != null)
        {
            // destroy and unset the player session
            _file.Dispose();
            _file = null;
        }

        // check if system supports high resolution timer
        if (HighResolutionTimeSupported)
        {
            // stop and reset the stopwatch completely
            _sw.Stop();
            _sw.Reset();
            _sw.Offset = 0;
        }

        // reset the duration
        Duration = -1;

        // change player state to not ready
        StateChanged(PlayerState.Nothing);
    }

    // workaround: VLC goes to EndReached state when playback is finished.
    //     As VLC tends to do nothing until MediaPlayer.Stop() called,
    //     we will stop automatically when player fired EndReached event.
    private void Player_EndReached(object? sender, EventArgs e)
    {
        // workaround: VLC stalls when MediaPlayer.Stop() runs on it's own thread,
        //     so we need to run this on separate thread.
        Task.Run(() => _player?.Stop());
    }

    /// <summary>
    /// Play the loaded audio file.
    /// </summary>
    public void Play()
    {
        // ignore request if player is not initialized
        if (_player == null) return;

        // ignore request if player is not ready or already playing
        if (_player.State == PlaybackState.Playing) return;

        // play the loaded audio file
        _player.Play();
        
        // change player state to playing
        StateChanged(PlayerState.Playing);
    }

    /// <summary>
    /// Pause the current playback.
    /// </summary>
    public void Pause()
    {
        // ignore request if player is not initialized
        if (_player == null) return;

        // ignore request if player is not currently in playing state
        if (_player.State == PlaybackState.Stopped) return;

        // pause the current playback
        _player.Pause();
        
        // change player state to paused
        StateChanged(PlayerState.Paused);
    }

    /// <summary>
    /// Stop the current playback.
    /// </summary>
    public void Stop()
    {
        // ignore request if player is not initialized
        if (_player == null) return;

        // ignore request if player is not currently in playing or paused state
        if (_player.State == PlaybackState.Stopped) return;

        // stop the current playback
        _player.Stop();
        
        // change player state to stopped
        StateChanged(PlayerState.Stopped);
    }

    /// <summary>
    /// Rewind the player by 10 seconds. Player will go to start if time passed less than 10 seconds.
    /// </summary>
    public void Rewind()
    {
        // ignore request if player is not initialized
        if (_player == null) return;

        // ignore request if player is not currently in playing or paused state
        if (_player.State == PlaybackState.Stopped) return;

        // rewind player audio duration
        if (_player.Time <= 10000) Time = 0;
        else Time -= 10000;
    }

    /// <summary>
    /// Fast-forward the player by 10 seconds. Player will go to end if time left less than 10 seconds.
    /// </summary>
    public void FastForward()
    {
        // ignore request if player is not initialized
        if (_player == null) return;

        // ignore request if player is not currently in playing or paused state
        if (_player.State == PlaybackState.Stopped) return;

        // fast-forward player position
        if (Duration - Time <= 10000) Time = Duration;
        else Time += 10000;
    }

}