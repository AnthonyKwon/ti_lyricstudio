using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using CommunityToolkit.Mvvm.Input;
using ti_Lyricstudio.Models;
using ti_Lyricstudio.States;

namespace ti_Lyricstudio.ViewModels;

public partial class EditorViewModel : ViewModelBase
{
    // current file of the workspace
    private readonly LyricFile _file;
    
    // collection of the line data
    [ObservableProperty]
    private ObservableCollection<EditorLineViewModel>? _lines;

    // currently selected line from editor
    public readonly ObservableCollection<EditorLineViewModel> SelectedLines = new();

    // player to get track current audio duration
    private readonly AudioPlayer _player;

    [ObservableProperty]
    private PlayerState _playerState = PlayerState.Nothing;

    // whether a line is currently in edit mode
    [ObservableProperty]
    private bool _isEditing;

    // tracks if playback was active before entering edit mode
    private bool _wasPlayingBeforeEdit;
        
    // index of the currently active (playing) line
    [ObservableProperty]
    private int _activeLineIndex = -1;
    private int _oldIndex = -1;

    [ObservableProperty]
    private double _editorHeight;
    
    [ObservableProperty]
    private double _virtualRange = 0.5;

    public EditorViewModel(LyricFile file, AudioPlayer player)
    {
        // register lyrics collection
        _file = file;
        // register data updated event to lyrics collection
        _file.Lines.CollectionChanged += Lyrics_DataUpdated;

        // register audio player and its state change event
        _player = player;
        _player.StateChangedEvent += Player_StateChanged;

        // register line selection changed event
        SelectedLines.CollectionChanged += Editor_SelectionChanged;
    }
        
    public void SelectLine(EditorLineViewModel line)
    {
        // throw exception when called without actual line selection
        if (SelectedLines == null)
            throw new InvalidOperationException("SelectLine can't be called without any line selected.");
            
        // purge modification when user selected new line from edit mode
        if (IsEditing)
            ExitEditMode(false);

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
        // ignore when lyrics is not set
        if (Lines == null) return;

        // reset all lines to Normal state
        foreach (var line in Lines)
            line.LineState = EditorLineState.Normal;

        // when stopped: compute which lines should be active, then set in a single pass
        // to avoid intermediate false→true flicker on selected lines
        if (PlayerState is PlayerState.Stopped or PlayerState.Nothing)
        {
            HashSet<int> activeLineNumbers = [];
            foreach (var line in SelectedLines)
                activeLineNumbers.Add(line.FlattenedLyrics.Line);

            bool noneSelected = SelectedLines.Count == 0;
            foreach (var line in Lines)
                line.Active = noneSelected || activeLineNumbers.Contains(line.FlattenedLyrics.Line);
        }

        // mark chosen lines as selected
        foreach (var line in SelectedLines)
            line.LineState = EditorLineState.Selected;
    }

    private void Player_StateChanged(object? sender, PlayerState oldState)
    {
        // ignore when workspace is not loaded
        if (Lines == null) return;
            
        // synchronise the player state
        PlayerState = _player.State;
            
        switch (_player.State)
        {
            case PlayerState.Playing:
                // reset active line when player was stopped
                if (oldState == PlayerState.Stopped)
                    ActiveLineIndex = -1;

                // unmark all line as inactive
                foreach (var line in Lines)
                    line.Active = false;

                break;
            case PlayerState.Paused:
                break;
            default:
                // mark all line as active
                foreach (var line in Lines)
                    line.Active = true;

                // reset active line index
                ActiveLineIndex = -1;
                _oldIndex = -1;

                break;
        }
    }

