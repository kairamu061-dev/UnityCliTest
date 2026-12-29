using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.UIElements.TestFramework;

/// <summary>
/// The story map from start to end with simulated taps and stepped panel time: a story, the road growing,
/// the next icon popping up, replays, and the last stage.
/// </summary>
public class StoryMapTest : RuntimeUITestFixture
{
    const string CaptureFolder = "Temp/UIStates";

    Camera m_Camera;
    StoryMapScreenController m_Screen;

    [UnityTest]
    public IEnumerator PlayThroughTheStory()
    {
        m_Camera = new GameObject("Background").AddComponent<Camera>();
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
        var go = new GameObject("StoryMapUI");
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        m_Screen = go.AddComponent<StoryMapScreenController>();
#if UNITY_EDITOR
        panel.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
        panel.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/StoryMap/StoryMapScreen.uxml");
        m_Screen.SetMaps(new[] { "Part1_StarTower", "Part2_Archipelago", "Part3_SnowPeak" }
            .Select(n => UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapAsset>($"Assets/Data/StoryMaps/{n}.asset")));
#endif
        go.SetActive(true);
        yield return null;
        SetPanelRenderer(panel);
        simulate.timePerSimulatedFrameMs = 0;
        Step(16);
        Step(16);

        var progress = m_Screen.Progress;
        var reader = m_Screen.Reader;

        // 1. Only the first stage is on the map; no roads yet.
        Assert.That(Shown(0), Is.True);
        Assert.That(m_Screen.Node(0).ClassListContains("story-node--current"), Is.True);
        for (var i = 1; i < progress.Count; i++)
            Assert.That(Shown(i), Is.False, $"stage {i + 1} hidden at the start");
        for (var i = 0; i < progress.Count - 1; i++)
            Assert.That(m_Screen.Line(i).Progress, Is.EqualTo(0f));
        Assert.That(rootVisualElement.Q<Label>("story-progress").text, Is.EqualTo("クリア 0 / 5"));
        yield return Capture("story-initial");

        // 2. Where a hidden stage would be, a tap finds nothing to open.
        simulate.Click(MapPoint(1));
        Step(16);
        Assert.That(reader.IsOpen, Is.False);
        Assert.That(m_Screen.OpenStage(1), Is.False, "a locked stage can't be opened");

        // 3. The story: typed out on panel time; a tap finishes the line, the next tap moves on.
        simulate.Click(m_Screen.NodeButton(0));
        Step(16);
        Assert.That(reader.IsOpen, Is.True);
        Assert.That(reader.LineIndex, Is.EqualTo(0));
        Step(100);
        var line = reader.CurrentLine.Text;
        Debug.Log($"[UI check] typed after ~116 ms: {reader.ShownText.Length} of {line.Length} characters");
        Assert.That(reader.ShownText.Length, Is.InRange(1, line.Length - 1), "typed out, not shown at once");
        Step(300);
        yield return Capture("story-reader");
        simulate.Click(ReaderPoint());
        Step(16);
        Assert.That(reader.IsTyping, Is.False);
        Assert.That(reader.ShownText, Is.EqualTo(line), "a tap finishes the line");
        simulate.Click(ReaderPoint());
        Step(16);
        Assert.That(reader.LineIndex, Is.EqualTo(1), "the next tap moves to the next line");
        Step(2000);
        Assert.That(reader.CurrentLine.Speaker, Is.EqualTo("リオ"));
        yield return Capture("story-reader-speaker");
        Assert.That(progress.ClearedCount, Is.EqualTo(0), "not cleared before the story ends");

        // 4. スキップ ends the story: the stage is cleared at once, and the road starts to grow.
        simulate.Click(rootVisualElement.Q<Button>("reader-skip"));
        Step(16);
        Assert.That(reader.IsOpen, Is.False);
        Assert.That(progress.ClearedCount, Is.EqualTo(1));
        Assert.That(m_Screen.IsBusy, Is.True);
        Assert.That(Shown(1), Is.False, "the next icon waits for the road");
        Assert.That(m_Screen.Node(0).ClassListContains("story-node--cleared"), Is.True);

        // Taps during the animation do nothing.
        simulate.Click(m_Screen.NodeButton(0));
        Step(16);
        Assert.That(reader.IsOpen, Is.False, "no story opens while the road grows");

        // 5. The road grows smoothly.
        var samples = new List<float>();
        for (var i = 0; i < 5; i++)
        {
            Step(StoryMapScreenController.LineGrowMs / 6);
            samples.Add(m_Screen.Line(0).Progress);
            if (i == 2)
                yield return Capture("story-line-growing");
        }
        Debug.Log("[UI check] road progress " + string.Join(", ", samples.ConvertAll(s => s.ToString("0.00"))));
        for (var i = 1; i < samples.Count; i++)
            Assert.That(samples[i], Is.GreaterThan(samples[i - 1]), "the road keeps growing");
        Assert.That(samples[0], Is.GreaterThan(0f));
        Assert.That(samples[samples.Count - 1], Is.LessThan(1f));
        Assert.That(Shown(1), Is.False, "still hidden while the road grows");

        // 6. At the road's end the next icon pops up, and taps work again after the pop.
        Step(StoryMapScreenController.LineGrowMs / 3);
        Step(16);
        Assert.That(m_Screen.Line(0).Progress, Is.EqualTo(1f));
        Assert.That(Shown(1), Is.True);
        Assert.That(m_Screen.IsBusy, Is.True, "busy during the pop");
        Step(StoryMapScreenController.RevealMs + 50);
        Step(16);
        Assert.That(m_Screen.IsBusy, Is.False);
        Assert.That(m_Screen.Node(1).ClassListContains("story-node--current"), Is.True);
        var tip = m_Screen.Line(0).TipPosition;
        var nodeCenter = m_Screen.Line(0).WorldToLocal(m_Screen.NodeButton(1).worldBound.center);
        Debug.Log($"[UI check] road end {tip} / next icon {nodeCenter}");
        Assert.That(Vector2.Distance(tip, nodeCenter), Is.LessThan(4f), "the road ends at the next icon");

        // 7. Replaying a cleared stage shows its story again but changes nothing.
        simulate.Click(m_Screen.NodeButton(0));
        Step(16);
        Assert.That(reader.IsOpen, Is.True);
        simulate.Click(rootVisualElement.Q<Button>("reader-skip"));
        Step(16);
        Assert.That(progress.ClearedCount, Is.EqualTo(1));
        Assert.That(m_Screen.IsBusy, Is.False, "no road animation for a replay");
        Assert.That(m_Screen.Line(0).Progress, Is.EqualTo(1f));

        // 8. Stages 2 and 3, then a capture with the third stage cleared and the fourth waiting.
        PlayThrough(1);
        PlayThrough(2);
        Assert.That(progress.ClearedCount, Is.EqualTo(3));
        Assert.That(Shown(3), Is.True);
        Assert.That(Shown(4), Is.False);
        Step(500); // let the fourth icon's pop finish for the capture
        yield return Capture("story-stage3");

        // 9. The last stage: no road after it, and the all-cleared banner.
        PlayThrough(3);
        PlayThrough(4);
        Assert.That(progress.IsComplete, Is.True);
        Assert.That(m_Screen.IsBusy, Is.False);
        Assert.That(rootVisualElement.Q("story-complete").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        Assert.That(rootVisualElement.Q<Label>("story-progress").text, Is.EqualTo("クリア 5 / 5"));
        Step(600);
        yield return Capture("story-complete");

        // 10. 最初から: back to one icon and no roads.
        simulate.Click(rootVisualElement.Q<Button>("story-restart"));
        Step(16);
        Assert.That(progress.ClearedCount, Is.EqualTo(0));
        Assert.That(Shown(0), Is.True);
        Assert.That(Shown(1), Is.False);
        Assert.That(m_Screen.Line(0).Progress, Is.EqualTo(0f));
        Assert.That(rootVisualElement.Q("story-complete").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));

        // 11. The other maps come from data alone: different shapes, stage counts and route styles.
        PlayThrough(0); // one stage cleared on 第1部, to see that each map keeps its own progress
        simulate.Click(rootVisualElement.Q<Button>("part-1"));
        Step(16);
        Assert.That(m_Screen.MapIndex, Is.EqualTo(1));
        Assert.That(m_Screen.NodeCount, Is.EqualTo(7));
        Assert.That(Shown(0), Is.True);
        Assert.That(Shown(1), Is.False);
        Assert.That(m_Screen.Line(0).Dashed, Is.True, "the route to an island is a sea route");
        Assert.That(m_Screen.Line(2).Dashed, Is.False, "two stages on one island are joined by a road");
        Assert.That(rootVisualElement.Q<Button>("part-0").text, Does.Contain("1/5"));
        Assert.That(rootVisualElement.Q<Label>("story-progress").text, Is.EqualTo("クリア 0 / 7"));
        yield return Capture("story-map2-initial");
        for (var i = 0; i < 4; i++)
            PlayThrough(i);
        Step(500);
        yield return Capture("story-map2-mid");
        for (var i = 4; i < 7; i++)
            PlayThrough(i);
        Assert.That(m_Screen.Progress.IsComplete, Is.True);
        Step(600);
        yield return Capture("story-map2-complete");

        // Switching while a route grows: the progress is already settled, so the other map shows it whole.
        simulate.Click(rootVisualElement.Q<Button>("part-2"));
        Step(16);
        Assert.That(m_Screen.NodeCount, Is.EqualTo(4));
        yield return Capture("story-map3-initial");
        simulate.Click(m_Screen.NodeButton(0));
        Step(16);
        simulate.Click(rootVisualElement.Q<Button>("reader-skip"));
        Step(100);
        Assert.That(m_Screen.IsBusy, Is.True);
        simulate.Click(rootVisualElement.Q<Button>("part-0"));
        Step(16);
        Assert.That(m_Screen.IsBusy, Is.False, "switching maps ends the animation");
        Assert.That(Shown(1), Is.True, "第1部 still has its second stage open");
        simulate.Click(rootVisualElement.Q<Button>("part-2"));
        Step(16);
        Assert.That(Shown(1), Is.True);
        Assert.That(m_Screen.Line(0).Progress, Is.EqualTo(1f));
        for (var i = 1; i < 4; i++)
            PlayThrough(i);
        Assert.That(m_Screen.Progress.IsComplete, Is.True);
        Step(600);
        yield return Capture("story-map3-complete");

        Object.Destroy(go);
        Object.Destroy(m_Camera.gameObject);
    }

