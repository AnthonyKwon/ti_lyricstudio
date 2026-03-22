using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using ti_Lyricstudio.Models;
using ti_Lyricstudio.States;

namespace ti_Lyricstudio.ViewModels
{
    public partial class EditorViewModel : ViewModelBase
    {
        // original lyrics object to track
        private readonly ObservableCollection<LyricData>? _lyrics;

        // collection of the line data
        [ObservableProperty]
        private ObservableCollection<EditorLineViewModel>? _lines;

        // currently selected line from editor
        [ObservableProperty]
        private ObservableCollection<int>? _selectedLines = [];

        // player to get track current audio duration
        private readonly AudioPlayer _player;

        [ObservableProperty]
        private PlayerState _playerState = PlayerState.Nothing;

        // DispatchTimer to track lyrics syncing
        private readonly DispatcherTimer _syncTimer = new();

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
            // regsiter data updated event to lyrics collection
            _lyrics.CollectionChanged += Lyrics_DataUpdated;

            // register audio player and its state change event
            _player = player;
            _player.PlayerStateChangedEvent += Player_StateChanged;

            // initialize lyrics sync timer
            _syncTimer.Interval = TimeSpan.FromTicks(333333);
            _syncTimer.Tick += SyncTimer_Tick;
            
            // register line selection changed event
            SelectedLines.CollectionChanged += Editor_SelectionChanged;
        }
        
        public void SelectLine(int index)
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
            SelectedLines.Add(index);
        }

        /// <summary>
        /// Action when selected line is changed.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void Editor_SelectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            // ignore when lyrics or selected line is not set
            if (Lines == null || SelectedLines == null) return;

            // reset all lines to Normal state
            foreach (var line in Lines)
                line.LineState = EditorLineState.Normal;

            // when stopped: compute which lines should be active, then set in a single pass
            // to avoid intermediate false→true flicker on selected lines
            if (PlayerState is PlayerState.Stopped or PlayerState.Nothing)
            {
                HashSet<int> activeLineNumbers = [];
                foreach (int index in SelectedLines)
                    activeLineNumbers.Add(Lines[index].FlattenedLyrics.Line);

                bool noneSelected = SelectedLines.Count == 0;
                foreach (var line in Lines)
                    line.Active = noneSelected || activeLineNumbers.Contains(line.FlattenedLyrics.Line);
            }

            // mark chosen lines as selected
            foreach (int index in SelectedLines)
                Lines[index].LineState = EditorLineState.Selected;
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

                    // start the Play mode lyric-tracking thread
                    _syncTimer.Start();
                    break;
                case PlayerState.Paused:
                    // stop the Play mode lyric-tracking thread
                    _syncTimer.Stop();
                    break;
                default:
                    // mark all line as active
                    foreach (var line in Lines)
                        line.Active = true;

                    // reset active line index
                    ActiveLineIndex = -1;
                    _oldIndex = -1;

                    // stop the Play mode lyric-tracking thread
                    _syncTimer.Stop();
                    break;
            }
        }

        private void Lyrics_DataUpdated(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            // throw exception when workspace is not loaded
            if (_lyrics == null)
                throw new InvalidOperationException("UpdateLyricText can't be called without workspace loaded.");
            
            // dispose all previous lines
            if (Lines != null)
                foreach (var line in Lines)
                    line.Dispose();

            // create new flattened lyrics object
            IEnumerable<EditorLineViewModel> selection = from l in _lyrics
                                                        from t in l.Time
                                                        select new EditorLineViewModel(this, t, l.Text, _lyrics.IndexOf(l), l.Time.Count > 1);
            Lines = new(selection);
        }

        private void SyncTimer_Tick(object? sender, EventArgs e)
        {
            // ignore when workspace is not loaded
            if (_lyrics == null || Lines == null) return;
            
            // find the current line
            int newIndex = -1;
            for (int i = 0; i < Lines.Count; i++)
            {
                if (Lines[i].FlattenedLyrics.Time.TotalMillisecond <= _player.Time)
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

        public void EnterEditMode(int index, EditorEditTarget target)
        {
            if (Lines == null) return;

            _wasPlayingBeforeEdit = _player.State == PlayerState.Playing;
            if (_wasPlayingBeforeEdit)
                _player.Pause();

            Lines[index].EditTarget = target;
            Lines[index].LineState = EditorLineState.Editing;
            IsEditing = true;
        }

        public void ExitEditMode(bool commit)
        {
            if (Lines == null || SelectedLines == null) return;

            if (commit && SelectedLines.Count == 1)
                UpdateLyricText();

            // reset editing line back to Selected
            foreach (int idx in SelectedLines)
            {
                if (Lines[idx].LineState == EditorLineState.Editing)
                    Lines[idx].LineState = EditorLineState.Selected;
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
            int flattenedIndex = SelectedLines[0];
            int index = Lines[flattenedIndex].FlattenedLyrics.Line;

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
        }
    }
}
