using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UIElements;

/// <summary>
/// Plays a Timeline cutscene under a letterboxed UI: the caption and fade tracks write to it, a thin bar shows how
/// far it has got, スキップ jumps to the end, and もう一度見る plays it again.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class CutsceneScreen : MonoBehaviour, ICutsceneScreen
{
    [SerializeField] PlayableDirector director;
    [SerializeField] float startDelay = 0.4f;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    VisualElement m_Root, m_Caption, m_Place, m_Fade, m_Progress;
    Label m_Speaker, m_Text, m_PlaceText, m_Title;
    Button m_Replay, m_Skip, m_Finish;
    VisualElement m_EndButtons;
    float m_StartIn;

    public PlayableDirector Director => director;
    public VisualElement Root => m_Root;
    public bool IsFinished { get; private set; }
    /// <summary>What the caption track shows now (null when nothing).</summary>
    public string CaptionText { get; private set; }
    public string CaptionSpeaker { get; private set; }
    public CaptionStyle CaptionStyle { get; private set; }
    public float CaptionAlpha { get; private set; }
    public float Fade { get; private set; } = 1f;

    void Awake()
    {
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
        if (director)
        {
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.Hold;
            // The first frame, black, until it starts.
            director.time = 0;
            director.Evaluate();
        }
        m_StartIn = startDelay;
    }

    void OnDestroy()
    {
        if (m_PanelRenderer)
            m_PanelRenderer.UnregisterUIReloadCallback(OnUIReload);
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion)
            return;
        m_UIVersion = version;
        m_Root = root;
        m_Caption = root.Q("cs-caption");
        m_Place = root.Q("cs-place");
        m_Fade = root.Q("cs-fade");
        m_Progress = root.Q("cs-progress-fill");
        m_Speaker = root.Q<Label>("cs-speaker");
        m_Text = root.Q<Label>("cs-text");
        m_PlaceText = root.Q<Label>("cs-place-text");
        m_Title = root.Q<Label>("cs-title");
        m_Replay = root.Q<Button>("cs-replay");
        m_Skip = root.Q<Button>("cs-skip");
        m_Finish = root.Q<Button>("cs-finish");
        m_EndButtons = root.Q("cs-end-buttons");
        m_Replay.clicked += Replay;
        m_Skip.clicked += Skip;
        // Opened from the story map as a stage: マップに戻る clears it there.
        m_Finish.clicked += SceneNavigator.Finish;
        m_EndButtons.EnableInClassList("is-from-map", SceneNavigator.HasReturn);
        Show();
    }

    void Update()
    {
        if (!director)
            return;
        if (m_StartIn > 0f)
        {
            m_StartIn -= Time.deltaTime;
            if (m_StartIn <= 0f)
                director.Play();
        }
        var finished = director.time >= director.duration - 1e-3 && m_StartIn <= 0f;
        if (finished != IsFinished)
        {
            IsFinished = finished;
            Show();
        }
        if (m_Progress != null && director.duration > 0)
            m_Progress.style.width = Length.Percent((float)(director.time / director.duration) * 100f);
    }

    public void Replay()
    {
        if (!director)
            return;
        m_StartIn = 0f;
        IsFinished = false;
        director.time = 0;
        director.Evaluate();
        director.Play();
        Show();
    }

    /// <summary>Straight to the end (its last frame: the title on black).</summary>
    public void Skip()
    {
        if (!director)
            return;
        m_StartIn = 0f;
        director.time = director.duration;
        director.Evaluate();
        director.Pause();
        IsFinished = true;
        Show();
    }

    // ---- What the tracks drive ----

    public void SetCaption(string speaker, string text, CaptionStyle style, float alpha)
    {
        CaptionSpeaker = alpha > 0f ? speaker : null;
        CaptionText = alpha > 0f ? text : null;
        CaptionStyle = style;
        CaptionAlpha = alpha;
        Show();
    }

    public void SetFade(float black)
    {
        Fade = black;
        if (m_Fade != null)
            m_Fade.style.opacity = black;
    }

    void Show()
    {
        if (m_Root == null)
            return;
        var line = CaptionText != null && CaptionStyle == CaptionStyle.Line;
        m_Caption.style.opacity = line ? CaptionAlpha : 0f;
        if (line)
        {
            m_Speaker.text = CaptionSpeaker ?? "";
            m_Speaker.style.display = string.IsNullOrEmpty(CaptionSpeaker) ? DisplayStyle.None : DisplayStyle.Flex;
            m_Text.text = CaptionText;
        }
        var place = CaptionText != null && CaptionStyle == CaptionStyle.Place;
        m_Place.style.opacity = place ? CaptionAlpha : 0f;
        if (place)
            m_PlaceText.text = CaptionText;
        var title = CaptionText != null && CaptionStyle == CaptionStyle.Title;
        m_Title.style.opacity = title ? CaptionAlpha : 0f;
        if (title)
            m_Title.text = CaptionText;
        m_Fade.style.opacity = Fade;
        m_EndButtons.EnableInClassList("is-shown", IsFinished);
        m_Skip.SetEnabled(!IsFinished);
    }
}