    private void Lyrics_DataUpdated(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        // throw exception when workspace is not loaded
        // cache the old selections by timestamp object
        var oldSelections = SelectedLines.Select(l => l.FlattenedLyrics.Time).ToList();
            
        // dispose all previous lines
        if (Lines != null)
            foreach (var line in Lines)
                line.Dispose();

        // create new flattened lyrics object
        IEnumerable<EditorLineViewModel> selection = from l in _file.Lines
            from t in l.Time
            select new EditorLineViewModel(this, t, l.Text, _file.Lines.IndexOf(l), l.Time.Count > 1, l.Time.IndexOf(t));
        Lines = new(selection);
        
        // re-sync selection with newly flattened object
        SelectedLines.CollectionChanged -= Editor_SelectionChanged;
        SelectedLines.Clear();
        foreach (var line in Lines.Where(l => oldSelections.Contains(l.FlattenedLyrics.Time)))
        {
            line.LineState = EditorLineState.Selected;
            SelectedLines.Add(line);
        }
        SelectedLines.CollectionChanged += Editor_SelectionChanged;
    }

    // called on each UI timer tick to update lyric sync
    public void Tick()
    {
        // ignore when workspace is not loaded
        if (Lines == null) return;
            
        // find the current line
        int newIndex = -1;
        int lookAheadTime = 16;  // look ahead time (in milliseconds)
        for (int i = 0; i < Lines.Count; i++)
        {
            if (Lines[i].FlattenedLyrics.Time.TotalMillisecond <= _player.Time + lookAheadTime)
                newIndex = i;
            else break;
        }
            
        // skip if index is not changed
        if (newIndex == _oldIndex) return;

        // unmark last line as inactive
        if (_oldIndex >= 0) Lines[_oldIndex].Active = false;
            
        // mark current line as active
        if (newIndex >= 0) Lines[newIndex].Active = true;

        // set new active line based on current index
        ActiveLineIndex = newIndex;
        _oldIndex = newIndex;
    }

    public void EnterEditMode(EditorLineViewModel line, EditorEditTarget target)
    {
        if (Lines == null) return;

        _wasPlayingBeforeEdit = _player.State == PlayerState.Playing;
        if (_wasPlayingBeforeEdit)
            _player.Pause();

        line.EditTarget = target;
        line.LineState = EditorLineState.Editing;
        IsEditing = true;
    }

    public void ExitEditMode(bool commit)
    {
        if (Lines == null) return;

        if (commit && SelectedLines.Count >= 1)
            UpdateLyricText();

        // reset editing line back to Selected
        foreach (var line in SelectedLines)
        {
            if (line.LineState == EditorLineState.Editing)
                line.LineState = EditorLineState.Selected;
        }

        IsEditing = false;

        // resume playback and sync lyrics once
        if (_wasPlayingBeforeEdit)
        {
            _player.Play();
            ActiveLineIndex -= 1;
            _oldIndex -= 1;
            _wasPlayingBeforeEdit = false;
        }
    }

    // update text of the current line
    [RelayCommand]
    private void UpdateLyricText()
    {
        // throw exception when workspace is not loaded
        if (Lines == null)
            throw new InvalidOperationException("UpdateLyricText can't be called without workspace loaded.");
            
        // throw exception when no line is selected
        if (SelectedLines == null || SelectedLines.Count == 0)
            throw new InvalidOperationException("UpdateLyricText can't be called without any line selected.");

        foreach (var line in SelectedLines)
        {
            // find index for LyricData and FlattenedLyricData
            int index = line.FlattenedLyrics.Line;

            switch (line.EditTarget)
            {
                case EditorEditTarget.Time:
                    int timestampIndex = 0;
                    for (int i = Lines.IndexOf(line) - 1; i >= 0 && Lines[i].FlattenedLyrics.Line == index; i++)
                        timestampIndex++;

                    // update the text of the current line
                    _file.Lines[index].Time[timestampIndex] = line.FlattenedLyrics.Time;
                    break;
                case EditorEditTarget.Text:
                    // update the text of the current line
                    _file.Lines[index].Text = line.FlattenedLyrics.Text;
                    break;
            }

            // change the current line state back to select mode
            line.LineState = EditorLineState.Selected;
        }

        // rebuild the flattened data
        // this is required to synchronise linked lines
        Lyrics_DataUpdated(this, null);
    }

