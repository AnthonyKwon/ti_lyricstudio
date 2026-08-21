using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MsBox.Avalonia;
using MsBox.Avalonia.Base;
using MsBox.Avalonia.Enums;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using ti_lyricstudio.Models;
using ti_lyricstudio.ViewModels;

namespace ti_lyricstudio.Views;

public partial class PlayerUIWindow : Window
{
    // title of the application
    private readonly string _appName = "ti:Lyricstudio";
    private string? _fileName;

    public PlayerUIWindow()
    {
        InitializeComponent();

        // register open file by pointer pressed(clicked) event
        AddHandler(PointerPressedEvent, FileOpen_Click, RoutingStrategies.Direct | RoutingStrategies.Tunnel);

    }

    // UI interaction on user tries to open file
    // check if current workspace is modified and open file dialog
    private async void FileOpen_Click(object? sender, RoutedEventArgs e)
    {
        // get view model of current window
        PlayerUIWindowViewModel viewModel = DataContext as PlayerUIWindowViewModel ?? throw new MemberAccessException("Failed to load view model.");

        // close the current workspace
        if (!await CloseWorkspace()) return;

        // define audio file type that app can use
        FilePickerFileType audioAll = new("All Audios")
        {
            Patterns = ["*.ape", "*.flac", "*.m4a", "*.mp3", "*.oga", "*.ogg", "*.opus", "*.wav", "*.wma"],
            AppleUniformTypeIdentifiers = ["mp3", "aiff", "wav", "midi", "mpeg4Audio"],
            MimeTypes = ["audio/*"]
        };

        // configure options for file picker
        FilePickerOpenOptions openOptions = new()
        {
            Title = "Open workspace...",
            FileTypeFilter = [audioAll, FilePickerFileTypes.All],
            AllowMultiple = false
        };

        // open file picker and get result file
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(openOptions);

        if (files.Count >= 1)
        {
            // try to open the file
            await viewModel.OpenFile(files[0].TryGetLocalPath() ?? throw new FileNotFoundException("Application is not able to get path of the selected file."));

            // allocate DataContext to Player and make it visible
            OpenFileGuide.IsVisible = false;
            MainView.IsVisible = true;

            // unregister open file by pointer pressed(clicked) event
            RemoveHandler(PointerPressedEvent, FileOpen_Click);

            // set fileName as current file
            _fileName = Path.ChangeExtension(files[0].Name, ".lrc");

            // update title as current workspace
            Title = $"{_appName} :: {_fileName}";
        }
    }
    
    /// <summary>
    /// Close and dispose the current workspace.
    /// </summary>
    /// <param name="editorOnly">Only dispose the EditorView instance. (false by default)</param>
    /// <returns></returns>
    /// <exception cref="MemberAccessException"></exception>
    // close current workspace
    private async Task<bool> CloseWorkspace(bool editorOnly = false)
    {
        // get view model of current window
        PlayerUIWindowViewModel viewModel = DataContext as PlayerUIWindowViewModel ?? throw new MemberAccessException("Failed to load view model.");

        // ask user to continue if file was opened and modified
        if (viewModel.Opened)
        {
            if (viewModel is { Opened: true, Modified: true })
            {
                // ask user to continue
                IMsBox<ButtonResult> box = MessageBoxManager.GetMessageBoxStandard("File modified",
                    "File has been modified. Are you sure to continue without saving?",
                    ButtonEnum.YesNo);
                ButtonResult result = await box.ShowAsync();

                // return false if user refused to close workspace
                if (result != ButtonResult.Yes) return false;
            }

            // EditorView disposed; stop here if user asked to dispose EditorView only
            if (editorOnly) return true;

            // close current workspace
            viewModel.CloseFile();
            
            // reset player theme to default
            PlayerTheme.Clear();
            
            // reset window theme to default
            RequestedThemeVariant = ThemeVariant.Default;

            // reset the window to initial state
            MainView.IsVisible = false;
            OpenFileGuide.IsVisible = true;

            // register open file by pointer pressed(clicked) event
            AddHandler(PointerPressedEvent, FileOpen_Click, RoutingStrategies.Direct | RoutingStrategies.Tunnel);

            // reset the application title
            Title = _appName;

            // file successfully closed; exit with truthy value
            return true;
        }

        // file is not opened; exit with truthy value
        return true;
    }

    // UI interaction on "Quit" menu item clicked
    // close the current workspace
    public async void CloseWorkspace_Click(object? sender, RoutedEventArgs e) => await CloseWorkspace();

    private async void Window_OnClosing(object? sender, WindowClosingEventArgs e)
    {
        // get ViewModel of current window
        var viewModel = DataContext as PlayerUIWindowViewModel ?? throw new MemberAccessException("Failed to load view model.");

        // close immediately when file is not modified
        if (!viewModel.Modified) return;
        
        // try to close workspace and confirm close without saving
        // workaround: asynchronous call can't be run when `e.Cancel == false`.
        //   cancel closing first, ask for close, unmark as modified and call `Close()` again.
        e.Cancel = true;
        
        // exit function when user request not to close
        if (!await CloseWorkspace()) return;
        
        // mark file as unmodified and retry to close the application
        viewModel.Modified = false;
        Close();
    }
    
    private void Player_SetTimeClick(object? sender, RoutedEventArgs e)
    {
        PlayerUIWindowViewModel viewModel = DataContext as PlayerUIWindowViewModel ?? throw new MemberAccessException("Failed to load view model.");
        viewModel.EditorDataContext.SetTime();
    }

    private void Background_OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        // ignore when player is not ready
        if (DataContext is not PlayerUIWindowViewModel viewModel) return;
        
        if (e.Property.Name == "IsDark")
        {
            // reset theme when empty value is set
            if (e.NewValue is not bool isDark)
            {
                PlayerTheme.Clear();
                return;
            }
            
            // set color variant to current value
            ThemeVariant variant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
            if (viewModel.Opened)
            {
                // override player theme to current value
                PlayerTheme.Set(variant);
                
                // override window theme to current value
                RequestedThemeVariant = variant;
            }
        }
    }
}