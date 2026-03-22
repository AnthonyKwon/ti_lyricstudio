using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using ti_Lyricstudio.Models;
using ti_Lyricstudio.States;

namespace ti_Lyricstudio.ViewModels;

public partial class PlayerPanelViewModel : ViewModelBase
{
    // audio player to control
    private readonly AudioPlayer _player;
    
    // volume of the audio player
    [ObservableProperty]
    public int _volume = 50;

    // DispatchTimer to track audio duration of the song
    private readonly DispatcherTimer _playerTimer = new();

    // audio duration of the current song
    [ObservableProperty]
    private long _duration = -1;

    /// <summary>
    /// WARNING: DO NOT read this variable for use (except in UI), it's UI-thread bound and unreliable!
    /// </summary>
    [ObservableProperty]
    private long _time;

    // current state of the audio player
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RewindCommand), [nameof(StopCommand), nameof(PlayOrPauseCommand), nameof(FastForwardCommand)])]
    private PlayerState _state;

    // whether the editor is currently in edit mode (disables play button)
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayOrPauseCommand))]
    private bool _isEditing;

    // binding for the title of media title
    [ObservableProperty]
    private string? _songTitle;

    // binding for the title of media album info
    [ObservableProperty]
    private string? _songAlbumInfo;

    // binding for the title of media artwork
    [ObservableProperty]
    private Bitmap? _songArtwork;

    // properties to check player states
    public bool IsReady => State != PlayerState.Nothing;
    public bool IsPlaying => State == PlayerState.Playing;
    public bool IsNotStopped => State is PlayerState.Playing or PlayerState.Paused;

    public PlayerPanelViewModel(AudioPlayer player)
    {
        // initialize the audio player
        _player = player;
        Volume = _player.Volume;

        // initialize the player timer
        _playerTimer.Interval = TimeSpan.FromTicks(333333);
        _playerTimer.Tick += PlayerTimer_Tick;

        // subscribe to player state changes
        _player.StateChangedEvent += StateChanged;

        // set player state to not ready
        State = PlayerState.Nothing;
    }

    // notify computed properties when State changes
    partial void OnStateChanged(PlayerState value)
    {
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(IsPlaying));
        OnPropertyChanged(nameof(IsNotStopped));
    }

    partial void OnVolumeChanged(int value)
    {
        _player.Volume = value;
    }

    // event handler for player state change
    private void StateChanged(object? sender, PlayerState oldState)
    {
        Dispatcher.UIThread.Post(() =>
        {
            switch (_player.State)
            {
                case PlayerState.Playing:
                    // start the UI update thread
                    _playerTimer.Start();
                    break;
                case PlayerState.Paused:
                    // stop the UI update thread
                    _playerTimer.Stop();
                    break;
                case PlayerState.Stopped:
                    // stop the UI update thread
                    _playerTimer.Stop();

                    // set duration on first transition from Nothing (after Open)
                    if (oldState == PlayerState.Nothing)
                        Duration = _player.Duration;

                    // reset the playback time
                    Time = 0;
                    break;
                case PlayerState.Nothing:
                    // stop the UI update thread
                    _playerTimer.Stop();

                    // reset the audio duration and time
                    Duration = -1;
                    Time = 0;
                    break;
            }

            // sync the player state
            State = _player.State;
        });
    }

    // audio duration tracker DispatchTimer thread
    private void PlayerTimer_Tick(object? sender, EventArgs e)
    {
        Time = _player.Time;
    }

    // seek the audio player
    public void Seek(long time)
    {
        // update value of the Time variable
        // this is required to prevent bounding of the UI because of late update
        Time = time;

        // request player to move time position
        _player.Time = time;
    }

    // return true if player is ready (used for CanExecute)
    public bool IsPlayerReady() => State != PlayerState.Nothing && !IsEditing;

    // return true if player is playing or paused (used for CanExecute)
    public bool IsPlayerPlaying() => State is PlayerState.Playing or PlayerState.Paused;

    // play or pause the player
    [RelayCommand(CanExecute = nameof(IsPlayerReady))]
    private void PlayOrPause()
    {
        if (State == PlayerState.Playing)
            _player.Pause();
        else
            _player.Play();
    }

    // stop the player
    [RelayCommand(CanExecute = nameof(IsPlayerPlaying))]
    private void Stop()
    {
        _player.Stop();
    }

    // rewind the player by 10 seconds
    [RelayCommand(CanExecute = nameof(IsPlayerPlaying))]
    private void Rewind()
    {
        _player.Rewind();
    }

    // fast-forward the player by 10 seconds
    [RelayCommand(CanExecute = nameof(IsPlayerPlaying))]
    private void FastForward()
    {
        _player.FastForward();
    }
}