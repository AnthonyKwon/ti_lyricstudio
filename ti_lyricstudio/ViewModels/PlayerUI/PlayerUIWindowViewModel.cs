using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Specialized;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.Input;
using MsBox.Avalonia;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Enums;
using ti_lyricstudio.Models;
using ti_lyricstudio.States;

namespace ti_lyricstudio.ViewModels;

public partial class PlayerUIWindowViewModel : ViewModelBase
{
    // audio player to control
    private readonly AudioPlayer _player = new();

    // unified UI timer shared by PlayerPanel and Editor (30 FPS)
    private readonly DispatcherTimer _uiTimer = new();

    // ViewModel for VLC player control
    public PlayerPanelViewModel PlayerDataContext { get; }

    // ViewModel for Lyrics Editor
    public EditorViewModel EditorDataContext { get; }

    // currently working file
    private readonly LyricFile _file = new();

    // marker to check if file is opened
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveFileCommand))]
    private bool _opened;

    // marker to check if file has modified
    [ObservableProperty]
    private bool _modified;
        
    // binding for the title of media artwork
    [ObservableProperty]
    private Bitmap? _songArtwork;

    public PlayerUIWindowViewModel()
    {
        // calling this ViewModel without any param is not intended except designer,
        // throw exception when that situation happened
        if (!Design.IsDesignMode) throw new InvalidOperationException();

        PlayerDataContext = new(_player);
        EditorDataContext = new(_file, _player);
    }

    public PlayerUIWindowViewModel(AudioPlayer player)
    {
        _player = player;
        PlayerDataContext = new(_player);
        EditorDataContext = new(_file, _player);

        // wire editing state from editor to player panel
        EditorDataContext.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(EditorViewModel.IsEditing))
                PlayerDataContext.IsEditing = EditorDataContext.IsEditing;
        };

        // set up the synchronized timer for UI
        _uiTimer.Interval = TimeSpan.FromTicks(333333);
        _uiTimer.Tick += (_, _) =>
        {
            PlayerDataContext.Tick();
            EditorDataContext.Tick();
        };
        _player.StateChangedEvent += (_, _) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_player.State == PlayerState.Playing)
                    _uiTimer.Start();
                else
                    _uiTimer.Stop();
            });
        };
    }
    
    // set modified as true when lyrics data is modified
    private void OnLyricModified(object? sender, bool newState) => Modified = true;

    // UI interaction on "Open" button clicked
    // check if current workspace is modified and open file dialog
    public async Task OpenFile(string audioPath)
    {
        // close file first if already opened
        if (Opened) _file.Close(); 
        
        // generated lrc file path based on the audio file path
        string lrcPath = Path.ChangeExtension(audioPath, ".lrc");

        // check if lrc file exists
        if (File.Exists(lrcPath))
            _file.Open(lrcPath);
        else
            _file.New(lrcPath);
            
        // start the task to open the audio file
        _ = Task.Run(() => _player.Open(audioPath))
            .ContinueWith(async t =>
            {
                if (!t.IsFaulted) return;
                // show message about AudioPlayer exception
                const string audioFailMsg = "Error occured while opening audio. Player will be disabled.";
                await Console.Error.WriteLineAsync($"{audioFailMsg}\nStack trace:\n{t.Exception.Message}");
                IMsBox<ButtonResult> box = MessageBoxManager.GetMessageBoxStandard("Failed to load audio.", audioFailMsg);
                await box.ShowAsync();
            });
        
        // wait for the audio file to opened and player is ready
        for (int i = 0; i < 15 && _player.State == PlayerState.Nothing; i++)
            await Task.Delay(1000);
        
        // check if audio player is ready
        if (_player.State == PlayerState.Nothing)
        {
            const string audioFailMsg = "File Open operation timed out. Player will be disabled.";
            await Console.Error.WriteLineAsync(audioFailMsg);
            IMsBox<ButtonResult> box = MessageBoxManager.GetMessageBoxStandard("Failed to load audio.", audioFailMsg);
            await box.ShowAsync();
        }

        // parse and set audio info
        IAudioInfo info = AudioInfo.Parse(audioPath);
        PlayerDataContext.SongTitle = info.Title;
        PlayerDataContext.SongAlbumInfo = $"{info.Artist} – {info.Album}";
        if (info.Artwork != null) PlayerDataContext.SongArtwork = SongArtwork = info.Artwork;
        else PlayerDataContext.SongArtwork = new Bitmap(AssetLoader.Open(new Uri("avares://ti_lyricstudio/Assets/Images/noartwork.png")));

        // register event handler for line data update
        _file.ModifyStateChanged += OnLyricModified;

        // mark file as opened
        Opened = true;
    }

    /// <summary>
    /// Save current workspace into file.
    /// </summary>
    [RelayCommand(CanExecute = nameof(Opened))]
    public void SaveFile()
    {
        SaveFile(_file.Path);
    }
    
    /// <summary>
    /// Save current workspace into file.
    /// </summary>
    /// <param name="path">Path of the file to save.</param>
    public void SaveFile(string path)
    {
        // ignore request if file is not opened
        if (!Opened) return;
        
        // group flattened lyric data into original data
        _file.Lines = FlattenedLyricData.Group(EditorDataContext.Lines);
        
        // request file save
        _file.Save(path);
        
        // mark workspace as unmodified
        Modified = false;
    }

    // UI interaction on file close
    public void CloseFile()
    {
        // destroy the audio session
        _player.Close();
        
        // unregister the data update handler
        _file.ModifyStateChanged -= OnLyricModified;
        
        // close the file
        _file.Close();
        
        // mark workspace as not opened and unmodified
        Opened = false;
        Modified = false;
    }
}