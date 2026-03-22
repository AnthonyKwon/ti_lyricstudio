using LibVLCSharp.Shared;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using ti_Lyricstudio.States;

namespace ti_Lyricstudio.Models
{
    public class AudioPlayer : IAudioPlayer
    {
        public static uint VLCCachingSize { get; set; } = 1000;
#if OS_WINDOWS
        // variables used for LibVLCSharp (for windows)
        private static readonly string[] vlcParams = [
            "--no-video",  // disable video output, (saves some processing power)
            "--aout=directsound",  // force output module to directsound (solve cracking caused by mmdevice)
            "--no-audio-time-stretch",  // disable audio time stretching (enabled by default)
            $"--file-caching={VLCCachingSize}",  // set VLC caching size to specified value
            $"--network-caching={VLCCachingSize}",  // set VLC caching size to specified value
            "--clock-jitter=0",  // tighten jitter tolerance of the player
            "--audio-replay-gain-mode=track"  // enable ReplayGain as track mode 
        ];
#elif OS_LINUX
        // variables used for LibVLCSharp (for linux)
        private static readonly string[] vlcParams = [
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
        private static readonly string[] vlcParams = [
            "--no-video",  // disable video output, (saves some processing power)
            "--no-audio-time-stretch",  // disable audio time stretching (enabled by default)
            $"--file-caching={VLCCachingSize}",  // set VLC caching size to specified value
            $"--network-caching={VLCCachingSize}",  // set VLC caching size to specified value
            "--clock-jitter=0",  // tighten jitter tolerance of the player
            "--audio-replay-gain-mode=track"  // enable ReplayGain as track mode 
        ];
#endif

        // path to the audio file
        private string? filePath;

        // LibVLC and related objects used the for audio player
        private readonly Lazy<LibVLC> vlc = new(() => new LibVLC(options: vlcParams));
        private Media? media;
        private MediaPlayer? player;

        // LibVLC audio synchronise offset (in milliseconds)
        public long SyncOffset { get; set; } = 0;

        // workaround: use separate Stopwatch timer to track playback audio duration
        //     update speed of the libVLCsharp is slow, which makes not appropriate for tracking time.
        private readonly OffsetStopwatch _sw = new();

        /// <summary>
        /// Get the audio duration of the audio player. (in milliseconds)
        /// </summary>
        public long Duration { get => _duration; }
        private long _duration = -1;

        /// <summary>
        /// Indicates whether the system supports high-resolution solution to track playback audio duration.<br/>
        /// If does not, it will retrieve time directly from player which is slow and unreliable.
        /// </summary>
        public static bool HighResolutionTimeSupported { get => Stopwatch.IsHighResolution; }

        // current state of the audio player
        public PlayerState State { get => _state; }
        private PlayerState _state = PlayerState.Nothing;

        /// <summary>
        /// Media playing state of the player has changed<br/>
        /// Previous <see cref="PlayerState"/> is provided as parameter.
        /// </summary>
        public event EventHandler<PlayerState>? PlayerStateChangedEvent;
        private void PlayerStateChanged(PlayerState newState)
        {
            // save old state to variable temporary
            PlayerState oldState = _state;

            // change the player state to new state
            _state = newState;

            // raise the player state changed event with old state
            PlayerStateChangedEvent?.Invoke(this, oldState);
        }

        private void Player_Playing(object? sender, EventArgs e)
        {
            // check if player is initialized, or system supports high resolution timer
            if (player == null || !HighResolutionTimeSupported) return;
            
            // if player had ongoing playback, synchronize the stopwatch with player just in case
            if (player.IsSeekable == true)
            {
                _sw.Restart();
                _sw.Offset = player.Time * (Stopwatch.Frequency / 1000)
                             - SyncOffset * (Stopwatch.Frequency / 1000);
            }

            // start the stopwatch and the tracker thread
            _sw.Start();
            
            PlayerStateChanged(PlayerState.Playing);
        }

        private void Player_Paused(object? sender, EventArgs e)
        {
            // check if system supports high resolution timer
            if (player == null || !HighResolutionTimeSupported) return;
            
            // stop the stopwatch
            _sw.Stop();
            
            PlayerStateChanged(PlayerState.Paused);
        }

        private void Player_Stopped(object? sender, EventArgs e)
        {
            // check if system supports high resolution timer
            if (player == null || !HighResolutionTimeSupported) return;
            
            // stop and reset the stopwatch completely
            _sw.Stop();
            _sw.Reset();
            _sw.Offset = 0;
            
            PlayerStateChanged(PlayerState.Stopped);
        }
        
        /// <summary>
        /// Get or set the time position of the audio player. (in milliseconds)
        /// </summary>
        public long Time
        {
            get
            {
                if (HighResolutionTimeSupported == true)
                    return _sw.ElapsedMilliseconds > 0 ? _sw.ElapsedMilliseconds: 0;
                
                return player?.Time ?? 0;
            }
            set
            {
                if (player == null) throw new InvalidOperationException("Player time cannot be set when player is not initialized.");

                // set playback audio duration of the VLC player
                player.Time = value;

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
                    if (_state == PlayerState.Playing) _sw.Start();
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
            media = new(vlc.Value, file);

            // parse the audio file
            await media.Parse();

            // throw exception when file parse failed
            for (int i = 0; i < 30 && media.ParsedStatus != MediaParsedStatus.Done; i++)
                await Task.Delay(1000);
            
            if (media.ParsedStatus != MediaParsedStatus.Done)
                throw new FileLoadException("Audio Engine timed out while opening audio.", file);

            // bind media to player
            player = new(media);

            // get audio duration
            _duration = media.Duration;
            media.ParseStop();

            // abort file open on error
            if (_duration <= 0)
            {
                Close();
                return;
            }

            // unregister events to player
            player.Playing += Player_Playing;
            player.Paused += Player_Paused;
            player.EndReached += Player_EndReached;
            player.Stopped += Player_Stopped;

            // set file path to current file
            filePath = file;

            // change player state to stopped
            PlayerStateChanged(PlayerState.Stopped);
        }

        /// <summary>
        /// Unload the audio and reset the player to uninitialized state.
        /// </summary>
        public void Close()
        {
            // save current state
            PlayerState oldState = _state;

            if (player != null)
            {
                // unregister events from player
                player.Playing -= Player_Playing;
                player.Paused -= Player_Paused;
                player.EndReached -= Player_EndReached;
                player.Stopped -= Player_Stopped;

                // destroy and unset the player session
                player.Dispose();
                player = null;
            }

            if (media != null)
            {
                // destroy and unset the media session
                media.Dispose();
                media = null;
            }

            // check if system supports high resolution timer
            if (HighResolutionTimeSupported == true)
            {
                // stop and reset the stopwatch completely
                _sw.Stop();
                _sw.Reset();
                _sw.Offset = 0;
            }

            // reset the duration
            _duration = -1;

            // change player state to not ready
            _state = PlayerState.Nothing;

            // unset the file path
            filePath = null;

            // notify the state change
            PlayerStateChangedEvent?.Invoke(this, oldState);
        }

        // workaround: VLC goes to EndReached state when playback is finished.
        //     As VLC tends to do nothing until MediaPlayer.Stop() called,
        //     we will stop automatically when player fired EndReached event.
        private void Player_EndReached(object? sender, EventArgs e)
        {
            // workaround: VLC stalls when MediaPlayer.Stop() runs on it's own thread,
            //     so we need to run this on separate thread.
            Task.Run(() => player?.Stop());
        }

        /// <summary>
        /// Play the loaded audio file.
        /// </summary>
        public void Play()
        {
            // ignore request if player is not initialized
            if (player == null || media == null) return;

            // ignore request if player is not ready or already playing
            if (media.Duration == -1 || player.IsPlaying == true) return;

            // play the loaded audio file
            player.Play();
        }

        /// <summary>
        /// Pause the current playback.
        /// </summary>
        public void Pause()
        {
            // ignore request if player is not initialized
            if (player == null || media == null) return;

            // ignore request if player is not currently in playing state
            if (player.IsPlaying == false) return;

            // pause the current playback
            player.Pause();
        }

        /// <summary>
        /// Stop the current playback.
        /// </summary>
        public void Stop()
        {
            // ignore request if player is not initialized
            if (player == null || media == null) return;

            // ignore request if player is not currently in playing or paused state
            if (player.IsSeekable == false) return;

            // stop the current playback
            player.Stop();
        }

        /// <summary>
        /// Rewind the player by 10 seconds. Player will go to start if time passed less then 10 seconds.
        /// </summary>
        public void Rewind()
        {
            // ignore request if player is not initialized
            if (player == null || media == null) return;

            // ignore request if player is not currently in playing or paused state
            if (player.IsSeekable == false) return;

            // rewind player audio duration
            if (player.Time <= 10000) Time = 0;
            else Time -= 10000;
        }

        /// <summary>
        /// Fast-forward the player by 10 seconds. Player will go to end if time left less then 10 seconds.
        /// </summary>
        public void FastForward()
        {
            // ignore request if player is not initialized
            if (player == null || media == null) return;

            // ignore request if player is not currently in playing or paused state
            if (player.IsSeekable == false) return;

            // fast-forward player position
            if (player.Length - Time <= 10000) Time = player.Length;
            else Time += 10000;
        }

    }
}
