using System.IO;

using Godot;

namespace BabelRushR.Game.Bootstrap;

public class ContentsInfo
{
    // temp
    public const string RelativePackPath =
    #if TOOLS
        "../Contents";
    #else
        "./Contents";
    #endif

    public static string GetContentsDirectoryPath()
    {
    #if TOOLS
        var baseDir = ProjectSettings.GlobalizePath("res://");
        if (string.IsNullOrEmpty(baseDir)) baseDir = Directory.GetCurrentDirectory();
    #else
        var baseDir = Path.GetDirectoryName(OS.GetExecutablePath()) ?? Directory.GetCurrentDirectory();
    #endif
        return Path.GetFullPath(Path.Combine(baseDir, RelativePackPath));
    }
}
