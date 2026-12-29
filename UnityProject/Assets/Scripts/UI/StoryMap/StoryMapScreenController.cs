using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The story map: stage icons on a 2D map. Tapping the glowing icon plays its story; when the story ends the
/// stage is cleared, a road grows from it to the next stage, and the next icon pops up at the road's end.
/// The progress is settled first (StoryProgress); the road and the pop are presentation only, and the view
/// can always be rebuilt from the progress (on reload or 最初から).
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class StoryMapScreenController : MonoBehaviour
{
    public const long LineGrowMs = 900;
    public const long RevealMs = 500;
    public const long PulseMs = 900;

    const string HiddenClass = "story-node--hidden";

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    readonly List<VisualElement> m_Nodes = new List<VisualElement>();
    readonly List<Button> m_NodeButtons = new List<Button>();
    readonly List<StoryPathLine> m_Lines = new List<StoryPathLine>();
    readonly List<IVisualElementScheduledItem> m_Motions = new List<IVisualElementScheduledItem>();
    readonly List<(Button button, Action action)> m_Wired = new List<(Button, Action)>();
    Label m_ProgressLabel;
    VisualElement m_Complete;
    VisualElement m_Hint;
    // The stage whose icon waits for its road to finish growing; -1 when nothing is waiting.
    int m_RevealIndex = -1;
    // The breathing glow on the current icon runs for the screen's lifetime, apart from the motions 最初から cancels.
    IVisualElementScheduledItem m_Pulse;

    public StoryProgress Progress { get; } = new StoryProgress(StorySample.Create());
    public StoryReader Reader { get; private set; }
    public VisualElement Root { get; private set; }
    /// <summary>True while a road grows or an icon pops up: taps on the map wait until it ends.</summary>
    public bool IsBusy { get; private set; }

    public VisualElement Node(int index) => m_Nodes[index];
    public Button NodeButton(int index) => m_NodeButtons[index];
    public StoryPathLine Line(int index) => m_Lines[index];

    void Awake()
    {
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
        if (version == m_UIVersion)
            return;
        m_UIVersion = version;
        Detach();
        Root = root;
        m_ProgressLabel = root.Q<Label>("story-progress");
        m_Complete = root.Q("story-complete");
        m_Hint = root.Q("map-hint");
        Reader = new StoryReader(root, Track);
        Wire("story-restart", ResetProgress);
        BuildMap(root.Q("path-layer"), root.Q("node-layer"));
        m_Pulse = root.schedule.Execute(() =>
        {
            foreach (var node in m_Nodes)
                node.ToggleInClassList("story-node--pulse-out");
        }).Every(PulseMs);
        RefreshView();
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
    }

    /// <summary>Back to the first stage, with nothing cleared.</summary>
    public void ResetProgress()
    {
        CancelMotions();
        Reader?.Cancel();
        Progress.Reset();
        RefreshView();
    }

    /// <summary>What a tap on a stage icon does. Ignored while a road grows, and for locked stages.</summary>
    public bool OpenStage(int index)
    {
        if (IsBusy || Reader == null || Reader.IsOpen || Progress.StateOf(index) == StoryStageState.Locked)
            return false;
        Reader.Open(index, Progress.Chapters[index], () => OnStoryFinished(index));
        return true;
    }

    void BuildMap(VisualElement pathLayer, VisualElement nodeLayer)
    {
        pathLayer.Clear();
        nodeLayer.Clear();
        var chapters = Progress.Chapters;
        for (var i = 0; i + 1 < chapters.Count; i++)
        {
            var line = new StoryPathLine
            {
                name = "path-" + i,
                From = chapters[i].MapPosition,
                To = chapters[i + 1].MapPosition,
                // Alternate the side the road bows to, so the route winds across the map.
                Bend = i % 2 == 0 ? 0.16f : -0.16f,
            };
            pathLayer.Add(line);
            m_Lines.Add(line);
        }
        for (var i = 0; i < chapters.Count; i++)
        {
            var index = i;
            // A zero-size anchor at the stage's map position; the parts are laid out around it, so the pop
            // can scale them without fighting a centring translate.
            var node = new VisualElement { name = "stage-" + i, pickingMode = PickingMode.Ignore };
            node.AddToClassList("story-node");
            node.style.left = Length.Percent(chapters[i].MapPosition.x * 100f);
            node.style.top = Length.Percent(chapters[i].MapPosition.y * 100f);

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

            var title = new Label(chapters[i].Title) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("story-node__title");
            node.Add(body);
            node.Add(title);
            nodeLayer.Add(node);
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
            // Ease in and out: the road starts gently, speeds up, and settles on the next stage.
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
            // A road is complete once the stage at its end is on the map.
            var endShown = Progress.StateOf(i + 1) != StoryStageState.Locked && i + 1 != m_RevealIndex;
            m_Lines[i].Progress = endShown ? 1f : 0f;
        }
        m_ProgressLabel.text = $"クリア {Progress.ClearedCount} / {Progress.Count}";
        m_Complete.style.display = Progress.IsComplete ? DisplayStyle.Flex : DisplayStyle.None;
        m_Hint.style.display = Progress.IsComplete ? DisplayStyle.None : DisplayStyle.Flex;
    }

    void Wire(string buttonName, Action action)
    {
        var button = Root.Q<Button>(buttonName);
        if (button == null)
            return;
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
