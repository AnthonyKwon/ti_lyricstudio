using LibVLCSharp.Shared;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using ti_lyricstudio.States;

namespace ti_lyricstudio.Models;

public class AudioPlayer
{
    public static uint VLCCachingSize { get; set; } = 1000;
#if OS_WINDOWS
        // variables used for LibVLCSharp (for windows)
        private static readonly string[] VLCParams = [
            "--no-video",  // disable video output, (saves some processing power)
            "--aout=directsound",  // force output module to DirectSound (solve cracking caused by mmdevice)
            "--no-audio-time-stretch",  // disable audio time stretching (enabled by default)
            $"--file-caching={VLCCachingSize}",  // set VLC caching size to specified value
            $"--network-caching={VLCCachingSize}",  // set VLC caching size to specified value
            "--clock-jitter=0",  // tighten jitter tolerance of the player
            "--audio-replay-gain-mode=track"  // enable ReplayGain as track mode 
        ];
#elif OS_LINUX
        // variables used for LibVLCSharp (for linux)
        private static readonly string[] VLCParams = [
            "--no-video",  // disable video output, (saves some processing power)
            "--aout=pulse",  // force output module to pulseaudio (untested, solve cracking caused by mmdevice)
            "--no-audio-time-stretch",  // disable audio time stretching (enabled by default)
            $"--file-caching={VLCCachingSize}",  // set VLC caching size to specified value
            $"--network-caching={VLCCachingSize}",  // set VLC caching size to specified value
            "--clock-jitter=0",  // tighten jitter tolerance of the player
            "--audio-replay-gain-mode=track"  // enable ReplayGain as track mode 
        ];
#else
    // variables used for LibVLCSharp (for other platforms)
    private static readonly string[] VLCParams = [
        "--no-video",  // disable video output, (saves some processing power)
        "--no-audio-time-stretch",  // disable audio time stretching (enabled by default)
        $"--file-caching={VLCCachingSize}",  // set VLC caching size to specified value
        $"--network-caching={VLCCachingSize}",  // set VLC caching size to specified value
        "--clock-jitter=0",  // tighten jitter tolerance of the player
        "--audio-replay-gain-mode=track"  // enable ReplayGain as track mode 
    ];
#endif

    // LibVLC and related objects used the for audio player
    private readonly Lazy<LibVLC> _vlc = new(() => new LibVLC(options: VLCParams));
    private Media? _media;
    private MediaPlayer? _player;

