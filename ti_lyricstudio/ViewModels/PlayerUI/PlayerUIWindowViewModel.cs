using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Specialized;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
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
    
    private void Lyrics_DataUpdated(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Modified = true;
    }

    // UI interaction on "Open" button clicked
    // check if current workspace is modified and open file dialog
    public async Task OpenFile(string audioPath)
    {
        // generated lrc file path based on the audio file path
        string lrcPath = Path.ChangeExtension(audioPath, ".lrc");

        // check if lrc file exists
        if (File.Exists(lrcPath))
        {
            // load the file
            _file.Open(lrcPath);
        }
        else
        {
            // create empty data for new lyrics file
            LyricTime emptyTime = new(0, 0, 0);
            LyricData emptyData = new();
            emptyData.Time.Add(emptyTime);
            emptyData.Text = "Start typing your lyrics here!";

            // bind empty data to new list
            if (Opened) _file.Close(); 
            _file.Lines.Add(emptyData);
        }
            
        try
        {
            //TODO: show static loading screen
            //      (animated loading is not viable due to VLC initialization freeze)
                
            // start the task to open the audio file
            Task.Run(() => _player.Open(audioPath));
                
            // wait for the audio file to opened and player is ready
            // workaround: rarely, this might take at least 1~2 minutes because of VLC initialization.
            //             set timeout long enough to user don't get timed out because of this.
            for (int i = 0; i < 120 && _player.State == PlayerState.Nothing; i++)
                await Task.Delay(500);
                
            // check if audio player is ready
            if (_player.State == PlayerState.Nothing)
                throw new FileLoadException("File Open operation timed out.", audioPath);
        }
        catch (Exception ex)
        {
            // continue without audio opened
            string audioFailMsg = "Error occured while opening audio. Player will be disabled.";
            Console.WriteLine($"{audioFailMsg} Details:\n{ex.Message}");
            IMsBox<ButtonResult> box = MessageBoxManager.GetMessageBoxStandard("Failed to load audio.", audioFailMsg);
            await box.ShowAsync();
        }

        // parse and set audio info
        IAudioInfo info = AudioInfo.Parse(audioPath);
        PlayerDataContext.SongTitle = info.Title;
        PlayerDataContext.SongAlbumInfo = $"{info.Artist} – {info.Album}";
        PlayerDataContext.SongArtwork = SongArtwork = info.Artwork;

        // register event handler for line data update
        _file.Lines.CollectionChanged += Lyrics_DataUpdated;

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
        _file.Lines.CollectionChanged -= Lyrics_DataUpdated;
        
        // close the file
        _file.Close();
        
        // mark workspace as not opened and unmodified
        Opened = false;
        Modified = false;
    }
}