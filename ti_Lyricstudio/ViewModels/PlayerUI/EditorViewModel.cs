using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls.Shapes;
using CommunityToolkit.Mvvm.Input;
using ti_Lyricstudio.Models;
using ti_Lyricstudio.States;

namespace ti_Lyricstudio.ViewModels;

public partial class EditorViewModel : ViewModelBase
{
    // original lyrics object to track
    private readonly ObservableCollection<LyricData>? _lyrics;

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

    public EditorViewModel(ObservableCollection<LyricData> lyrics, AudioPlayer player)
    {
        // register lyrics collection
        _lyrics = lyrics;
        // register data updated event to lyrics collection
        _lyrics.CollectionChanged += Lyrics_DataUpdated;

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
        if (_lyrics == null || Lines == null) return;
            
        // synchronise the player state
        PlayerState = _player.State;
            
        switch (_player.State)
        {
            case PlayerState.Playing:
                // do not enter play mode when lyrics or player is not initialized
                if (_lyrics == null) return;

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
        if (_lyrics == null)
            throw new InvalidOperationException("UpdateLyricText can't be called without workspace loaded.");

        // cache the old selections by timestamp object
        var oldSelections = SelectedLines.Select(l => l.FlattenedLyrics.Time).ToList();
            
        // dispose all previous lines
        if (Lines != null)
            foreach (var line in Lines)
                line.Dispose();

        // create new flattened lyrics object
        IEnumerable<EditorLineViewModel> selection = from l in _lyrics
            from t in l.Time
            select new EditorLineViewModel(this, t, l.Text, _lyrics.IndexOf(l), l.Time.Count > 1, l.Time.IndexOf(t));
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
        if (_lyrics == null || Lines == null) return;
            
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
        if (newIndex >= 0) Console.WriteLine($"{_player.Time} => {Lines[newIndex].FlattenedLyrics}"); //debug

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

        if (commit && SelectedLines.Count == 1)
            UpdateLyricText();

        // reset editing line back to Selected
        foreach (var line in SelectedLines)
        {
            if (line.LineState == EditorLineState.Editing)
                line.LineState = EditorLineState.Selected;
        }

        IsEditing = false;

        if (_wasPlayingBeforeEdit)
        {
            _player.Play();
            _wasPlayingBeforeEdit = false;
        }
    }

    // update text of the current line
    [RelayCommand]
    private void UpdateLyricText()
    {
        // throw exception when workspace is not loaded
        if (_lyrics == null || Lines == null)
            throw new InvalidOperationException("UpdateLyricText can't be called without workspace loaded.");
            
        // throw exception when no line is selected
        if (SelectedLines == null || SelectedLines.Count == 0)
            throw new InvalidOperationException("UpdateLyricText can't be called without any line selected.");
            
        // throw exception when multiple lines are selected
        // this is not implemented yet
        if (SelectedLines.Count > 1)
            throw new InvalidOperationException("Updating multiple lines simultaneously is not supported.");
            
        // find index for LyricData and FlattenedLyricData
        int flattenedIndex = Lines.IndexOf(SelectedLines[0]);
        int index = SelectedLines[0].FlattenedLyrics.Line;

        switch (Lines[flattenedIndex].EditTarget)
        {
            case EditorEditTarget.Time:
                int timestampIndex = 0;
                for (int i = flattenedIndex - 1; i >= 0 && Lines[i].FlattenedLyrics.Line == index; i++)
                    timestampIndex++;
                    
                // update the text of the current line
                _lyrics[index].Time[timestampIndex] = Lines[flattenedIndex].FlattenedLyrics.Time;
                break;
            case EditorEditTarget.Text:
                // update the text of the current line
                _lyrics[index].Text = Lines[flattenedIndex].FlattenedLyrics.Text;
                break;
        }
            
        // change the current line state back to select mode
        Lines[flattenedIndex].LineState = EditorLineState.Selected;
        
        // rebuild the flattened data
        // this is required to synchronise linked lines
        Lyrics_DataUpdated(this, null);
    }

    // set time of current row
    public void SetTime(EditorLineViewModel line)
    {
        // ignore when workspace is not initialized
        if (_lyrics == null || Lines == null) return;
        
        // delay to apply on timestamp
        const int internalDelay = -150;
        long configuredDelay = 0;  //TODO: get delay from Settings
        // get delay-applied timestamp
        long timestampWithDelay = _player.Time + internalDelay + configuredDelay > 0 ?
            _player.Time + internalDelay + configuredDelay : 0;
        
        // create new timestamp object
        LyricTime newTime = LyricTime.From(timestampWithDelay);

        // get index of previous timestamp
        int index = line.FlattenedLyrics.Line;
        int timestampIndex = line.FlattenedLyrics.LinkIndex;
        
        // change timestamp of target line to new one
        line.FlattenedLyrics.Time = newTime;
        _lyrics[line.FlattenedLyrics.Line].Time[timestampIndex] = newTime;
        
        // move focus to next line
        int nextLineIndex = index + 1 < Lines.Count - 1 ? index + 1 : Lines.Count - 1;
        SelectedLines.Clear();
        SelectedLines.Add(Lines[nextLineIndex]);
    }
    
    // insert new row below current one
    public void AddRow(EditorLineViewModel line)
    {
        // ignore when workspace is not initialized
        if (_lyrics == null || Lines == null) return;
        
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
            _lyrics.Insert(index + 1, newData);
            return;
        }
        
        // insert timestamp instead for linked line
        _lyrics[line.FlattenedLyrics.Line].Time.Insert(line.FlattenedLyrics.LinkIndex + 1, newTime);
        Lyrics_DataUpdated(this, null);
    }

