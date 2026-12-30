using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// The real round trip between scenes: a story map stage that plays the cutscene clears when the cutscene comes
/// back with マップに戻る (and the unlock plays on the map); 戻る from the adventure comes back without clearing.
/// The map's progress survives both trips.
/// </summary>
public class StorySceneStageTest
{
    const string Map = "Part1_StarTower";

    [SetUp]
    public void SetUp() => StorySession.Reset();

    [TearDown]
    public void TearDown() => StorySession.Reset();

    [UnityTest]
    public IEnumerator SceneStages_ClearWhenFinished_AndKeepProgressOtherwise()
    {
        // Stages 1 and 2 already cleared: stage 3 (the adventure) is next.
        StorySession.SetCleared(Map, 2);
        yield return SceneManager.LoadSceneAsync("StoryMap");
        yield return null;
        var map = Object.FindAnyObjectByType<StoryMapScreenController>();
        Assert.That(map.Map.name, Is.EqualTo(Map));
        Assert.That(map.Progress.ClearedCount, Is.EqualTo(2), "progress comes back from the session");
        Assert.That(map.Map.stages[2].sceneName, Is.EqualTo("Adventure"));
        Assert.That(map.Map.stages[3].sceneName, Is.EqualTo("Cutscene"));

        // 1. The adventure opens; 戻る comes back without clearing.
        Assert.That(map.OpenStage(2), Is.True);
        yield return WaitForScene("Adventure");
        var adv = Object.FindAnyObjectByType<AdvScreenController>();
        Assert.That(adv.Root.Q("adv-end").ClassListContains("adv-end--from-map"), Is.True, "it knows it came from the map");
        Submit(adv.Root.Q<Button>("back-button"));
        yield return WaitForScene("StoryMap");
        map = Object.FindAnyObjectByType<StoryMapScreenController>();
        Assert.That(map.Progress.ClearedCount, Is.EqualTo(2), "not played to the end: not cleared");
        Assert.That(StorySession.Playing, Is.Null);
        Assert.That(map.IsBusy, Is.False);

        // 2. Played to the end (マップに戻る at its end): the stage clears and the unlock plays on the map.
        Assert.That(map.OpenStage(2), Is.True);
        yield return WaitForScene("Adventure");
        adv = Object.FindAnyObjectByType<AdvScreenController>();
        var finish = adv.Root.Q<Button>("adv-finish");
        Submit(finish);
        yield return WaitForScene("StoryMap");
        map = Object.FindAnyObjectByType<StoryMapScreenController>();
        Assert.That(map.IsBusy, Is.True, "back on the map, the unlock is about to play");
        Assert.That(map.Progress.ClearedCount, Is.EqualTo(2), "cleared after a moment, not before the map shows");
        yield return new WaitForSeconds(StoryMapScreenController.ReturnDelayMs / 1000f + 0.2f);
        Assert.That(map.Progress.ClearedCount, Is.EqualTo(3));
        yield return WaitWhileBusy(map);
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "story-after-adventure");

        // 3. The cutscene: スキップ to its end, then マップに戻る.
        Assert.That(map.OpenStage(3), Is.True);
        yield return WaitForScene("Cutscene");
        var cutscene = Object.FindAnyObjectByType<CutsceneScreen>();
        Submit(cutscene.Root.Q<Button>("cs-skip"));
        yield return null;
        yield return null;
        var csFinish = cutscene.Root.Q<Button>("cs-finish");
        Assert.That(csFinish.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), "マップに戻る shows when opened from the map");
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "cutscene-end-from-map");
        Submit(csFinish);
        yield return WaitForScene("StoryMap");
        map = Object.FindAnyObjectByType<StoryMapScreenController>();
        yield return new WaitForSeconds(StoryMapScreenController.ReturnDelayMs / 1000f + 0.2f);
        Assert.That(map.Progress.ClearedCount, Is.EqualTo(4));
        yield return WaitWhileBusy(map);
        Assert.That(map.Progress.CurrentIndex, Is.EqualTo(4), "the last stage is next");
        Assert.That(SceneNavigator.HasReturn, Is.False);
    }

    static void Submit(Button button)
    {
        Assert.That(button, Is.Not.Null);
        using (var e = NavigationSubmitEvent.GetPooled())
        {
            e.target = button;
            button.SendEvent(e);
        }
    }

    static IEnumerator WaitForScene(string name)
    {
        for (var i = 0; i < 300 && SceneManager.GetActiveScene().name != name; i++)
            yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(name));
        // Let its UI build.
        yield return null;
        yield return null;
    }

    static IEnumerator WaitWhileBusy(StoryMapScreenController map)
    {
        for (var t = 0f; t < 8f && map.IsBusy; t += Time.unscaledDeltaTime)
            yield return null;
        Assert.That(map.IsBusy, Is.False, "the unlock ends");
    }
}
