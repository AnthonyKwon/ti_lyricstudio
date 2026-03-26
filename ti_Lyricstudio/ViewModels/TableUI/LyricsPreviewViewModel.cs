using System;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ti_Lyricstudio.Models;

namespace ti_Lyricstudio.ViewModels
{
    public partial class LyricsPreviewViewModel : ViewModelBase
    {
        // current file of the workspace
        private readonly LyricFile _file;

        // player to get track current audio duration
        private readonly AudioPlayer _player;

        [ObservableProperty]
        private string _currentLine = string.Empty;

        [ObservableProperty]
        private string _nextLine1 = string.Empty;

        [ObservableProperty]
        private string _nextLine2 = string.Empty;

        // DispatchTimer to track lyrics
        private readonly DispatcherTimer _lyricsTimer = new();

        public LyricsPreviewViewModel(LyricFile file, AudioPlayer player)
        {
            _file = file;
            _player = player;

            _lyricsTimer.Interval = TimeSpan.FromTicks(166667);
            _lyricsTimer.Tick += LyricsTimer_Tick;
        }

        private void LyricsTimer_Tick(object? sender, EventArgs e)
        {
            int current = -1, next1 = -1, next2 = -1;

            // find current part of lyrics
            for (int i = 0; i < _file.Lines.Count; i++)
            {
                for (int j = 0; j < _file.Lines[i].Time.Count; j++)
                {
                    // compare current time and current target time
                    if (_player.Time >= _file.Lines[i].Time[j].TotalMillisecond)
                    {
                        // ignore current time marker if it's empty or not set
                        if (_file.Lines[i].Time[j].Empty) continue;

                        current = i;
                        next1 = j + 1 < _file.Lines[i].Time.Count ? i :
                            (i + 1 < _file.Lines.Count ? i + 1 : -1);
                        next2 = j + 2 < _file.Lines[i].Time.Count ? i :
                            (i + 1 < _file.Lines.Count && 1 < _file.Lines[i + 1].Time.Count ? i + 1 :
                            (i + 2 < _file.Lines.Count ? i + 2 : -1));
                    }
                    else
                        break;
                }
            }

            // show next lines only if currentLine is not reached to first line
            if (current + next1 + next2 == -3)
            {
                next1 = 0;
                next2 = 1;
            }

            // update each line to found lyrics
            CurrentLine = _file.Lines.ElementAtOrDefault(current)?.Text ?? string.Empty;
            NextLine1 = _file.Lines.ElementAtOrDefault(next1)?.Text ?? string.Empty;
            NextLine2 = _file.Lines.ElementAtOrDefault(next2)?.Text ?? string.Empty;
        }

        public void Start()
        {
            _lyricsTimer.Start();
        }

        public void Stop()
        {
            _lyricsTimer.Stop();

            CurrentLine = string.Empty;
            NextLine1 = string.Empty;
            NextLine2 = string.Empty;
        }
    }
}
