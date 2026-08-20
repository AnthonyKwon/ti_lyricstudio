using System.Text.Json;

namespace ti_lyricstudio.Models;

public class AppConfig
{
    public static AppConfig Data { get; private set; } = new();
    
    public class PlayerConfig
    {
        public uint CacheSize { get; set; } = 1000;
        public bool Mute { get; set; } = false;
        public long SyncOffset { get; set; } = 16;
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

    private static string file = "config.json";
    
    /// <summary>
    /// Load configuration from file.
    /// </summary>
    public static void Load()
    {
        // ignore if file does not exists
        if (!System.IO.File.Exists(file)) return;
        
        // load config from file
        Data = JsonSerializer.Deserialize<AppConfig>(System.IO.File.ReadAllText(file)) ?? new();
    }

    /// <summary>
    /// Save configuration to file.
    /// </summary>
    public static void Save()
    {
        string jsonData = JsonSerializer.Serialize(Data);
        System.IO.File.WriteAllText(file, jsonData);
    }
}