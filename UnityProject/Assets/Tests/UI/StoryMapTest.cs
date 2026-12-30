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
    readonly List<string> m_Loaded = new List<string>();

    [SetUp]
    public void SetUpSession()
    {
        // Progress lives in StorySession for the whole run: start each test from nothing, and load no scenes.
        StorySession.Reset();
        m_Loaded.Clear();
        SceneNavigator.LoadOverride = m_Loaded.Add;
    }

    [TearDown]
    public void TearDownSession()
    {
        // Drop a return scene a test left, into the override (so nothing loads), before the override goes.
        if (SceneNavigator.HasReturn)
            SceneNavigator.Back();
        SceneNavigator.LoadOverride = null;
        StorySession.Reset();
    }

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

        // 1b. The camera: zoomed in on the first stage so 40% of the map's width is in view.
        var camera = m_Screen.Camera;
        var frame = rootVisualElement.Q("map-frame");
        Assert.That(camera.Zoom, Is.EqualTo(StoryMapCamera.FocusZoom).Within(0.001f));
        Assert.That(camera.VisibleShare, Is.EqualTo(0.4f).Within(0.001f));
        Assert.That(frame.worldBound.Contains(m_Screen.NodeButton(0).worldBound.center), Is.True, "the first stage is in view");
        Assert.That(m_Screen.Node(0).resolvedStyle.scale.value.x, Is.EqualTo(StoryMapScreenController.IconScale(camera.Zoom)).Within(0.01f));
        Debug.Log($"[UI check] camera zoom {camera.Zoom} centre {camera.Center} view {camera.VisibleRect}");

        // 1c. Dragging the map moves the view the other way, by the same distance on screen.
        var mid = frame.worldBound.center;
        var before = camera.Center;
        simulate.MouseDown(mid);
        simulate.MouseMove(mid, mid + new Vector2(-200f, 0f));
        simulate.MouseUp(mid + new Vector2(-200f, 0f));
        Step(16);
        var expected = 200f / (camera.FrameSize.x * camera.Zoom);
        Debug.Log($"[UI check] drag 200 px: centre {before.x:0.000} -> {camera.Center.x:0.000} (expected +{expected:0.000})");
        Assert.That(camera.Center.x - before.x, Is.EqualTo(expected).Within(0.004f));

        // 1d. A drag that starts on an icon moves the map and doesn't open the story.
        var onIcon = m_Screen.NodeButton(0).worldBound.center;
        simulate.MouseDown(onIcon);
        simulate.MouseMove(onIcon, onIcon + new Vector2(0f, 120f));
        simulate.MouseUp(onIcon + new Vector2(0f, 120f));
        Step(16);
        Assert.That(reader.IsOpen, Is.False, "a drag is not a tap");

        // 1e. Past the edge the map follows less (rubber band), and springs back after letting go.
        var far = mid + new Vector2(3000f, 3000f);
        simulate.MouseDown(mid);
        simulate.MouseMove(mid, far);
        var stretched = camera.Center;
        Assert.That(stretched, Is.Not.EqualTo(StoryMapCamera.Clamp(stretched, camera.Zoom)), "pulled past the edge");
        Assert.That(StoryMapCamera.Clamp(stretched, camera.Zoom).x - stretched.x, Is.LessThan(0.12f / camera.Zoom), "but not far");
        simulate.MouseUp(far);
        Step(16);
        for (var i = 0; i < 40; i++)
            Step(16);
        Debug.Log($"[UI check] rubber band {stretched} -> {camera.Center}");
        Assert.That(Vector2.Distance(camera.Center, StoryMapCamera.Clamp(camera.Center, camera.Zoom)), Is.LessThan(0.001f), "back inside the map");

        // 1f. The wheel zooms around the mouse: the map point under it stays under it.
        // (From the middle of the map: near an edge the view stops at the edge instead.)
        camera.Jump(new Vector2(0.5f, 0.5f), StoryMapCamera.FocusZoom);
        Step(16);
        var mouse = mid + new Vector2(160f, 90f);
        var anchor = camera.FrameToMap(frame.WorldToLocal(mouse));
        var zoomBefore = camera.Zoom;
        simulate.ScrollWheel(new Vector2(0f, 6f), mouse);
        for (var i = 0; i < 30; i++)
            Step(16);
        var anchorAfter = camera.FrameToMap(frame.WorldToLocal(mouse));
        Debug.Log($"[UI check] wheel zoom {zoomBefore:0.00} -> {camera.Zoom:0.00}, point under mouse {anchor} -> {anchorAfter}");
        Assert.That(camera.Zoom, Is.LessThan(zoomBefore));
        Assert.That(Vector2.Distance(anchor, anchorAfter), Is.LessThan(0.003f));
        for (var i = 0; i < 12; i++)
        {
            simulate.ScrollWheel(new Vector2(0f, 10f), mouse);
            Step(100);
        }
        Assert.That(camera.Zoom, Is.EqualTo(StoryMapCamera.MinZoom).Within(0.001f), "zooms out to the whole map, no further");
        Assert.That(camera.Center, Is.EqualTo(new Vector2(0.5f, 0.5f)));
        yield return Capture("story-zoomed-out");
        for (var i = 0; i < 20; i++)
        {
            simulate.ScrollWheel(new Vector2(0f, -10f), mouse);
            Step(100);
        }
        Assert.That(camera.Zoom, Is.EqualTo(StoryMapCamera.MaxZoom).Within(0.001f), "and in up to the limit");
        // Back to how the map opens.
        m_Screen.SelectMap(0);
        Step(16);
        Assert.That(camera.Zoom, Is.EqualTo(StoryMapCamera.FocusZoom).Within(0.001f));

        // 2. Where a hidden stage would be, a tap finds nothing to open.
        if (frame.worldBound.Contains(MapPoint(1)))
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

        // 4. スキップ ends the story: the stage is cleared at once, and the unlock starts.
        simulate.Click(rootVisualElement.Q<Button>("reader-skip"));
        Step(16);
        Assert.That(reader.IsOpen, Is.False);
        Assert.That(progress.ClearedCount, Is.EqualTo(1));
        Assert.That(m_Screen.IsBusy, Is.True);
        Assert.That(Shown(1), Is.False, "the next icon waits for the road");
        Assert.That(m_Screen.Node(0).ClassListContains("story-node--cleared"), Is.True);

        // 5. The road grows (after the camera is back on the stage, if needed), and the camera follows its tip.
        for (var i = 0; i < 60 && m_Screen.Line(0).Progress <= 0f; i++)
            Step(16);
        var grow = m_Screen.GrowDurationMs(0);
        var samples = new List<float>();
        var cameraStart = camera.Center;
        for (var i = 0; i < 5; i++)
        {
            Step(grow / 6);
            samples.Add(m_Screen.Line(0).Progress);
            var tip = camera.MapToFrame(TipOnMap(m_Screen.Line(0)));
            Assert.That(new Rect(Vector2.zero, camera.FrameSize).Contains(tip), Is.True, $"the tip stays in view ({tip})");
            if (i == 2)
                yield return Capture("story-line-growing");
        }
        Debug.Log($"[UI check] road {grow} ms, progress " + string.Join(", ", samples.ConvertAll(s => s.ToString("0.00"))) + $"; camera {cameraStart} -> {camera.Center}");
        for (var i = 1; i < samples.Count; i++)
            Assert.That(samples[i], Is.GreaterThan(samples[i - 1]), "the road keeps growing");
        Assert.That(samples[0], Is.GreaterThan(0f));
        Assert.That(samples[samples.Count - 1], Is.LessThan(1f));
        Assert.That(Vector2.Distance(cameraStart, camera.Center), Is.GreaterThan(0.01f), "the camera moves with the road");
        Assert.That(Shown(1), Is.False, "still hidden while the road grows");

        // 6. At the road's end the next icon drops in from above, turning once on the way down.
        for (var i = 0; i < 60 && !Shown(1); i++)
            Step(16);
        Assert.That(m_Screen.Line(0).Progress, Is.EqualTo(1f));
        Assert.That(m_Screen.IsBusy, Is.True, "busy during the drop");
        var body = m_Screen.Node(1).Q(className: "story-node__body");
        var heights = new List<float>();
        var widths = new List<float>();
        var sawBack = false;
        for (var t = 0L; t < StoryMapScreenController.DropMs; t += 32)
        {
            heights.Add(body.resolvedStyle.translate.y);
            widths.Add(body.resolvedStyle.scale.value.x);
            sawBack |= m_Screen.Node(1).ClassListContains("story-node--back");
            if (t == 320)
                yield return Capture("story-icon-dropping");
            Step(32);
        }
        Debug.Log("[UI check] drop height " + string.Join(", ", heights.ConvertAll(h => h.ToString("0"))));
        Debug.Log("[UI check] drop width " + string.Join(", ", widths.ConvertAll(w => w.ToString("0.00"))));
        Assert.That(heights[0], Is.LessThan(-StoryMapScreenController.DropHeight * 0.9f), "starts high above");
        for (var i = 1; i < heights.Count; i++)
            Assert.That(heights[i], Is.GreaterThanOrEqualTo(heights[i - 1]), "falls without going back up");
        Assert.That(widths.Min(), Is.LessThan(0.2f), "edge-on during the turn");
        Assert.That(sawBack, Is.True, "the back shows half-way round");
        Step(StoryMapScreenController.LandMs + 50);
        Step(16);
        Assert.That(m_Screen.IsBusy, Is.False, "taps work again after the landing");
        Assert.That(body.resolvedStyle.translate.y, Is.EqualTo(0f));
        Assert.That(body.resolvedStyle.scale.value.x, Is.EqualTo(1f));
        Assert.That(m_Screen.Node(1).ClassListContains("story-node--back"), Is.False);
        for (var i = 0; i < 50; i++)
            Step(16); // the camera settles on the new stage
        Assert.That(Vector2.Distance(camera.Center, StoryMapCamera.Clamp(m_Screen.FocusPoint(), camera.Zoom)), Is.LessThan(0.005f), "the camera rests on the new stage");
        Assert.That(m_Screen.Node(1).ClassListContains("story-node--current"), Is.True);
        var roadEnd = m_Screen.Line(0).TipPosition;
        var nodeCenter = m_Screen.Line(0).WorldToLocal(m_Screen.NodeButton(1).worldBound.center);
        Debug.Log($"[UI check] road end {roadEnd} / next icon {nodeCenter}");
        Assert.That(Vector2.Distance(roadEnd, nodeCenter), Is.LessThan(4f), "the road ends at the next icon");

        // 7. Replaying a cleared stage shows its story again but changes nothing.
        // The camera now rests on stage 2; bring stage 1 into view first, as a player would by dragging.
        BringIntoView(0);
        simulate.Click(m_Screen.NodeButton(0));
        Step(16);
        Assert.That(reader.IsOpen, Is.True);
        simulate.Click(rootVisualElement.Q<Button>("reader-skip"));
        Step(16);
        Assert.That(progress.ClearedCount, Is.EqualTo(1));
        Assert.That(m_Screen.IsBusy, Is.False, "no unlock for a replay");
        Assert.That(m_Screen.Line(0).Progress, Is.EqualTo(1f));

        // 7b. During the unlock a single tap does nothing; a double tap skips to the end, and opens nothing.
        BringIntoView(1);
        simulate.Click(m_Screen.NodeButton(1));
        Step(16);
        simulate.Click(rootVisualElement.Q<Button>("reader-skip"));
        Step(16);
        Assert.That(m_Screen.IsBusy, Is.True);
        Assert.That(frame.worldBound.Contains(m_Screen.NodeButton(1).worldBound.center), Is.True);
        simulate.Click(m_Screen.NodeButton(1));
        Step(16);
        Assert.That(m_Screen.IsBusy, Is.True, "a single tap doesn't cut the unlock short");
        Assert.That(reader.IsOpen, Is.False, "nor opens a story");
        // Long enough after that tap that it doesn't pair with the double tap below.
        System.Threading.Thread.Sleep((int)StoryMapPanManipulator.DoubleTapMs + 50);
        Assert.That(m_Screen.IsBusy, Is.True);
        simulate.DoubleClick(m_Screen.NodeButton(1));
        Step(16);
        Assert.That(m_Screen.IsBusy, Is.False, "the double tap skipped the unlock");
        Assert.That(reader.IsOpen, Is.False, "the skipping taps opened nothing");
        Assert.That(Shown(2), Is.True);
        Assert.That(m_Screen.Line(1).Progress, Is.EqualTo(1f));
        Assert.That(m_Screen.Node(2).Q(className: "story-node__body").resolvedStyle.translate.y, Is.EqualTo(0f));
        Assert.That(Vector2.Distance(camera.Center, StoryMapCamera.Clamp(m_Screen.FocusPoint(), camera.Zoom)), Is.LessThan(0.001f));

        // 8. Stage 3, then a capture with the third stage cleared and the fourth waiting.
        PlayThrough(2);
        Assert.That(progress.ClearedCount, Is.EqualTo(3));
        Assert.That(Shown(3), Is.True);
        Assert.That(Shown(4), Is.False);
        yield return Capture("story-stage3");

        // 9. The last stage: no road after it; the camera pulls back to the whole map, and the banner shows.
        PlayThrough(3);
        PlayThrough(4);
        Assert.That(progress.IsComplete, Is.True);
        Assert.That(m_Screen.IsBusy, Is.False);
        Assert.That(camera.Zoom, Is.EqualTo(StoryMapCamera.MinZoom).Within(0.001f), "a finished map is shown whole");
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
        var stage = m_Screen.Map.stages[index];
        if (stage.PlaysScene)
        {
            // A stage with a scene opens it (to come back to the map) instead of the reader; played to the end and
            // back, the map clears the stage and plays the unlock, as after reading.
            Assert.That(m_Screen.Reader.IsOpen, Is.False, $"stage {index + 1} opens its scene, not the reader");
            Assert.That(m_Loaded.LastOrDefault(), Is.EqualTo(stage.sceneName));
            Assert.That(SceneNavigator.HasReturn, Is.True);
            Assert.That(StorySession.Playing, Is.EqualTo((m_Screen.Map.name, index)));
            Assert.That(m_Screen.Progress.ClearedCount, Is.EqualTo(index), "not cleared while its scene plays");
            Assert.That(m_Screen.Node(index).Q(className: "story-node__scene"), Is.Not.Null, "it has the play badge");
            SceneNavigator.Finish();
            Assert.That(m_Screen.ResumeAfterScene(), Is.True);
            Assert.That(m_Screen.IsBusy, Is.True, "the map waits a moment first");
            Step(StoryMapScreenController.ReturnDelayMs + 16);
            Step(16);
        }
        else
        {
            Assert.That(m_Screen.Reader.IsOpen, Is.True, $"stage {index + 1} opens");
            Assert.That(m_Screen.Node(index).Q(className: "story-node__scene"), Is.Null);
            simulate.Click(rootVisualElement.Q<Button>("reader-skip"));
            Step(16);
        }
        for (var i = 0; i < 80 && m_Screen.IsBusy; i++)
            Step(50);
        Assert.That(m_Screen.IsBusy, Is.False, $"stage {index + 1}'s unlock ends");
        // Let the camera settle, so the next icon is where it rests.
        Step(StoryMapScreenController.SettleMs + 50);
        Step(16);
        Assert.That(m_Screen.Progress.ClearedCount, Is.EqualTo(index + 1));
    }

    void BringIntoView(int index)
    {
        var frame = rootVisualElement.Q("map-frame").worldBound;
        if (frame.Contains(m_Screen.NodeButton(index).worldBound.center))
            return;
        m_Screen.Camera.Jump(m_Screen.Map.stages[index].position, m_Screen.Camera.Zoom);
        Step(16);
        Assert.That(frame.Contains(m_Screen.NodeButton(index).worldBound.center), Is.True);
    }

    static Vector2 TipOnMap(StoryPathLine line)
    {
        var rect = line.contentRect;
        var tip = line.TipPosition;
        return new Vector2(tip.x / rect.width, tip.y / rect.height);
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
