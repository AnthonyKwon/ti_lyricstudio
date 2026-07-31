using System;
using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ti_lyricstudio.Models;

/// <summary>
/// Information of the lyrics file.
/// </summary>
public class LyricFile : ObservableObject
{
    /// <summary>
    /// Path to the current <see cref="LyricFile"/>.
    /// </summary>
    public string Path { get; private set; }
    
    /// <summary>
    /// Boolean to check if file opened.
    /// </summary>
    public bool Opened { get; private set; }

    public event EventHandler<bool> OpenStateChanged;
    
    /// <summary>
    /// Boolean to check if file is modified.
    /// </summary>
    public bool Modified { get; private set; }

    public event EventHandler<bool> ModifyStateChanged;

    /// <summary>
    /// Set file as modified.
    /// </summary>
    public void SetModified()
    {
        if (Modified) return;
        Modified = true;
        ModifyStateChanged.Invoke(this, true);
    }

    /// <summary>
    /// Headers of the current <see cref="LyricFile"/>.
    /// </summary>
    public ObservableCollection<LyricHeader> Headers
    {
        get => _headers;
        set => SetProperty(ref _headers, value);
    }
    private ObservableCollection<LyricHeader> _headers;
    
    /// <summary>
    /// Lines of the current <see cref="LyricFile"/>.
    /// </summary>
    public ObservableCollection<LyricData> Lines
    {
        get => _lines;
        set => SetProperty(ref _lines, value);
    }
    private ObservableCollection<LyricData> _lines;

    /// <summary>
    /// Create new <see cref="LyricFile"/> instance.
    /// </summary>
    public LyricFile()
    {
        Path = string.Empty;
        _headers = [];
        _lines = [];
    }

    /// <summary>
    /// Create new <see cref="LyricFile"/> instance.
    /// <param name="path">Path of the lyrics file to open.</param>
    /// </summary>
    public LyricFile(string path)
    {
        Path = path;
        _headers = [];
        _lines = [];
    }

    /// <summary>
    /// Create new empty file.
    /// </summary>
    public void New(string path)
    {
        // set path as user provided one
        Path = path;
        
        // clear previous data
        Headers.Clear();
        Lines.Clear();
        
        // create dummy data for new file
        LyricTime emptyTime = new(0, 0, 0);
        LyricData emptyData = new();
        emptyData.Time.Add(emptyTime);
        emptyData.Text = "Start typing your lyrics here!";

        // bind dummy data to first line
        Lines.Add(emptyData);
        
        // set Opened state to true
        Opened = true;
        OpenStateChanged.Invoke(this, true);
    }

    /// <summary>
    /// Open and create <see cref="LyricFile"/> from file.
    /// </summary>
    /// <param name="path">Path of the lyrics file to open.</param>
    public void Open(string path)
    {
        // set path when user provided valid one
        if (File.Exists(path)) Path = path;
        // throw exception if file not found on disk
        else throw new FileNotFoundException();
        
        // clear previous data
        Headers.Clear();
        Lines.Clear();

        // initialize StreamReader
        using StreamReader fileStream = new(Path);
        bool ignoreHeader = false;
        while (fileStream.Peek() != -1)  // repeat until file end
        {
            // read single line of file
            string? line = fileStream.ReadLine();
            // end of line is reached but parsing not finished for unknown reason,
            // break out of loop manually
            if (line == null) break;
            try
            {
                // parse line to LRC handler
                object parsedLine = LRCHandler.From(line, ignoreHeader);

                // detect type of parsed line and store into proper collections
                switch (parsedLine)
                {
                    case LyricHeader header:
                        // store into headers
                        Headers.Add(header);
                        break;
                    case LyricData lyric:
                        // ignore header once lyric gets returned
                        if (!ignoreHeader) ignoreHeader = true;
                        
                        // store into lines
                        Lines.Add(lyric);
                        break;
                }
            }
            catch (Exception ex)
            {
                // show error and store it as plain-text
                Console.WriteLine($"This line will be interpreted as plain-text due to error. Reason:\n{ex.Message}");
                Lines.Add(new LyricData { Time = [LyricTime.EmptyTime], Text = line });
            }
        }

        // close the file
        fileStream.Close();
        
        // set Opened state to true
        Opened = true;
        OpenStateChanged.Invoke(this, true);
    }

    /// <summary>
    /// Save <see cref="LyricFile"/> into file.
    /// </summary>
    public void Save()
    {
        Save(Path);
        Modified = false;
    }

    /// <summary>
    /// Save <see cref="LyricFile"/> into file.
    /// </summary>s
    /// <param name="path">file path to save</param>
    public void Save(string path)
    {
        // change path if different one is provided
        if (Path != path) Path = path;
        
        // create a backup of original file
        if (File.Exists(path))
        {
            string backupPath = System.IO.Path.ChangeExtension(path, ".lrc.bak");
            // remove existing backup file
            if (File.Exists(backupPath)) File.Delete(backupPath);
            File.Copy(path, backupPath);
        }

        // initialise StreamWriter
        using StreamWriter writer = new(path);
        
        // write headers into disk
        foreach (var header in Headers)
        {
            var headerString = header.ToString();
            writer.WriteLine(headerString);
        }

        // write lines into disk
        foreach (var lyric in Lines)
        {
            var lineString = lyric.ToString();
            writer.WriteLine(lineString);
        }

        // close the file
        writer.Close();
        Modified = false;
    }

    /// <summary>
    /// Close the file and clear the workspace.
    /// </summary>
    public void Close()
    {
        Path = "";
        Headers.Clear();
        Lines.Clear();
        Opened = false;
        Modified = false;
        OpenStateChanged.Invoke(this, false);
    }
}