    // set time of current row
    public void SetTime()
    {
        // ignore when workspace is not initialized
        if (Lines == null) return;
        // ignore when no lines are selected
        if (SelectedLines.Count == 0) return;
        
        // delay to apply on timestamp
        const int internalDelay = -150;
        long configuredDelay = 0;  //TODO: get delay from Settings
        // get delay-applied timestamp
        long timestampWithDelay = _player.Time + internalDelay + configuredDelay > 0 ?
            _player.Time + internalDelay + configuredDelay : 0;
        
        // create new timestamp object
        LyricTime newTime = LyricTime.From(timestampWithDelay);

        // get index of previous timestamp
        var line = SelectedLines.First();
        int index = line.FlattenedLyrics.Line;
        int timestampIndex = line.FlattenedLyrics.LinkIndex;
        
        // change timestamp of target line to new one
        line.FlattenedLyrics.Time = newTime;
        _file.Lines[line.FlattenedLyrics.Line].Time[timestampIndex] = newTime;
        
        // move focus to next line
        int nextLineIndex = index + 1 < Lines.Count - 1 ? index + 1 : Lines.Count - 1;
        SelectedLines.Clear();
        SelectedLines.Add(Lines[nextLineIndex]);
    }
    
    // insert new row below current one
    public void AddRow(EditorLineViewModel line)
    {
        // ignore when workspace is not initialized
        if (Lines == null) return;
        
        // create new LyricTime object to insert
        LyricTime newTime = LyricTime.From(line.FlattenedLyrics.Time.TotalMillisecond);

        // check if current line is not linked line
        if (!line.FlattenedLyrics.Linked)
        {
            // create empty LyricData object to insert
            LyricData newData = new();
            newData.Time.Add(newTime);

            // get unflattened index of current line
            int index = line.FlattenedLyrics.Line;

            // insert row to LyricData collection
            _file.Lines.Insert(index + 1, newData);
            return;
        }
        
        // insert timestamp instead for linked line
        _file.Lines[line.FlattenedLyrics.Line].Time.Insert(line.FlattenedLyrics.LinkIndex + 1, newTime);
        Lyrics_DataUpdated(this, null);
    }

    public void AppendRowFromClipboard(EditorLineViewModel line, string rawData)
    {
        // ignore when workspace is not initialized
        if (Lines == null) return;
        
        // get index of first inserted line
        int index = line.FlattenedLyrics.Line + 1;
        
        // split raw data by line break
        string[] rawDataSplit = rawData.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);

