using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class StoryLine
{
    public StoryLine(string speaker, string text)
    {
        Speaker = speaker;
        Text = text;
    }

    /// <summary>Empty for narration.</summary>
    public string Speaker { get; }
    public string Text { get; }
}

public sealed class StoryChapter
{
    public StoryChapter(string title, Vector2 mapPosition, params StoryLine[] lines)
    {
        Title = title;
        MapPosition = mapPosition;
        Lines = lines;
    }

    public StoryChapter(string title, Vector2 mapPosition, string sceneName, params StoryLine[] lines) : this(title, mapPosition, lines)
    {
        SceneName = sceneName;
    }

    /// <summary>The scene this stage plays (an adventure, a cutscene); empty when its lines are read on the map.</summary>
    public string SceneName { get; } = "";
    public bool PlaysScene => !string.IsNullOrEmpty(SceneName);

    public string Title { get; }
    /// <summary>Where the icon sits on the map, 0–1 from the top-left corner.</summary>
    public Vector2 MapPosition { get; }
    public IReadOnlyList<StoryLine> Lines { get; }
}

public enum StoryStageState { Locked, Current, Cleared }

/// <summary>
/// A straight chain of stages: clearing the current stage unlocks the next one. No UI, so the map screen
/// can animate however it likes while the progress itself is already settled.
/// </summary>
public sealed class StoryProgress
{
    readonly List<StoryChapter> m_Chapters;

    public StoryProgress(IEnumerable<StoryChapter> chapters)
    {
        m_Chapters = new List<StoryChapter>(chapters);
    }

    public event Action Changed;

    public IReadOnlyList<StoryChapter> Chapters => m_Chapters;
    public int Count => m_Chapters.Count;
    public int ClearedCount { get; private set; }
    public bool IsComplete => ClearedCount >= m_Chapters.Count;
    /// <summary>The stage to play next, or -1 when everything is cleared.</summary>
    public int CurrentIndex => IsComplete ? -1 : ClearedCount;

    public StoryStageState StateOf(int index) =>
        index < ClearedCount ? StoryStageState.Cleared
        : index == ClearedCount ? StoryStageState.Current
        : StoryStageState.Locked;

    /// <summary>Clears the current stage. Replaying a cleared stage, or skipping ahead, changes nothing.</summary>
    public bool Complete(int index)
    {
        if (index != CurrentIndex)
            return false;
        ClearedCount++;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Puts back a saved count (no event: nothing changed for the player).</summary>
    public void Restore(int clearedCount) => ClearedCount = Mathf.Clamp(clearedCount, 0, m_Chapters.Count);

    public void Reset()
    {
        if (ClearedCount == 0)
            return;
        ClearedCount = 0;
        Changed?.Invoke();
    }
}
