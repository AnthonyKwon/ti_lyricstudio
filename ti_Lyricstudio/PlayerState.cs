namespace ti_Lyricstudio.States
{
    public enum PlayerState
    {
        Playing,
        Paused,
        Stopped,
        Nothing
    }
    
    /// <summary>
    /// State of the lyrics line associated with the editor.
    /// </summary>
    public enum EditorLineState
    {
        Normal,
        Selected,
        Editing
    }
}
