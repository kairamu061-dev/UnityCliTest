using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The story map: stage icons on a 2D map. Tapping the glowing icon plays its story; when the story ends the
/// stage is cleared, a route grows from it to the next stage, and the next icon pops up at the route's end.
/// Every map is a <see cref="StoryMapAsset"/>; the part buttons in the header switch between them.
/// The progress is settled first (StoryProgress, one per map); the route and the pop are presentation only,
/// and the view can always be rebuilt from the progress (on reload, 最初から or a map switch).
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class StoryMapScreenController : MonoBehaviour
{
    public const long LineGrowMs = 900;
    public const long RevealMs = 500;
    public const long PulseMs = 900;

    const string HiddenClass = "story-node--hidden";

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
    // The stage whose icon waits for its route to finish growing; -1 when nothing is waiting.
    int m_RevealIndex = -1;
    // The breathing glow on the current icon runs for the screen's lifetime, apart from the motions 最初から cancels.
    IVisualElementScheduledItem m_Pulse;

    public IReadOnlyList<StoryMapAsset> Maps => maps;
    public int MapIndex { get; private set; }
    public StoryMapAsset Map => maps.Count > 0 ? maps[MapIndex] : null;
    public StoryProgress Progress => ProgressOf(MapIndex);
    public StoryReader Reader { get; private set; }
    public VisualElement Root { get; private set; }
    /// <summary>True while a route grows or an icon pops up: taps on the map wait until it ends.</summary>
    public bool IsBusy { get; private set; }

    public VisualElement Node(int index) => m_Nodes[index];
    public Button NodeButton(int index) => m_NodeButtons[index];
    public StoryPathLine Line(int index) => m_Lines[index];
    public int NodeCount => m_Nodes.Count;

    /// <summary>Each map keeps its own progress for as long as the screen lives (memory only).</summary>
    public StoryProgress ProgressOf(int mapIndex)
    {
        while (m_Progress.Count < maps.Count)
            m_Progress.Add(new StoryProgress(maps[m_Progress.Count].CreateChapters()));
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
        Reader = new StoryReader(root, Track) { SpeakerColor = speaker => Map.SpeakerColor(speaker) };
        Wire("story-restart", ResetProgress);
        BuildPartButtons(root.Q("part-tabs"));
        m_Pulse = root.schedule.Execute(() =>
        {
            foreach (var node in m_Nodes)
                node.ToggleInClassList("story-node--pulse-out");
        }).Every(PulseMs);
        ShowMap(MapIndex);
    }

    void Detach()
    {
        CancelMotions();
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
    }

    /// <summary>What a tap on a stage icon does. Ignored while a route grows, and for locked stages.</summary>
    public bool OpenStage(int index)
    {
        if (IsBusy || Reader == null || Reader.IsOpen || Progress.StateOf(index) == StoryStageState.Locked)
            return false;
        Reader.Open(index, Progress.Chapters[index], () => OnStoryFinished(index));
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
        m_Background.Map = Map;
        m_Title.text = Map.title;
        BuildMap();
        RefreshView();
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
            button.clicked += () => OpenStage(index);
            var number = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
            number.AddToClassList("story-node__number");
            button.Add(number);
            var clear = new Label("CLEAR") { pickingMode = PickingMode.Ignore };
            clear.AddToClassList("story-node__clear");
            var next = new Label("NEXT") { pickingMode = PickingMode.Ignore };
            next.AddToClassList("story-node__next");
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
        if (m_RevealIndex >= 0)
            GrowLine(index);
        else
            Track(UiMotion.PlayFrom(m_Complete, "story-complete--hidden", 200));
    }

    void GrowLine(int index)
    {
        IsBusy = true;
        var line = m_Lines[index];
        line.Progress = 0f;
        long elapsed = 0;
        IVisualElementScheduledItem grow = null;
        grow = line.schedule.Execute(timer =>
        {
            elapsed += timer.deltaTime;
            var t = Mathf.Clamp01(elapsed / (float)LineGrowMs);
            // Ease in and out: the route starts gently, speeds up, and settles on the next stage.
            line.Progress = t * t * (3f - 2f * t);
            if (t < 1f)
                return;
            grow.Pause();
            Reveal(index + 1);
        }).Every(16);
        Track(grow);
    }

    void Reveal(int index)
    {
        m_RevealIndex = -1;
        RefreshView();
        Track(UiMotion.PlayFrom(m_Nodes[index], HiddenClass));
        Track(m_Nodes[index].schedule.Execute(() => IsBusy = false).StartingIn(RevealMs));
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
    }
}
