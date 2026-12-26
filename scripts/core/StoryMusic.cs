using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace ThreeKingdom.Core;

internal static class StoryMusic
{
    internal const string Folder = "user://mods/bgm/";
    private const string BuiltIn = "res://assets/bgm/";
    internal static bool Valid(string? name) => name is "" or "silent" || name is { Length: > 4 and <= 180 } &&
        !name.StartsWith('.') && !name.Any(c => char.IsControl(c) || "/\\:*?\"<>|".Contains(c)) &&
        (name.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase));

    internal static IEnumerable<string> Tracks()
    {
        string[] custom = DirAccess.DirExistsAbsolute(Folder) ? DirAccess.GetFilesAt(Folder) : Array.Empty<string>();
        return ResourceLoader.ListDirectory(BuiltIn).Concat(custom).Where(Valid)
            .Where(s => s != "silent" && s != "").Distinct().OrderBy(s => s);
    }

    internal static AudioStream? Load(string name)
    {
        if (!Valid(name) || name is "" or "silent") return null;
        string path = Folder + name;
        if (Godot.FileAccess.FileExists(path))
        {
            try
            {
                var file = new FileInfo(ProjectSettings.GlobalizePath(path));
                if (file.Length is > 0 and <= 67108864)
                {
                    AudioStream? stream = name.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)
                        ? AudioStreamOggVorbis.LoadFromFile(path) : AudioStreamMP3.LoadFromFile(path);
                    if (stream != null && stream.GetLength() > 0) return stream;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                GD.PushWarning(ex.Message);
            }
        }
        return ResourceLoader.Exists(BuiltIn + name) ? GD.Load<AudioStream>(BuiltIn + name) : null;
    }
}
