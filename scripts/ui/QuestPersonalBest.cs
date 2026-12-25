using System;
using System.IO;
using Godot;

namespace ThreeKingdom.UI;

internal static class QuestPersonalBest
{
    private static string _path = "user://quest-best-v1.txt";
    private static int? _saved;
    internal static int Value { get; private set; }
    internal static bool Error { get; private set; }

#if DEBUG
    internal static void UseTestProfile(string path)
    {
        _path = path;
        _saved = null;
        Value = 0;
        Error = false;
    }
#endif

    internal static void Update(int score)
    {
        Value = Math.Max(Value, score);
        if (_saved == Value) return;
        try
        {
            string path = ProjectSettings.GlobalizePath(_path);
            if (_saved == null)
            {
                _saved = File.Exists(path) && int.TryParse(File.ReadAllText(path), out var best) ? Math.Max(0, best) : 0;
                Value = Math.Max(Value, _saved.Value);
            }
            if (Value > _saved)
            {
                File.WriteAllText(path + ".tmp", Value.ToString());
                File.Move(path + ".tmp", path, true);
                _saved = Value;
            }
            Error = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!Error) GD.PushWarning("Quest personal best: " + e.Message);
            Error = true;
        }
    }
}
