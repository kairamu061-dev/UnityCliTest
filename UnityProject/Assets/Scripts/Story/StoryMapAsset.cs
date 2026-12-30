using System;
using System.Collections.Generic;
using UnityEngine;

public enum StoryTerrainKind
{
    /// <summary>A closed, smoothed shape with a coastline. Stage icons must sit on one.</summary>
    [InspectorName("陸")] Land,
    /// <summary>A closed, smoothed shape without an outline (desert, lake, snowfield...).</summary>
    [InspectorName("エリア（砂漠・湖・雪原など）")] Area,
    /// <summary>An open, smoothed line; size is its width in pixels.</summary>
    [InspectorName("川（大きさ = 太さ px）")] River,
    /// <summary>A circle at each point; size is the radius as a share of the map height.</summary>
    [InspectorName("木（大きさ = 半径、高さに対する割合）")] Trees,
    /// <summary>A snow-capped mountain at each point; size is its height as a share of the map height.</summary>
    [InspectorName("山（大きさ = 高さ、高さに対する割合）")] Peaks,
}

/// <summary>How the route that leads to a stage is drawn.</summary>
public enum StoryRouteStyle { [InspectorName("道")] Road, [InspectorName("点線の航路")] SeaRoute }

[Serializable]
public sealed class StoryTerrainLayer
{
    public StoryTerrainKind kind;
    public Color color = Color.gray;
    public float size = 1f;
    [Tooltip("0–1 from the top-left corner of the map.")]
    public List<Vector2> points = new List<Vector2>();
}

[Serializable]
public sealed class StorySpeaker
{
    public string name;
    public Color color = Color.gray;
}

[Serializable]
public sealed class StoryLineEntry
{
    [Tooltip("Empty for narration.")]
    public string speaker;
    [TextArea(2, 4)] public string text;
}

[Serializable]
public sealed class StoryStageEntry
{
    public string title;
    [Tooltip("0–1 from the top-left corner of the map.")]
    public Vector2 position;
    [Tooltip("How far the route from the previous stage bows out, as a share of its length; the sign picks the side.")]
    public float routeBend = 0.15f;
    public StoryRouteStyle routeStyle = StoryRouteStyle.Road;
    [Tooltip("Empty: the lines are read on the map. Otherwise the scene (in the build) this stage plays, e.g. Adventure or Cutscene; playing it to the end clears the stage.")]
    public string sceneName = "";
    public List<StoryLineEntry> lines = new List<StoryLineEntry>();

    public bool PlaysScene => !string.IsNullOrEmpty(sceneName);
}

/// <summary>
/// One story map as data: the terrain, the stages along a straight chain, their stories and the speakers'
/// colors. A new map is a new asset; the map screen and its tests need no code changes.
/// </summary>
[CreateAssetMenu(menuName = "Story/Story Map")]
public sealed class StoryMapAsset : ScriptableObject
{
    [Tooltip("Shown on the part button, e.g. 第1部.")]
    public string partLabel = "第1部";
    public string title = "";
    public Color seaColor = new Color(0.08f, 0.19f, 0.24f);
    public List<StoryTerrainLayer> terrain = new List<StoryTerrainLayer>();
    public List<StorySpeaker> speakers = new List<StorySpeaker>();
    public List<StoryStageEntry> stages = new List<StoryStageEntry>();

    public StoryChapter[] CreateChapters()
    {
        var chapters = new StoryChapter[stages.Count];
        for (var i = 0; i < stages.Count; i++)
        {
            var stage = stages[i];
            var lines = new StoryLine[stage.lines.Count];
            for (var j = 0; j < lines.Length; j++)
                lines[j] = new StoryLine(stage.lines[j].speaker ?? "", stage.lines[j].text ?? "");
            chapters[i] = new StoryChapter(stage.title, stage.position, stage.sceneName ?? "", lines);
        }
        return chapters;
    }

    /// <summary>The speaker's portrait color, or a neutral gray for anyone not listed.</summary>
    public Color SpeakerColor(string speaker)
    {
        foreach (var entry in speakers)
            if (entry.name == speaker)
                return entry.color;
        return new Color(0.44f, 0.42f, 0.36f);
    }
}