    public void AppendRowFromClipboard(EditorLineViewModel line, string rawData)
    {
        // ignore when workspace is not initialized
        if (_lyrics == null || Lines == null) return;
        
        // get index of first inserted line
        int index = line.FlattenedLyrics.Line + 1;
        
        // split raw data by line break
        string[] rawDataSplit = rawData.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);

        // convert each line to LyricData and insert it
        _lyrics.CollectionChanged -= Lyrics_DataUpdated;
        foreach (var d in rawDataSplit)
        {
            var data = LRCHandler.From(d);
            if (data is not LyricData newLine) continue;
            _lyrics.Insert(index, newLine);
            index++;
        }
        _lyrics.CollectionChanged += Lyrics_DataUpdated;
        Lyrics_DataUpdated(this, null);
    }
    
    // remove current row from data
    public void DeleteRow(EditorLineViewModel line)
    {
        // ignore when workspace is not initialized
        if (_lyrics == null || Lines == null) return;
        
        // block operation when only one timestamp left
        if (Lines.Count <= 1) return;
        
        // check if current line is not linked line
        if (!line.FlattenedLyrics.Linked)
        {
            // get unflattened index of current line
            int index = line.FlattenedLyrics.Line;

            // remove row from LyricData collection
            _lyrics.RemoveAt(index);

            return;
        }
        
        // remove current timestamp instead for linked line
        _lyrics[line.FlattenedLyrics.Line].Time.RemoveAt(line.FlattenedLyrics.LinkIndex);
        Lyrics_DataUpdated(this, null);
    }
    
    // move current row up
    public void MoveRowUp(EditorLineViewModel line, int delta = 1)
    {
        // ignore when workspace is not initialized
        if (_lyrics == null || Lines == null) return;
        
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
            _lyrics.Move(oldIndex, newIndex);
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
            _lyrics[line.FlattenedLyrics.Line].Time.RemoveAt(line.FlattenedLyrics.LinkIndex);
            
            // add unlinked line to target location
            _lyrics.Insert(line.FlattenedLyrics.Line - 1, data);
            return;
        }
        
        // move inside the timestamp
        int oldLinkIndex = line.FlattenedLyrics.LinkIndex;
        int newLinkIndex = line.FlattenedLyrics.LinkIndex - delta;
        _lyrics[line.FlattenedLyrics.Line].Time.Move(oldLinkIndex, newLinkIndex);
        Lyrics_DataUpdated(this, null);
    }
    
    // move current row down
    public void MoveRowDown(EditorLineViewModel line, int delta = 1)
    {
        // ignore when workspace is not initialized
        if (_lyrics == null || Lines == null) return;
        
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
            _lyrics.Move(oldIndex, newIndex);
            return;
        }

        // check if user trying to move outside linked line
        if (line.FlattenedLyrics.LinkIndex + delta > _lyrics[line.FlattenedLyrics.Line].Time.Count - 1)
        {
            // create separate line to unlink
            LyricData data = new();
            data.Time.Add(line.FlattenedLyrics.Time);
            data.Text = line.FlattenedLyrics.Text;
            
            // unlink line from current one
            _lyrics[line.FlattenedLyrics.Line].Time.RemoveAt(line.FlattenedLyrics.LinkIndex);
            
            // add unlinked line to target location
            _lyrics.Insert(line.FlattenedLyrics.Line + 1, data);
            return;
        }
        
        // move inside the timestamp
        int oldLinkIndex = line.FlattenedLyrics.LinkIndex;
        int newLinkIndex = line.FlattenedLyrics.LinkIndex + delta;
        _lyrics[line.FlattenedLyrics.Line].Time.Move(oldLinkIndex, newLinkIndex);
        Lyrics_DataUpdated(this, null);
    }
}