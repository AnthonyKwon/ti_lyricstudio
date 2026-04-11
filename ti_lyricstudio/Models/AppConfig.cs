namespace ti_lyricstudio.Models;

public class AppConfig
{
    public static AppConfig Data { get; private set; } = new();
    
    public class PlayerConfig
    {
        public uint CacheSize { get; set; } = 1000;
        public bool Mute { get; set; } = false;
        public long SyncOffset { get; set; } = 0;
        public int Volume { get; set; } = 100;
    }
    public PlayerConfig Player = new();

    public class EditorConfig
    {
        public double FontSize { get; set; } = 26d;
        public double Height { get; set; } = 51d;
        public double TimestampMinWidth  { get; set; } = 95d;
    }
    public EditorConfig Editor = new();
}