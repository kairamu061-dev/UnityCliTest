using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the story map keeps while the game runs, across scene loads (memory only): how many stages of each map are
/// cleared, which map is open, and the stage whose scene (an adventure, a cutscene) is being played, so the map can
/// clear it and play the unlock when that scene comes back finished.
/// </summary>
public static class StorySession
{
    static readonly Dictionary<string, int> s_Cleared = new Dictionary<string, int>();

    public static int MapIndex { get; set; }
    /// <summary>The map (its asset name) and stage whose scene is open; null when none is.</summary>
    public static (string map, int stage)? Playing { get; set; }

    public static int ClearedOf(string map) => s_Cleared.TryGetValue(map, out var n) ? n : 0;
    public static void SetCleared(string map, int count) => s_Cleared[map] = count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        s_Cleared.Clear();
        MapIndex = 0;
        Playing = null;
    }
}
