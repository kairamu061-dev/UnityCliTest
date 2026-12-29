using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Runs StoryMapValidator over every StoryMapAsset in the project, so a new map made from data alone is checked
/// too, and checks that the validator itself catches each kind of mistake.
/// </summary>
public class StoryMapAssetValidationTests
{
    static IEnumerable<StoryMapAsset> AllMaps() =>
        AssetDatabase.FindAssets("t:" + nameof(StoryMapAsset))
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<StoryMapAsset>);

    static IEnumerable<TestCaseData> Maps() =>
        AllMaps().Select(map => new TestCaseData(map).SetName("Map " + map.name));

    [Test]
    public void ProjectHasSeveralMaps() => Assert.That(AllMaps().Count(), Is.GreaterThanOrEqualTo(3));

    [Test]
    public void Catalog_ListsEveryMap()
    {
        var catalog = AssetDatabase.FindAssets("t:" + nameof(StoryMapCatalog))
            .Select(g => AssetDatabase.LoadAssetAtPath<StoryMapCatalog>(AssetDatabase.GUIDToAssetPath(g))).Single();
        Assert.That(catalog.Maps, Is.All.Not.Null);
        Assert.That(catalog.Maps, Is.EquivalentTo(AllMaps()), "every map asset is in the catalog, so the game shows it");
    }

    [TestCaseSource(nameof(Maps))]
    public void Map_HasNoIssues(StoryMapAsset map)
    {
        var issues = StoryMapValidator.Validate(map);
        Assert.That(issues, Is.Empty, string.Join("\n", issues));
    }

    [TestCaseSource(nameof(Maps))]
    public void Chapters_MatchTheStages(StoryMapAsset map)
    {
        var chapters = map.CreateChapters();
        Assert.That(chapters.Length, Is.EqualTo(map.stages.Count));
        Assert.That(chapters[0].Lines.Count, Is.EqualTo(map.stages[0].lines.Count));
    }

    [Test]
    public void Validator_CatchesEachKindOfMistake()
    {
        var map = ScriptableObject.CreateInstance<StoryMapAsset>();
        map.partLabel = "第9部";
        map.title = "テスト";
        map.terrain.Add(new StoryTerrainLayer
        {
            kind = StoryTerrainKind.Land,
            points = new List<Vector2> { new Vector2(0.1f, 0.1f), new Vector2(0.6f, 0.1f), new Vector2(0.6f, 0.9f), new Vector2(0.1f, 0.9f) },
        });
        StoryStageEntry Stage(string title, float x, float y, string speaker = "") => new StoryStageEntry
        {
            title = title,
            position = new Vector2(x, y),
            lines = new List<StoryLineEntry> { new StoryLineEntry { speaker = speaker, text = "line" } },
        };
        map.stages.Add(Stage("A", 0.2f, 0.5f));
        map.stages.Add(Stage("B", 0.4f, 0.5f));
        Assert.That(StoryMapValidator.Validate(map), Is.Empty, "a valid start");

        map.stages.Add(Stage("Sea", 0.8f, 0.5f));
        Assert.That(Messages(map), Has.Some.Contains("陸の上にありません"));
        map.stages[2].position = new Vector2(0.41f, 0.52f);
        Assert.That(Messages(map), Has.Some.Contains("近すぎます"));
        map.stages[2].position = new Vector2(0.3f, 0.2f);
        map.stages[2].lines[0].speaker = "だれか";
        Assert.That(Messages(map), Has.Some.Contains("色が決まっていません"));
        map.speakers.Add(new StorySpeaker { name = "だれか" });
        map.stages[2].lines.Clear();
        Assert.That(Messages(map), Has.Some.Contains("物語の行がありません"));
        Assert.That(StoryMapValidator.Validate(map).Single().StageIndex, Is.EqualTo(2));
        Object.DestroyImmediate(map);
    }

    static List<string> Messages(StoryMapAsset map) => StoryMapValidator.Validate(map).Select(i => i.Message).ToList();
}
