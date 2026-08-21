using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using ti_lyricstudio.Models;
using ti_lyricstudio.States;

namespace ti_lyricstudio.ViewModels;

public partial class PlayerPanelViewModel : ViewModelBase
{
    // audio player to control
    private readonly AudioPlayer _player;
    
    // volume and mute state of the audio player
    [ObservableProperty]
    private int _volume;
    [ObservableProperty]
    private bool _muted;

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
    [NotifyCanExecuteChangedFor(nameof(RewindCommand), nameof(StopCommand), nameof(PlayOrPauseCommand), nameof(FastForwardCommand), nameof(ToggleMuteCommand))]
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
    private bool IsPlayable => IsReady && !IsEditing;
    public bool IsPlaying => State == PlayerState.Playing;
    public bool IsNotStopped => State is PlayerState.Playing or PlayerState.Paused;
    
    [ObservableProperty]
    private bool _isVolumeStep0;
    [ObservableProperty]
    private bool _isVolumeStep1;
    [ObservableProperty]
    private bool _isVolumeStep2;
    [ObservableProperty]
    private bool _isVolumeStep3;
    [ObservableProperty]
    private bool _isVolumeStep4;

    // background color of the slider
    [ObservableProperty]
    private SolidColorBrush _sliderBgBrush;

    public PlayerPanelViewModel(AudioPlayer player)
    {
        // initialize the audio player
        _player = player;
        Volume = _player.Volume;

        // subscribe to player state changes
        _player.StateChangedEvent += StateChanged;
        ThemeChanged += OnThemeChanged;

        // set player state to not ready
        State = PlayerState.Nothing;
    }
    
    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e)
    {
        // get slider background color from current theme
        e.Theme.TryGetResource("SliderTrackFill", e.Variant, out object? color1);
        SliderBgBrush = color1 as SolidColorBrush ?? SolidColorBrush.Parse("#3F1F1F1F");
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
        // synchronise volume with player
        _player.Volume = value;

        // set all volume-related properties to false
        Muted = false;
        IsVolumeStep0 = false;
        IsVolumeStep1 = false;
        IsVolumeStep2 = false;
        IsVolumeStep3 = false;
        IsVolumeStep4 = false;
        
        // set property of matching step to true
        if (value == 0)
            IsVolumeStep0 = true;
        else if (value is > 0 and <= 25)
            IsVolumeStep1 = true;
        else if (value is > 25 and <= 50)
            IsVolumeStep2 = true;
        else if (value is > 50 and <= 75)
            IsVolumeStep3 = true;
        else
            IsVolumeStep4 = true;
    }

    partial void OnMutedChanged(bool value)
    {
        // synchronise state with player
        _player.Mute = value;

        if (value)
        {
            // disable all volume steps properties
            IsVolumeStep0 = false;
            IsVolumeStep1 = false;
            IsVolumeStep2 = false;
            IsVolumeStep3 = false;
            IsVolumeStep4 = false;
        }
        else OnVolumeChanged(Volume);
    }

    // event handler for player state change
    private void StateChanged(object? sender, PlayerState oldState)
    {
        Dispatcher.UIThread.Post(() =>
        {
            switch (_player.State)
            {
                case PlayerState.Stopped:
                    // set duration on first transition from Nothing (after Open)
                    if (oldState == PlayerState.Nothing)
                        Duration = _player.Duration;

                    // reset the playback time
                    Time = 0;
                    break;
                case PlayerState.Nothing:
                    // reset the audio duration and time
                    Duration = -1;
                    Time = 0;
                    break;
            }

            // sync the player state
            State = _player.State;
        });
    }

    // called on each UI timer tick to update playback time
    public void Tick()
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

    // play or pause the player
    [RelayCommand(CanExecute = nameof(IsPlayable))]
    private void PlayOrPause()
    {
        if (State == PlayerState.Playing)
            _player.Pause();
        else
            _player.Play();
    }

    // stop the player
    [RelayCommand(CanExecute = nameof(IsNotStopped))]
    private void Stop()
    {
        _player.Stop();
    }

    // rewind the player by 10 seconds
    [RelayCommand(CanExecute = nameof(IsNotStopped))]
    private void Rewind()
    {
        _player.Rewind();
    }

    // fast-forward the player by 10 seconds
    [RelayCommand(CanExecute = nameof(IsNotStopped))]
    private void FastForward()
    {
        _player.FastForward();
    }

    [RelayCommand(CanExecute = nameof(IsReady))]
    private void ToggleMute()
    {
        Muted = !Muted;
    }
}