    void PlayThrough(int index)
    {
        simulate.Click(m_Screen.NodeButton(index));
        Step(16);
        Assert.That(m_Screen.Reader.IsOpen, Is.True, $"stage {index + 1} opens");
        simulate.Click(rootVisualElement.Q<Button>("reader-skip"));
        Step(16);
        Step(StoryMapScreenController.LineGrowMs + 50);
        Step(16);
        Step(StoryMapScreenController.RevealMs + 50);
        Step(16);
        Assert.That(m_Screen.Progress.ClearedCount, Is.EqualTo(index + 1));
    }

    bool Shown(int index) => m_Screen.Node(index).resolvedStyle.display == DisplayStyle.Flex;

    // Where stage `index` sits on the map, in panel coordinates.
    Vector2 MapPoint(int index)
    {
        var map = rootVisualElement.Q("node-layer").worldBound;
        var p = m_Screen.Progress.Chapters[index].MapPosition;
        return new Vector2(map.x + p.x * map.width, map.y + p.y * map.height);
    }

    Vector2 ReaderPoint() => rootVisualElement.Q(className: "story-reader__window").worldBound.center;

    // USS transitions only interpolate when time advances through timePerSimulatedFrameMs.
    void Step(long ms)
    {
        simulate.timePerSimulatedFrameMs = ms;
        simulate.FrameUpdate();
        simulate.timePerSimulatedFrameMs = 0;
    }

    IEnumerator Capture(string name)
    {
        // Wait until the frame is rendered, then grab the Game view (panel time does not move here).
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save(CaptureFolder, name);
    }
}
