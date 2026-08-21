using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media;
using ti_lyricstudio.Models;
using ti_lyricstudio.States;

namespace ti_lyricstudio.ViewModels;

public partial class EditorViewModel : ViewModelBase
{
    // current file of the workspace
    private readonly LyricFile _file;
    
    // collection of the line data
    [ObservableProperty]
    private ObservableCollection<EditorLineViewModel> _lines = [];

    // currently selected line from editor
    public readonly ObservableCollection<EditorLineViewModel> SelectedLines = [];

    // player to get track current audio duration
    private readonly AudioPlayer _player;

    [ObservableProperty]
    private PlayerState _playerState = PlayerState.Nothing;

    // whether a line is currently in edit mode
    [ObservableProperty]
    private bool _isEditing;

    // tracks if playback was active before entering edit mode
    private bool _playingBeforeEdit;
        
    // index of the currently active (playing) line
    [ObservableProperty]
    private int _activeIndexStart = -1;
    public int ActiveIndexEnd = -1;

    // lyrics sync offset (in milliseconds)
    private long syncOffset = 16;
    
    // property to check if scroll is blocked
    [ObservableProperty]
    private bool _scrollBlocked;
    
    [ObservableProperty]
    private SolidColorBrush _lineHoverBrush;

    public EditorViewModel(LyricFile file, AudioPlayer player)
    {
        // register lyrics collection
        _file = file;
        _file.OpenStateChanged += FileOpenStateChanged;

        // register audio player and its state change event
        _player = player;
        _player.StateChangedEvent += Player_StateChanged;

        // register line selection changed event
        SelectedLines.CollectionChanged += Editor_SelectionChanged;
        
        // register theme changed event
        ThemeChanged += OnThemeChanged;
    }