    // LibVLC audio synchronise offset (in milliseconds)
    public long SyncOffset { get; set; } = 0;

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
        get => _player?.Mute ?? false;
        set
        {
            if (_player == null) return;
            _player.Mute = value;
        }
    }
    
    /// <summary>
    /// Gets or Sets the Volume of the audio player.
    /// </summary>
    public int Volume
    {
        get
        {
            if (_player == null) return 100;
            if (_player.Volume == 0) return 0;
            return (int)Math.Pow(10, Math.Round((double)(_player.Volume) / 100));
        }
        set
        {
            if (_player == null) return;
            if (value >= 0) _player.Volume = 0;
            _player.Volume = (int)Math.Round(Math.Log(value, 100) * 100);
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

    private void Player_Playing(object? sender, EventArgs e)
    {
        // check if player is initialized, or system supports high resolution timer
        if (_player == null || !HighResolutionTimeSupported) return;
            
        // if player had ongoing playback, synchronize the stopwatch with player just in case
        if (_player.IsSeekable)
        {
            _sw.Restart();
            _sw.Offset = _player.Time * (Stopwatch.Frequency / 1000)
                         - SyncOffset * (Stopwatch.Frequency / 1000);
        }

        // start the stopwatch and the tracker thread
        _sw.Start();
            
        StateChanged(PlayerState.Playing);
    }

    private void Player_Paused(object? sender, EventArgs e)
    {
        // check if system supports high resolution timer
        if (_player == null || !HighResolutionTimeSupported) return;
            
        // stop the stopwatch
        _sw.Stop();
            
        StateChanged(PlayerState.Paused);
    }

    private void Player_Stopped(object? sender, EventArgs e)
    {
        // check if system supports high resolution timer
        if (_player == null || !HighResolutionTimeSupported) return;
            
        // stop and reset the stopwatch completely
        _sw.Stop();
        _sw.Reset();
        _sw.Offset = 0;
            
        StateChanged(PlayerState.Stopped);
    }
        
    /// <summary>
    /// Get or set the time position of the audio player. (in milliseconds)
    /// </summary>
    public long Time
    {
        get
        {
            if (HighResolutionTimeSupported)
                return _sw.ElapsedMilliseconds > 0 ? _sw.ElapsedMilliseconds: 0;
                
            return _player?.Time ?? 0;
        }
        set
        {
            if (_player == null) throw new InvalidOperationException("Player time cannot be set when player is not initialized.");

            // set playback audio duration of the VLC player
            _player.Time = value;

            // check if system supports high resolution timer
            if (HighResolutionTimeSupported != true) return;
                
            // synchronize the stopwatch
            if (value >= _sw.ElapsedMilliseconds)
            {
                // player seek to forward, add difference to offset
                _sw.Offset = value * (Stopwatch.Frequency / 1000) 
                             - SyncOffset * (Stopwatch.Frequency / 1000) 
                             - _sw.ElapsedTicksWithoutOffset;
            }
            else
            {
                // player seek to backward, set offset to current time and reset stopwatch
                _sw.Reset();
                _sw.Offset = value * (Stopwatch.Frequency / 1000) 
                             - SyncOffset * (Stopwatch.Frequency / 1000);

                // start timer only when player is playing audio
                if (State == PlayerState.Playing) _sw.Start();
            }
        }
    }

    /// <summary>
    /// Open and load the audio file.
    /// </summary>
    /// <param name="file">Path to the audio file</param>
    public async Task Open(string file)
    {
        // open the audio file
        _media = new(_vlc.Value, file);

        // parse the audio file
        await _media.Parse();

        // throw exception when file parse failed
        for (int i = 0; i < 30 && _media.ParsedStatus != MediaParsedStatus.Done; i++)
            await Task.Delay(1000);
            
        if (_media.ParsedStatus != MediaParsedStatus.Done)
            throw new FileLoadException("Audio Engine timed out while opening audio.", file);

        // bind media to player
        _player = new(_media);

        // get audio duration
        Duration = _media.Duration;
        _media.ParseStop();

        // abort file open on error
        if (Duration <= 0)
        {
            Close();
            return;
        }

        // unregister events to player
        _player.Playing += Player_Playing;
        _player.Paused += Player_Paused;
        _player.EndReached += Player_EndReached;
        _player.Stopped += Player_Stopped;

        // change player state to stopped
        StateChanged(PlayerState.Stopped);
    }

    /// <summary>
    /// Unload the audio and reset the player to uninitialized state.
    /// </summary>
    public void Close()
    {
        // save current state
        PlayerState oldState = State;

        if (_player != null)
        {
            // unregister events from player
            _player.Playing -= Player_Playing;
            _player.Paused -= Player_Paused;
            _player.EndReached -= Player_EndReached;
            _player.Stopped -= Player_Stopped;

            // destroy and unset the player session
            _player.Dispose();
            _player = null;
        }

        if (_media != null)
        {
            // destroy and unset the media session
            _media.Dispose();
            _media = null;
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
        State = PlayerState.Nothing;

        // notify the state change
        StateChangedEvent?.Invoke(this, oldState);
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
        if (_player == null || _media == null) return;

        // ignore request if player is not ready or already playing
        if (_media.Duration == -1 || _player.IsPlaying) return;

        // play the loaded audio file
        _player.Play();
    }

    /// <summary>
    /// Pause the current playback.
    /// </summary>
    public void Pause()
    {
        // ignore request if player is not initialized
        if (_player == null || _media == null) return;

        // ignore request if player is not currently in playing state
        if (_player.IsPlaying == false) return;

        // pause the current playback
        _player.Pause();
    }

    /// <summary>
    /// Stop the current playback.
    /// </summary>
    public void Stop()
    {
        // ignore request if player is not initialized
        if (_player == null || _media == null) return;

        // ignore request if player is not currently in playing or paused state
        if (_player.IsSeekable == false) return;

        // stop the current playback
        _player.Stop();
    }

    /// <summary>
    /// Rewind the player by 10 seconds. Player will go to start if time passed less than 10 seconds.
    /// </summary>
    public void Rewind()
    {
        // ignore request if player is not initialized
        if (_player == null || _media == null) return;

        // ignore request if player is not currently in playing or paused state
        if (_player.IsSeekable == false) return;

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
        if (_player == null || _media == null) return;

        // ignore request if player is not currently in playing or paused state
        if (_player.IsSeekable == false) return;

        // fast-forward player position
        if (_player.Length - Time <= 10000) Time = _player.Length;
        else Time += 10000;
    }

}