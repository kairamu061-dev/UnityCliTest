using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The story map: stage icons on a 2D map. Tapping the glowing icon plays its story; when the story ends the
/// stage is cleared, a route grows from it to the next stage, and the next icon pops up at the route's end.
/// Every map is a <see cref="StoryMapAsset"/>; the part buttons in the header switch between them.
/// The map opens zoomed in on the newest stage (<see cref="StoryMapCamera"/>); drag to look around, wheel to zoom.
/// An unlock is a short sequence: the camera follows the road as it grows, then the next icon drops in from above,
/// turning once on its Y axis, and lands with a ring and a small shake. A double tap during it skips to the end; a single tap does nothing.
/// The progress is settled first (StoryProgress, one per map); the route and the pop are presentation only,
/// and the view can always be rebuilt from the progress (on reload, 最初から or a map switch).
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class StoryMapScreenController : MonoBehaviour
{
    /// <summary>How fast a road grows, in map pixels (StoryMapValidator.MapSize) per ms, and the limits on its time.</summary>
    public const float GrowSpeed = 0.6f;
    public const long MinGrowMs = 700;
    public const long MaxGrowMs = 1600;
    /// <summary>The longest the camera takes to come back to the cleared stage before the road grows.</summary>
    public const long ApproachMs = 450;
    public const long DropMs = 650;
    public const long LandMs = 420;
    public const long SettleMs = 650;
    public const long ZoomOutMs = 1100;
    /// <summary>How high above its place a new icon starts falling, in icon pixels.</summary>
    public const float DropHeight = 360f;
    public const long PulseMs = 900;
    /// <summary>Back from a stage's scene: how long the map shows before the stage is cleared and the unlock starts.</summary>
    public const long ReturnDelayMs = 400;

    const string HiddenClass = "story-node--hidden";
    const string DroppingClass = "story-node--dropping";
    const string BackClass = "story-node--back";

    [SerializeField] StoryMapCatalog catalog;

    // The maps on screen: the catalog's, unless a test or tool set its own with SetMaps.
    List<StoryMapAsset> maps = new List<StoryMapAsset>();

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    readonly List<StoryProgress> m_Progress = new List<StoryProgress>();
    readonly List<VisualElement> m_Nodes = new List<VisualElement>();
    readonly List<Button> m_NodeButtons = new List<Button>();
    readonly List<StoryPathLine> m_Lines = new List<StoryPathLine>();
    readonly List<Button> m_PartButtons = new List<Button>();
    readonly List<IVisualElementScheduledItem> m_Motions = new List<IVisualElementScheduledItem>();
    readonly List<(Button button, Action action)> m_Wired = new List<(Button, Action)>();
    Label m_ProgressLabel;
    Label m_Title;
    VisualElement m_Complete;
    VisualElement m_Hint;
    StoryMapBackground m_Background;
    VisualElement m_PathLayer;
    VisualElement m_NodeLayer;
    VisualElement m_Frame;
    VisualElement m_World;
    StoryMapPanManipulator m_Pan;
    // The stage whose icon waits for its route to finish growing; -1 when nothing is waiting.
    int m_RevealIndex = -1;
    // The breathing glow on the current icon runs for the screen's lifetime, apart from the motions 最初から cancels.
    IVisualElementScheduledItem m_Pulse;

    public IReadOnlyList<StoryMapAsset> Maps => maps;
    public int MapIndex { get; private set; }
    public StoryMapAsset Map => maps.Count > 0 ? maps[MapIndex] : null;
    public StoryProgress Progress => ProgressOf(MapIndex);
    public StoryReader Reader { get; private set; }
    public StoryMapCamera Camera { get; private set; }
    public VisualElement Root { get; private set; }
    /// <summary>True while a route grows or an icon pops up: taps on the map wait until it ends.</summary>
    public bool IsBusy { get; private set; }

    public VisualElement Node(int index) => m_Nodes[index];
    public Button NodeButton(int index) => m_NodeButtons[index];
    public StoryPathLine Line(int index) => m_Lines[index];
    public int NodeCount => m_Nodes.Count;

    /// <summary>
    /// Each map keeps its own progress while the game runs (memory only, in <see cref="StorySession"/>), so it is
    /// still there after a stage's scene, or after going back to the home screen.
    /// </summary>
    public StoryProgress ProgressOf(int mapIndex)
    {
        while (m_Progress.Count < maps.Count)
        {
            var key = maps[m_Progress.Count].name;
            var progress = new StoryProgress(maps[m_Progress.Count].CreateChapters());
            progress.Restore(StorySession.ClearedOf(key));
            progress.Changed += () => StorySession.SetCleared(key, progress.ClearedCount);
            m_Progress.Add(progress);
        }
        return m_Progress[mapIndex];
    }

    public StoryMapCatalog Catalog => catalog;

    /// <summary>For tests and tools: the maps to show instead of the catalog's, before the UI is built.</summary>
    public void SetMaps(IEnumerable<StoryMapAsset> list)
    {
        maps = new List<StoryMapAsset>(list);
        m_Progress.Clear();
        MapIndex = 0;
    }

    void Awake()
    {
        if (maps.Count == 0 && catalog)
            maps = new List<StoryMapAsset>(catalog.Maps);
        // An empty entry in the list (a deleted asset, say) is skipped rather than breaking the screen.
        maps.RemoveAll(m => m == null);
        MapIndex = Mathf.Clamp(StorySession.MapIndex, 0, Mathf.Max(0, maps.Count - 1));
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDestroy()
    {
        if (m_PanelRenderer)
            m_PanelRenderer.UnregisterUIReloadCallback(OnUIReload);
        Detach();
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion || maps.Count == 0)
            return;
        m_UIVersion = version;
        Detach();
        Root = root;
        m_ProgressLabel = root.Q<Label>("story-progress");
        m_Title = root.Q<Label>("story-title");
        m_Complete = root.Q("story-complete");
        m_Hint = root.Q("map-hint");
        m_Background = root.Q<StoryMapBackground>("map-background");
        m_PathLayer = root.Q("path-layer");
        m_NodeLayer = root.Q("node-layer");
        m_Frame = root.Q("map-frame");
        m_World = root.Q("map-world");
        Camera = new StoryMapCamera(m_Frame, m_World);
        Camera.ZoomChanged += ApplyZoom;
        m_Pan = new StoryMapPanManipulator(Camera, () => IsBusy, SkipUnlock);
        m_Frame.AddManipulator(m_Pan);
        Reader = new StoryReader(root, Track) { SpeakerColor = speaker => Map.SpeakerColor(speaker) };
        Wire("story-restart", ResetProgress);
        BuildPartButtons(root.Q("part-tabs"));
        m_Pulse = root.schedule.Execute(() =>
        {
            foreach (var node in m_Nodes)
                node.ToggleInClassList("story-node--pulse-out");
        }).Every(PulseMs);
        ShowMap(MapIndex);
        ResumeAfterScene();
    }

    void Detach()
    {
        CancelMotions();
        if (m_Pan != null)
            m_Frame?.RemoveManipulator(m_Pan);
        m_Pan = null;
        Camera?.Dispose();
        Camera = null;
        m_Pulse?.Pause();
        m_Pulse = null;
        Reader?.Cancel();
        foreach (var (button, action) in m_Wired)
            button.clicked -= action;
        m_Wired.Clear();
        m_Nodes.Clear();
        m_NodeButtons.Clear();
        m_Lines.Clear();
        m_PartButtons.Clear();
    }

    /// <summary>Shows another map. Its progress is kept; a route growing on the old map is skipped.</summary>
    public void SelectMap(int index)
    {
        if (index < 0 || index >= maps.Count || Root == null)
            return;
        CancelMotions();
        Reader.Cancel();
        ShowMap(index);
    }

    /// <summary>Back to the first stage of the current map, with nothing cleared.</summary>
    public void ResetProgress()
    {
        CancelMotions();
        Reader?.Cancel();
        Progress.Reset();
        RefreshView();
        FrameCurrentStage();
    }

    /// <summary>What a tap on a stage icon does. Ignored while a route grows, and for locked stages.</summary>
    public bool OpenStage(int index)
    {
        if (IsBusy || Reader == null || Reader.IsOpen || Progress.StateOf(index) == StoryStageState.Locked)
            return false;
        var chapter = Progress.Chapters[index];
        if (chapter.PlaysScene)
        {
            // The stage is a scene of its own: open it, to come back here. Played to the end, it clears the stage.
            StorySession.Playing = (Map.name, index);
            SceneNavigator.OpenFrom(chapter.SceneName, gameObject.scene.name);
            return true;
        }
        Reader.Open(index, chapter, () => OnStoryFinished(index));
        return true;
    }

    /// <summary>
    /// Back from a stage's scene (called when the screen is built): its map is shown, and if the scene was played to
    /// the end, the stage is cleared and the unlock plays after a moment, as after reading. True when that happens.
    /// </summary>
    public bool ResumeAfterScene()
    {
        if (!(StorySession.Playing is (string mapName, int stage)))
            return false;
        StorySession.Playing = null;
        var finished = SceneNavigator.TakeReturnedFinished();
        var mapIndex = maps.FindIndex(m => m.name == mapName);
        if (mapIndex < 0 || Root == null)
            return false;
        if (mapIndex != MapIndex)
            ShowMap(mapIndex);
        if (!finished)
            return false;
        IsBusy = true;
        Track(Root.schedule.Execute(() =>
        {
            IsBusy = false;
            OnStoryFinished(stage);
        }).StartingIn(ReturnDelayMs));
        return true;
    }

    void BuildPartButtons(VisualElement container)
    {
        container.Clear();
        for (var i = 0; i < maps.Count; i++)
        {
            var index = i;
            var button = new Button { name = "part-" + i };
            button.AddToClassList("part-button");
            container.Add(button);
            m_PartButtons.Add(button);
            Wire(button, () => SelectMap(index));
        }
    }

    void ShowMap(int index)
    {
        MapIndex = index;
        StorySession.MapIndex = index;
        m_Background.Map = Map;
        m_Title.text = Map.title;
        BuildMap();
        RefreshView();
        FrameCurrentStage();
    }

    void BuildMap()
    {
        m_PathLayer.Clear();
        m_NodeLayer.Clear();
        m_Nodes.Clear();
        m_NodeButtons.Clear();
        m_Lines.Clear();
        var stages = Map.stages;
        for (var i = 1; i < stages.Count; i++)
        {
            // The route into stage i, drawn the way that stage asks for.
            var line = new StoryPathLine
            {
                name = "path-" + (i - 1),
                From = stages[i - 1].position,
                To = stages[i].position,
                Bend = stages[i].routeBend,
                Dashed = stages[i].routeStyle == StoryRouteStyle.SeaRoute,
            };
            m_PathLayer.Add(line);
            m_Lines.Add(line);
        }
        for (var i = 0; i < stages.Count; i++)
        {
            var index = i;
            // A zero-size anchor at the stage's map position; the parts are laid out around it, so the pop
            // can scale them without fighting a centring translate.
            var node = new VisualElement { name = "stage-" + i, pickingMode = PickingMode.Ignore };
            node.AddToClassList("story-node");
            node.style.left = Length.Percent(stages[i].position.x * 100f);
            node.style.top = Length.Percent(stages[i].position.y * 100f);

            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.AddToClassList("story-node__body");
            var pulse = new VisualElement { pickingMode = PickingMode.Ignore };
            pulse.AddToClassList("story-node__pulse");
            var button = new Button { name = "stage-button-" + i };
            button.AddToClassList("story-node__button");
            // A press that turned into a drag of the map (or skipped an unlock) is not a tap on the icon.
            button.clicked += () =>
            {
                if (m_Pan == null || !m_Pan.PressWasConsumed)
                    OpenStage(index);
            };
            var number = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
            number.AddToClassList("story-node__number");
            button.Add(number);
            if (stages[i].PlaysScene)
            {
                // A stage that opens a scene (an adventure, a cutscene) is marked with a play badge.
                var badge = new Label("▶") { name = "stage-scene-" + i, pickingMode = PickingMode.Ignore };
                badge.AddToClassList("story-node__scene");
                button.Add(badge);
            }
            var clear = new Label("CLEAR") { pickingMode = PickingMode.Ignore };
            clear.AddToClassList("story-node__clear");
            var next = new Label("NEXT") { pickingMode = PickingMode.Ignore };
            next.AddToClassList("story-node__next");
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("story-node__shadow");
            var ring = new VisualElement { pickingMode = PickingMode.Ignore };
            ring.AddToClassList("story-node__ring");
            node.Add(shadow);
            node.Add(ring);
            body.Add(pulse);
            body.Add(button);
            body.Add(clear);
            body.Add(next);

            var title = new Label(stages[i].title) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("story-node__title");
            node.Add(body);
            node.Add(title);
            m_NodeLayer.Add(node);
            m_Nodes.Add(node);
            m_NodeButtons.Add(button);
        }
    }

    void OnStoryFinished(int index)
    {
        // Settle the progress first; everything after this is only how it looks.
        if (!Progress.Complete(index))
        {
            RefreshView();
            return;
        }
        var nextIndex = index + 1;
        m_RevealIndex = nextIndex < Progress.Count ? nextIndex : -1;
        RefreshView();
        Track(UiMotion.PlayFrom(m_Nodes[index], "story-node--stamp"));
        IsBusy = true;
        if (m_RevealIndex < 0)
        {
            // The last stage: pull back to the whole map, then the banner.
            Camera.MoveTo(new Vector2(0.5f, 0.5f), StoryMapCamera.MinZoom, ZoomOutMs);
            Track(UiMotion.PlayFrom(m_Complete, "story-complete--hidden", ZoomOutMs / 2));
            Track(Root.schedule.Execute(() => IsBusy = false).StartingIn(ZoomOutMs));
            return;
        }
        // If the player looked away, come back to the cleared stage first, so the road starts on screen.
        var from = Map.stages[index].position;
        var offset = Camera.MapToFrame(from) - Camera.FrameSize * 0.5f;
        var approach = offset.magnitude > Mathf.Min(Camera.FrameSize.x, Camera.FrameSize.y) * 0.2f ? ApproachMs : 0;
        if (approach == 0)
        {
            GrowLine(index);
            return;
        }
        Camera.MoveTo(from, Camera.Zoom, approach);
        Track(Root.schedule.Execute(() => GrowLine(index)).StartingIn(approach));
    }

    /// <summary>How long the road into stage <paramref name="lineIndex"/> + 1 takes to grow: longer roads take longer.</summary>
    public long GrowDurationMs(int lineIndex)
    {
        var a = Vector2.Scale(Map.stages[lineIndex].position, StoryMapValidator.MapSize);
        var b = Vector2.Scale(Map.stages[lineIndex + 1].position, StoryMapValidator.MapSize);
        var length = StoryPathLine.CurveLength(a, b, Map.stages[lineIndex + 1].routeBend);
        return (long)Mathf.Clamp(length / GrowSpeed, MinGrowMs, MaxGrowMs);
    }

    void GrowLine(int index)
    {
        var line = m_Lines[index];
        line.Progress = 0f;
        var duration = GrowDurationMs(index);
        Camera.Follow(() => TipOnMap(line));
        long elapsed = 0;
        IVisualElementScheduledItem grow = null;
        grow = line.schedule.Execute(timer =>
        {
            elapsed += timer.deltaTime;
            var t = Mathf.Clamp01(elapsed / (float)duration);
            // Ease in and out: the route starts gently, speeds up, and settles on the next stage.
            line.Progress = t * t * (3f - 2f * t);
            if (t < 1f)
                return;
            grow.Pause();
            DropIn(index + 1);
        }).Every(16);
        Track(grow);
    }

    // The growing tip in map coordinates (0–1), for the camera to follow.
    static Vector2 TipOnMap(StoryPathLine line)
    {
        var rect = line.contentRect;
        if (rect.width <= 0f || rect.height <= 0f)
            return line.To;
        var tip = line.TipPosition;
        return new Vector2(tip.x / rect.width, tip.y / rect.height);
    }

    /// <summary>
    /// The new icon falls from above and turns once on its Y axis on the way down. UI Toolkit only rotates in the
    /// plane, so the turn is the icon's width going through cos(angle), with the plain back shown while it faces away.
    /// Then it lands: a squash and a bounce, a ring on the ground, a small shake; the camera settles last.
    /// </summary>
    void DropIn(int index)
    {
        m_RevealIndex = -1;
        RefreshView();
        var node = m_Nodes[index];
        var body = node.Q(className: "story-node__body");
        var shadow = node.Q(className: "story-node__shadow");
        var target = Map.stages[index].position;
        Camera.Follow(() => target);
        node.AddToClassList(DroppingClass);
        long elapsed = 0;
        var landed = false;
        IVisualElementScheduledItem drop = null;
        void Pose(long time)
        {
            if (time < DropMs)
            {
                var t = time / (float)DropMs;
                // Falling: slow at the top, fastest at the ground. The turn slows as it lands, ending face up.
                var angle = 360f * (1f - (1f - t) * (1f - t));
                var cos = Mathf.Cos(angle * Mathf.Deg2Rad);
                node.EnableInClassList(BackClass, cos < 0f);
                body.style.translate = new Translate(0f, -DropHeight * (1f - t * t));
                body.style.scale = new Scale(new Vector2(Mathf.Max(Mathf.Abs(cos), 0.06f), 1f));
                body.style.opacity = Mathf.Clamp01(t / 0.2f);
                shadow.style.opacity = 0.55f * t;
                shadow.style.scale = new Scale(Vector2.one * (0.3f + 0.7f * t));
                return;
            }
            if (!landed)
            {
                landed = true;
                node.RemoveFromClassList(BackClass);
                Track(UiMotion.PlayFrom(node, "story-node--ring-start"));
                Camera.Shake(7f, 260f);
            }
            var u = Mathf.Clamp01((time - DropMs) / (float)LandMs);
            // Squashed flat on impact, then a damped bounce back to its shape.
            var squash = 0.3f * Mathf.Exp(-4f * u) * Mathf.Cos(3f * Mathf.PI * u);
            body.style.translate = new Translate(0f, 0f);
            body.style.scale = new Scale(new Vector2(1f + squash * 0.7f, 1f - squash));
            body.style.opacity = 1f;
            shadow.style.opacity = 0.55f * (1f - u);
            shadow.style.scale = new Scale(Vector2.one * (1f + 0.3f * u));
            if (u < 1f)
                return;
            drop.Pause();
            ClearDrop(node);
            Camera.MoveTo(FocusPoint(), Camera.Zoom, SettleMs);
            IsBusy = false;
        }
        Pose(0);
        drop = node.schedule.Execute(timer =>
        {
            elapsed += timer.deltaTime;
            Pose(elapsed);
        }).Every(16);
        Track(drop);
    }

    static void ClearDrop(VisualElement node)
    {
        node.RemoveFromClassList(DroppingClass);
        node.RemoveFromClassList(BackClass);
        var body = node.Q(className: "story-node__body");
        body.style.translate = StyleKeyword.Null;
        body.style.scale = StyleKeyword.Null;
        body.style.opacity = StyleKeyword.Null;
        var shadow = node.Q(className: "story-node__shadow");
        shadow.style.opacity = StyleKeyword.Null;
        shadow.style.scale = StyleKeyword.Null;
    }

    /// <summary>A double tap during an unlock: everything jumps to how it ends.</summary>
    public void SkipUnlock()
    {
        if (!IsBusy)
            return;
        CancelMotions();
        RefreshView();
        Camera.Jump(FocusPoint(), Progress.IsComplete ? StoryMapCamera.MinZoom : Camera.Zoom);
    }

    /// <summary>
    /// Where the camera rests: the current stage, nudged a quarter of the way towards the next one so the way
    /// ahead is in view. A finished map rests on its middle (and is shown whole).
    /// </summary>
    public Vector2 FocusPoint()
    {
        var current = Progress.CurrentIndex;
        if (current < 0)
            return new Vector2(0.5f, 0.5f);
        var here = Map.stages[current].position;
        return current + 1 < Map.stages.Count ? Vector2.Lerp(here, Map.stages[current + 1].position, 0.25f) : here;
    }

    // The map opens on the newest stage at the focus zoom, or whole when it is finished.
    void FrameCurrentStage()
    {
        Camera.Jump(FocusPoint(), Progress.IsComplete ? StoryMapCamera.MinZoom : StoryMapCamera.FocusZoom);
        ApplyZoom(Camera.Zoom);
    }

    /// <summary>How much bigger icons and roads are drawn at a zoom: less than the map itself, so a close view still fits a few stages.</summary>
    public static float IconScale(float zoom) => Mathf.Sqrt(zoom);

    void ApplyZoom(float zoom)
    {
        var scale = IconScale(zoom);
        foreach (var node in m_Nodes)
            node.style.scale = new Scale(new Vector2(scale, scale));
        foreach (var line in m_Lines)
            line.WidthScale = scale;
        if (m_Background != null)
            m_Background.StrokeScale = zoom;
    }

    /// <summary>Shows the progress as it is now, with no motion.</summary>
    void RefreshView()
    {
        if (Root == null)
            return;
        for (var i = 0; i < m_Nodes.Count; i++)
        {
            var state = Progress.StateOf(i);
            var shown = state != StoryStageState.Locked && i != m_RevealIndex;
            var node = m_Nodes[i];
            // display: none, not just transparent: a hidden icon must not take a tap.
            node.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            node.EnableInClassList("story-node--current", state == StoryStageState.Current);
            node.EnableInClassList("story-node--cleared", state == StoryStageState.Cleared);
        }
        for (var i = 0; i < m_Lines.Count; i++)
        {
            // A route is complete once the stage at its end is on the map.
            var endShown = Progress.StateOf(i + 1) != StoryStageState.Locked && i + 1 != m_RevealIndex;
            m_Lines[i].Progress = endShown ? 1f : 0f;
        }
        for (var i = 0; i < m_PartButtons.Count; i++)
        {
            var progress = ProgressOf(i);
            m_PartButtons[i].text = $"{maps[i].partLabel}　{progress.ClearedCount}/{progress.Count}";
            m_PartButtons[i].EnableInClassList("is-selected", i == MapIndex);
            m_PartButtons[i].EnableInClassList("part-button--complete", progress.IsComplete);
        }
        m_ProgressLabel.text = $"クリア {Progress.ClearedCount} / {Progress.Count}";
        m_Complete.style.display = Progress.IsComplete ? DisplayStyle.Flex : DisplayStyle.None;
        m_Hint.style.display = Progress.IsComplete ? DisplayStyle.None : DisplayStyle.Flex;
    }

    void Wire(string buttonName, Action action)
    {
        var button = Root.Q<Button>(buttonName);
        if (button != null)
            Wire(button, action);
    }

    void Wire(Button button, Action action)
    {
        button.clicked += action;
        m_Wired.Add((button, action));
    }

    void Track(IVisualElementScheduledItem item)
    {
        if (m_Motions.Count > 100)
            m_Motions.RemoveAll(m => !m.isActive);
        m_Motions.Add(item);
    }

    void CancelMotions()
    {
        foreach (var motion in m_Motions)
            motion.Pause();
        m_Motions.Clear();
        IsBusy = false;
        m_RevealIndex = -1;
        Root?.Query(className: HiddenClass).ForEach(e => e.RemoveFromClassList(HiddenClass));
        Root?.Query(className: "story-node--stamp").ForEach(e => e.RemoveFromClassList("story-node--stamp"));
        m_Complete?.RemoveFromClassList("story-complete--hidden");
        foreach (var node in m_Nodes)
            ClearDrop(node);
        Root?.Query(className: "story-node--ring-start").ForEach(e => e.RemoveFromClassList("story-node--ring-start"));
        Camera?.Stop();
    }
}