    private void FileOpenStateChanged(object? sender, bool opened)
    {
        if (!opened) return;
        
        // flatten the opened file
        Lines = LyricData.Flat(this, _file.Lines);
        
        // get sync offset of the current file
        var rawFileSyncOffset = _file.Headers.Where(h => h.Type == LyricHeader.HeaderType.Offset)
            .FirstOrDefault(defaultValue: new LyricHeader("offset", "0"));
        long.TryParse(rawFileSyncOffset?.Value ?? string.Empty, out var fileSyncOffset);
        // set sync offset to new value
        syncOffset = fileSyncOffset + AppConfig.Data.Player.SyncOffset;
    }
    
    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e)
    {
        // get background color of hovered line from current theme
        e.Theme.TryGetResource("SystemControlHighlightListLowBrush", e.Variant, out object? color1);
        LineHoverBrush = color1 as SolidColorBrush ?? SolidColorBrush.Parse("#3F1F1F1F");
    }

    public void SelectLine(EditorLineViewModel line)
    {
        // purge modification when user selected new line from edit mode
        if (IsEditing)
            OnEditDone(false);

        // clear the selected line index
        // temporarily detach handler to avoid double-fire
        SelectedLines.CollectionChanged -= Editor_SelectionChanged;
        SelectedLines.Clear();
        SelectedLines.CollectionChanged += Editor_SelectionChanged;

        // add line to selected index
        SelectedLines.Add(line);
    }

    /// <summary>
    /// Action when selected line is changed.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Editor_SelectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        // reset all lines to Normal state
        foreach (var line in Lines)
            line.LineState = EditorLineState.Normal;

        // when stopped: compute which lines should be active, then set in a single pass
        // this avoids flicker when line is selected
        if (PlayerState is PlayerState.Stopped or PlayerState.Nothing)
        {
            HashSet<Guid> activeLines = [];
            foreach (var line in SelectedLines)
            {
                // add selected line to active line list
                activeLines.Add(line.Data.Guid);
                
                // add linked lines to active line list
                var linkedLines = Lines.Where(l=>
                    l.Data.ParentGuid == line.Data.ParentGuid);
                foreach (var linkedLine in linkedLines)
                    activeLines.Add(linkedLine.Data.Guid);
            }

            // check if no line is selected
            bool noneSelected = SelectedLines.Count == 0;
            
            // active selected line, or every line if nothing is selected
            foreach (var line in Lines)
                line.Active = noneSelected || activeLines.Contains(line.Data.Guid);
        }

        // mark chosen lines as selected
        foreach (var line in SelectedLines)
            line.LineState = EditorLineState.Selected;
    }

    private void Player_StateChanged(object? sender, PlayerState oldState)
    {
        // synchronise the player state
        PlayerState = _player.State;
            
        switch (_player.State)
        {
            case PlayerState.Playing:
                // reset active line when player was stopped
                if (oldState == PlayerState.Stopped)
                {
                    ActiveIndexStart = -1;
                    ActiveIndexEnd = -1;
                }

                // unmark all line as inactive
                foreach (var line in Lines)
                    line.Active = false;
                break;
            case PlayerState.Paused:
                ActiveIndexStart = -1;
                ActiveIndexEnd = -1;
                break;
            default:
                // mark all line as active
                foreach (var line in Lines)
                    line.Active = true;

                // reset active line index
                ActiveIndexStart = -1;
                ActiveIndexEnd = -1;
                break;
        }
    }

    // called on each UI timer tick to update lyric sync
    public void Tick()
    {
        // find the current line
        int newStartIndex = -1;
        int newEndIndex = -1;
        for (int i = 0; i < Lines.Count; i++)
        {
            if (Lines[i].Data.Time.Empty) continue;

            if (Lines[i].Data.Time.TotalMillisecond <= _player.Time + syncOffset)
            {
                if (newStartIndex == -1 || !Lines[i].Data.Time.Equals(Lines[newStartIndex].Data.Time))
                    newStartIndex = newEndIndex = i;
                else newEndIndex = i;
            }
            else break;
        }
            
        // skip if index is not changed
        if (newStartIndex == ActiveIndexStart) return;

        // unmark last line as inactive
        if (ActiveIndexStart >= 0)
        {
            for (var i = ActiveIndexStart; i <= ActiveIndexEnd; i++)
                Lines[i].Active = false;
        }

        // mark current line as active
        if (newStartIndex >= 0)
        {
            for (var i = newStartIndex; i <= newEndIndex; i++)
                Lines[i].Active = true;
        }

        // set new active line based on current index
        ActiveIndexStart = newStartIndex;
        ActiveIndexEnd = newEndIndex;
    }

    public void OnEditEnter(EditorLineViewModel line, EditorEditTarget target)
    {
        _playingBeforeEdit = _player.State == PlayerState.Playing;
        if (_playingBeforeEdit) _player.Pause();

        line.EditTarget = target;
        line.LineState = EditorLineState.Editing;
        IsEditing = true;
    }

    public void OnEditDone(bool commit = true)
    {
        // reset editing line back to Selected
        foreach (var line in SelectedLines)
        {
            if (line.LineState == EditorLineState.Editing)
                line.LineState = EditorLineState.Selected;
        }

        IsEditing = false;

        // resume playback and sync lyrics once
        if (_playingBeforeEdit)
        {
            _player.Play();
            ActiveIndexStart = ActiveIndexEnd = -1;
            _playingBeforeEdit = false;
        }
        
        // set file as modified
        _file.SetModified();
    }

    // set time of current row
    public void SetTime()
    {
        // ignore when no lines are selected
        if (SelectedLines.Count == 0) return;
        
        // delay to apply on timestamp
        const int internalDelay = -150;
        long configuredDelay = 0;  //TODO: get delay from Settings
        // get delay-applied timestamp
        long timestampWithDelay = _player.Time + internalDelay + configuredDelay > 0 ?
            _player.Time + internalDelay + configuredDelay : 0;
        
        // create new timestamp object
        var newTime = LyricTime.From(timestampWithDelay);

        // set timestamp of current line to new value
        var line = SelectedLines[0];
        line.Data.Time = newTime;
        
        // set file as modified
        _file.SetModified();
        
        // select next line if it's not last
        if (Lines[^1].Equals(line)) return; 
        int index = Lines.IndexOf(line);
        SelectedLines[0] = Lines[index + 1];
    }
    
    // reindex lines with matching parent Guid
    private void Reindex(Guid parentGuid)
    {
        // find the line for reindex
        var target = Lines.Where(l => l.Data.ParentGuid == parentGuid).ToList();
        
        // unlink when only one line with linked parent left
        if (target.Count == 1)
        {
            var oldLine = target[0];
            var index = Lines.IndexOf(oldLine);
            var newLine = new EditorLineViewModel(this, oldLine.Data.Time, oldLine.Data.Text, Guid.NewGuid(),
                false,
                0, oldLine.Data.Guid);
            Lines[index] = newLine;
            
            // change selection to new line
            if (SelectedLines.Contains(oldLine))
            {
                // temporarily detach handler to avoid double-fire flicker
                SelectedLines.CollectionChanged -= Editor_SelectionChanged;
                SelectedLines.Remove(oldLine);
                SelectedLines.CollectionChanged += Editor_SelectionChanged;
                SelectedLines.Add(newLine);
            }
            
            return;
        }
        
        // set new LineIndex for each line
        for (int i = 0; i < target.Count; i++)
            target[i].Data.SetLinkIndex(i);
    }
    
    // insert new row below current one
    public void AddLine(EditorLineViewModel selected)
    {
        // get index of current line
        var index = Lines.IndexOf(selected);
        
        // construct data for new LyricData object
        var newTime = LyricTime.From(selected.Data.Time.TotalMillisecond);
        var parentGuid = selected.Data.Linked ? selected.Data.ParentGuid : Guid.NewGuid();
        var newLinkIndex = selected.Data.Linked ? selected.Data.LinkIndex + 1 : 0;
        var newGuid = Guid.NewGuid();
        
        // create new LyricData object to insert
        var newData = new FlattenedLyricData(newTime, string.Empty, parentGuid, selected.Data.Linked, newLinkIndex, newGuid);
        var newLine = new EditorLineViewModel(this, newData);
        
        // insert new line to collection
        Lines.Insert(index + 1, newLine);
        
        // select newly added line instead
        // temporarily detach handler to avoid double-fire flicker
        SelectedLines.CollectionChanged -= Editor_SelectionChanged;
        SelectedLines.Remove(selected);
        SelectedLines.CollectionChanged += Editor_SelectionChanged;
        SelectedLines.Add(newLine);
        
        // set file as modified
        _file.SetModified();
    }

    public void PasteFromClipboard(EditorLineViewModel selected, string rawData)
    {
        // get index of first inserted line
        var firstSelected = SelectedLines[0];
        var index = Lines.IndexOf(firstSelected) + 1;
        
        // split raw data by line break
        string[] rawDataSplit = rawData.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);

        // convert each line to LyricData and insert it
        foreach (var d in rawDataSplit)
        {
            try
            {
                // try to parse clipboard data as LRC
                var data = LRCHandler.From(d);
                
                // check if data is header
                if (data is LyricHeader newHeader)
                    _file.Headers.Add(newHeader);
                // check if data is line otherwise
                else if (data is LyricData newLine)
                {
                    foreach (var line in LyricData.Flat(this, newLine))
                        Lines.Insert(index, line);
                    index++;
                }
            }
            catch (Exception ex)
            {
                // show error and store it as plaintext line
                Console.Error.WriteLine($"This line will be interpreted as plain-text due to error.\nStack trace:\n{ex.Message}");
                var newData = new EditorLineViewModel(this, LyricTime.EmptyTime, d, Guid.NewGuid(), false, 0, Guid.NewGuid());
                Lines.Insert(index, newData);
                index++;
            }
        }
        
        // set file as modified
        _file.SetModified();
    }
    
    // remove current line from data
    public void DeleteLine(EditorLineViewModel selected)
    {
        // block operation when only one line left
        if (Lines.Count <= 1) return;
        
        // decrease player active line index
        if (ActiveIndexStart > 0)
        {
            if (Lines[ActiveIndexStart].Equals(selected)) ActiveIndexStart -= 1;
            ActiveIndexEnd = -1;
        }
        
        // determine line for new selected line
        // use one line above when current one is the last, or use one line below
        var index = Lines.IndexOf(selected);
        var newSelection = index == Lines.Count - 1 ? Lines[^2] : Lines[index + 1];
        
        // use determined line as new selection
        // temporarily detach handler to avoid double-fire flicker
        SelectedLines.CollectionChanged -= Editor_SelectionChanged;
        SelectedLines.Remove(selected);
        SelectedLines.CollectionChanged += Editor_SelectionChanged;
        SelectedLines.Add(newSelection);

        // remove current line from data
        Lines.Remove(selected);
        
        // reindex LinkIndex if selected line was linked
        if (selected.Data.Linked) Reindex(selected.Data.ParentGuid);
        
        // set file as modified
        _file.SetModified();
    }
    
    // move current row up
    public void MoveLineUp(EditorLineViewModel selected, int delta = 1)
    {
        // block operation when only one line left
        if (Lines.Count <= 1) return;
        
        // get index of current line
        int index = Lines.IndexOf(selected);
        
        // block operation when trying to get over the boundary
        if (index - delta < 0) return;
        
        // unlink line if current move unlinks it
        if (selected.Data.Linked)
        {
            if (Lines[index - delta].Data.ParentGuid != selected.Data.ParentGuid)
            {
                var newLine = new EditorLineViewModel(this, selected.Data.Time, selected.Data.Text, Guid.NewGuid(),
                    false,
                    0, selected.Data.Guid);
                Lines[index] = newLine;
                // temporarily detach handler to avoid double-fire flicker
                SelectedLines.CollectionChanged -= Editor_SelectionChanged;
                SelectedLines.Remove(selected);
                SelectedLines.CollectionChanged += Editor_SelectionChanged;
                SelectedLines.Add(newLine);
            }
            
            // reindex LinkIndex to match with new alignment
            Reindex(selected.Data.ParentGuid);
        }

        // move line up to specified delta
        Lines.Move(index, index - delta);
        
        // set file as modified
        _file.SetModified();
    }
    
    // move current row down
    public void MoveLineDown(EditorLineViewModel selected, int delta = 1)
    {
        // block operation when only one line left
        if (Lines.Count <= 1) return;
        
        // get index of current line
        int index = Lines.IndexOf(selected);
        
        // block operation when trying to get over the boundary
        if (index + delta > Lines.Count - 1) return;
        
        // unlink line if current move unlinks it
        if (selected.Data.Linked)
        {
            if (Lines[index + delta].Data.ParentGuid != selected.Data.ParentGuid)
            {
                var newLine = new EditorLineViewModel(this, selected.Data.Time, selected.Data.Text, Guid.NewGuid(),
                    false,
                    0, selected.Data.Guid);
                Lines[index] = newLine;
                // temporarily detach handler to avoid double-fire flicker
                SelectedLines.CollectionChanged -= Editor_SelectionChanged;
                SelectedLines.Remove(selected);
                SelectedLines.CollectionChanged += Editor_SelectionChanged;
                SelectedLines.Add(newLine);
            }
            
            // reindex LinkIndex to match with new alignment
            Reindex(selected.Data.ParentGuid);
        }
        
        // move line down to specified delta
        Lines.Move(index, index + delta);
        
        // set file as modified
        _file.SetModified();
    }
}