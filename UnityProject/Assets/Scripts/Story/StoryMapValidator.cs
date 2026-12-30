using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class StoryMapIssue
{
    public StoryMapIssue(int stageIndex, string message)
    {
        StageIndex = stageIndex;
        Message = message;
    }

    /// <summary>The stage the issue is about, or -1 for the map as a whole.</summary>
    public int StageIndex { get; }
    public string Message { get; }

    public override string ToString() => Message;
}

/// <summary>
/// The rules a story map must follow. The validation tests and the Story Map Editor's live warnings both use
/// this, so what the editor flags is exactly what the tests reject.
/// </summary>
public static class StoryMapValidator
{
    /// <summary>The map area at the 1920×1080 reference resolution (the screen minus padding and header).</summary>
    public static readonly Vector2 MapSize = new Vector2(1856f, 920f);
    /// <summary>An icon is 92 px across and has its title under it.</summary>
    public const float MinIconDistance = 130f;
    public const float MinX = 0.04f, MaxX = 0.96f, MinY = 0.06f, MaxY = 0.92f;

    public static List<StoryMapIssue> Validate(StoryMapAsset map)
    {
        var issues = new List<StoryMapIssue>();
        if (string.IsNullOrWhiteSpace(map.partLabel))
            issues.Add(new StoryMapIssue(-1, "部の名前（partLabel）が空です"));
        if (string.IsNullOrWhiteSpace(map.title))
            issues.Add(new StoryMapIssue(-1, "マップのタイトルが空です"));
        if (map.stages.Count < 2)
            issues.Add(new StoryMapIssue(-1, "ステージが 2 つ未満です"));
        if (!map.terrain.Any(t => t.kind == StoryTerrainKind.Land && t.points.Count >= 3))
            issues.Add(new StoryMapIssue(-1, "陸（Land）のレイヤーがありません"));

        var speakers = new HashSet<string>(map.speakers.Select(s => s.name));
        var missingSpeakers = new HashSet<string>();
        for (var i = 0; i < map.stages.Count; i++)
        {
            var stage = map.stages[i];
            var name = $"{i + 1}「{stage.title}」";
            if (string.IsNullOrWhiteSpace(stage.title))
                issues.Add(new StoryMapIssue(i, $"ステージ {i + 1} の名前が空です"));
            if (stage.PlaysScene)
            {
                // A stage that plays a scene needs no lines; the scene must be in the build.
                if (!SceneExists(stage.sceneName))
                    issues.Add(new StoryMapIssue(i, $"{name} のシーン「{stage.sceneName}」がビルドにありません"));
            }
            else if (stage.lines.Count == 0)
                issues.Add(new StoryMapIssue(i, $"{name} に物語の行がありません"));
            else if (stage.lines.Any(l => string.IsNullOrWhiteSpace(l.text)))
                issues.Add(new StoryMapIssue(i, $"{name} に空の行があります"));
            foreach (var line in stage.lines)
                if (!string.IsNullOrEmpty(line.speaker) && !speakers.Contains(line.speaker) && missingSpeakers.Add(line.speaker))
                    issues.Add(new StoryMapIssue(i, $"話す人「{line.speaker}」の色が決まっていません"));

            var p = stage.position;
            if (p.x < MinX || p.x > MaxX || p.y < MinY || p.y > MaxY)
                issues.Add(new StoryMapIssue(i, $"{name} が画面の端に寄りすぎています"));
            if (!IsOnLand(map, p))
                issues.Add(new StoryMapIssue(i, $"{name} が陸の上にありません"));
            for (var j = 0; j < i; j++)
            {
                var distance = Vector2.Distance(Vector2.Scale(p, MapSize), Vector2.Scale(map.stages[j].position, MapSize));
                if (distance < MinIconDistance)
                    issues.Add(new StoryMapIssue(i, $"{name} と {j + 1}「{map.stages[j].title}」が近すぎます（{distance:0} px）"));
            }
        }
        return issues;
    }

    /// <summary>Whether a scene of that name is in the build (in the Editor, the enabled Build Settings scenes).</summary>
    public static bool SceneExists(string sceneName)
    {
#if UNITY_EDITOR
        foreach (var scene in UnityEditor.EditorBuildSettings.scenes)
            if (scene.enabled && System.IO.Path.GetFileNameWithoutExtension(scene.path) == sceneName)
                return true;
        return false;
#else
        for (var i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings; i++)
            if (System.IO.Path.GetFileNameWithoutExtension(UnityEngine.SceneManagement.SceneUtility.GetScenePathByBuildIndex(i)) == sceneName)
                return true;
        return false;
#endif
    }

    public static bool IsOnLand(StoryMapAsset map, Vector2 point) =>
        map.terrain.Any(t => t.kind == StoryTerrainKind.Land && t.points.Count >= 3 && Inside(t.points, point));

    // Even-odd ray casting on the outline the shape is drawn from (the smoothed coast lies just inside it).
    public static bool Inside(IReadOnlyList<Vector2> polygon, Vector2 p)
    {
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var a = polygon[i];
            var b = polygon[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        return inside;
    }
}