        // convert each line to LyricData and insert it
        _file.Lines.CollectionChanged -= Lyrics_DataUpdated;
        foreach (var d in rawDataSplit)
        {
            try
            {
                var data = LRCHandler.From(d);
                if (data is LyricHeader newHeader)
                    _file.Headers.Add(newHeader);
                else if (data is LyricData newLine)
                    _file.Lines.Insert(index, newLine);
                index++;
            }
            catch (Exception ex)
            {
                // show error and store it as plain-text
                Console.WriteLine($"This line will be interpreted as plain-text due to error. Reason:\n{ex.Message}");
                _file.Lines.Add(new LyricData { Time = [LyricTime.EmptyTime], Text = d });
            }
        }
        _file.Lines.CollectionChanged += Lyrics_DataUpdated;
        Lyrics_DataUpdated(this, null);
    }
    
    // remove current row from data
    public void DeleteRow(EditorLineViewModel line)
    {
        // ignore when workspace is not initialized
        if (Lines == null) return;
        
        // block operation when only one timestamp left
        if (Lines.Count <= 1) return;
        
        // decrease player active line index
        if (ActiveLineIndex > 0 && Lines[ActiveLineIndex].FlattenedLyrics == line.FlattenedLyrics)
        {
            ActiveLineIndex -= 1;
            _oldIndex -= 1;
        }
        
        // check if current line is not linked line
        if (!line.FlattenedLyrics.Linked)
        {
            // get unflattened index of current line
            int index = line.FlattenedLyrics.Line;

            // remove row from LyricData collection
            _file.Lines.RemoveAt(index);

            return;
        }
        
        // remove current timestamp instead for linked line
        _file.Lines[line.FlattenedLyrics.Line].Time.RemoveAt(line.FlattenedLyrics.LinkIndex);
        Lyrics_DataUpdated(this, null);
    }
    
    // move current row up
    public void MoveRowUp(EditorLineViewModel line, int delta = 1)
    {
        // ignore when workspace is not initialized
        if (Lines == null) return;
        
        // block operation when only one timestamp left
        if (Lines.Count <= 1) return;
        
        // block operation when trying to get over the boundary
        if (Lines.IndexOf(line) - delta < 0) return;
        
        // check if current line is not linked line
        if (!line.FlattenedLyrics.Linked)
        {
            // get unflattened index of current line
            int oldIndex = line.FlattenedLyrics.Line;
            int newIndex = oldIndex - delta > 0 ? oldIndex - delta : 0;

            // move row to new index
            _file.Lines.Move(oldIndex, newIndex);
            return;
        }

        // check if user trying to move outside linked line
        if (line.FlattenedLyrics.LinkIndex - delta < 0)
        {
            // create separate line to unlink
            LyricData data = new();
            data.Time.Add(line.FlattenedLyrics.Time);
            data.Text = line.FlattenedLyrics.Text;
            
            // unlink line from current one
            _file.Lines[line.FlattenedLyrics.Line].Time.RemoveAt(line.FlattenedLyrics.LinkIndex);
            
            // add unlinked line to target location
            _file.Lines.Insert(line.FlattenedLyrics.Line - 1, data);
            return;
        }
        
        // move inside the timestamp
        int oldLinkIndex = line.FlattenedLyrics.LinkIndex;
        int newLinkIndex = line.FlattenedLyrics.LinkIndex - delta;
        _file.Lines[line.FlattenedLyrics.Line].Time.Move(oldLinkIndex, newLinkIndex);
        Lyrics_DataUpdated(this, null);
    }
    
    // move current row down
    public void MoveRowDown(EditorLineViewModel line, int delta = 1)
    {
        // ignore when workspace is not initialized
        if (Lines == null) return;
        
        // block operation when only one timestamp left
        if (Lines.Count <= 1) return;
        
        // block operation when trying to get over the boundary
        if (Lines.IndexOf(line) + delta > Lines.Count - 1) return;
        
        // check if current line is not linked line
        if (!line.FlattenedLyrics.Linked)
        {
            // get unflattened index of current line
            int oldIndex = line.FlattenedLyrics.Line;
            int newIndex = oldIndex + delta < Lines.Count - 1 ? oldIndex + delta : Lines.Count - 1;

            // move row to new index
            _file.Lines.Move(oldIndex, newIndex);
            return;
        }

        // check if user trying to move outside linked line
        if (line.FlattenedLyrics.LinkIndex + delta > _file.Lines[line.FlattenedLyrics.Line].Time.Count - 1)
        {
            // create separate line to unlink
            LyricData data = new();
            data.Time.Add(line.FlattenedLyrics.Time);
            data.Text = line.FlattenedLyrics.Text;
            
            // unlink line from current one
            _file.Lines[line.FlattenedLyrics.Line].Time.RemoveAt(line.FlattenedLyrics.LinkIndex);
            
            // add unlinked line to target location
            _file.Lines.Insert(line.FlattenedLyrics.Line + 1, data);
            return;
        }
        
        // move inside the timestamp
        int oldLinkIndex = line.FlattenedLyrics.LinkIndex;
        int newLinkIndex = line.FlattenedLyrics.LinkIndex + delta;
        _file.Lines[line.FlattenedLyrics.Line].Time.Move(oldLinkIndex, newLinkIndex);
        Lyrics_DataUpdated(this, null);
    }
}