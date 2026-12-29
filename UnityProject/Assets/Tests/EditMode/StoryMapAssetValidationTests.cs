using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Checks every StoryMapAsset in the project, so a new map made from data alone is checked too:
/// stages on land and apart from each other, stories filled in, and a color for every speaker.
/// </summary>
public class StoryMapAssetValidationTests
{
    // The map area at the 1920×1080 reference resolution (the screen minus padding and header).
    static readonly Vector2 MapSize = new Vector2(1856f, 920f);
    // An icon is 92 px across and has its title under it.
    const float MinIconDistance = 130f;

    static IEnumerable<StoryMapAsset> AllMaps() =>
        AssetDatabase.FindAssets("t:" + nameof(StoryMapAsset))
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<StoryMapAsset>);

    static IEnumerable<TestCaseData> Maps() =>
        AllMaps().Select(map => new TestCaseData(map).SetName("Map " + map.name));

    [Test]
    public void ProjectHasSeveralMaps() => Assert.That(AllMaps().Count(), Is.GreaterThanOrEqualTo(3));

    [TestCaseSource(nameof(Maps))]
    public void Stages_HaveTitlesAndStories(StoryMapAsset map)
    {
        Assert.That(map.partLabel, Is.Not.Empty);
        Assert.That(map.title, Is.Not.Empty);
        Assert.That(map.stages.Count, Is.GreaterThanOrEqualTo(2), "a chain needs at least two stages");
        foreach (var stage in map.stages)
        {
            Assert.That(stage.title, Is.Not.Empty);
            Assert.That(stage.lines.Count, Is.GreaterThan(0), $"{stage.title}: no story");
            Assert.That(stage.lines.All(l => !string.IsNullOrWhiteSpace(l.text)), $"{stage.title}: an empty line");
        }
    }

    [TestCaseSource(nameof(Maps))]
    public void Stages_AreOnLand_InsideTheMap_AndApart(StoryMapAsset map)
    {
        var lands = map.terrain.Where(t => t.kind == StoryTerrainKind.Land).ToList();
        Assert.That(lands, Is.Not.Empty, "the map has no land");
        for (var i = 0; i < map.stages.Count; i++)
        {
            var p = map.stages[i].position;
            Assert.That(p.x, Is.InRange(0.04f, 0.96f), $"{map.stages[i].title}: too close to the left or right edge");
            Assert.That(p.y, Is.InRange(0.06f, 0.92f), $"{map.stages[i].title}: too close to the top or bottom edge");
            Assert.That(lands.Any(l => Inside(l.points, p)), $"{map.stages[i].title} at {p} is not on land");
            for (var j = 0; j < i; j++)
            {
                var distance = Vector2.Distance(Scale(p), Scale(map.stages[j].position));
                Assert.That(distance, Is.GreaterThan(MinIconDistance),
                    $"{map.stages[i].title} and {map.stages[j].title} overlap ({distance:0} px)");
            }
        }
    }

    [TestCaseSource(nameof(Maps))]
    public void Speakers_AllHaveAColor(StoryMapAsset map)
    {
        var listed = new HashSet<string>(map.speakers.Select(s => s.name));
        var used = map.stages.SelectMany(s => s.lines).Select(l => l.speaker).Where(s => !string.IsNullOrEmpty(s)).Distinct();
        foreach (var speaker in used)
            Assert.That(listed.Contains(speaker), $"{speaker} speaks but has no portrait color");
    }

    [TestCaseSource(nameof(Maps))]
    public void Chapters_MatchTheStages(StoryMapAsset map)
    {
        var chapters = map.CreateChapters();
        Assert.That(chapters.Length, Is.EqualTo(map.stages.Count));
        Assert.That(chapters[0].Lines.Count, Is.EqualTo(map.stages[0].lines.Count));
    }

    static Vector2 Scale(Vector2 p) => Vector2.Scale(p, MapSize);

    // Even-odd ray casting on the outline the shape is drawn from (the smoothed coast lies just inside it).
    static bool Inside(IReadOnlyList<Vector2> polygon, Vector2 p)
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
