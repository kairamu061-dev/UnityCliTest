using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// UI animation features: an Animator driving visual elements through an AnimationClip,
/// UIAnimationClips played from USS, and a custom filter (FilterFunctionDefinition) animated from C#.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class UiAnimationScreenController : MonoBehaviour
{
    public const string ClaimTrigger = "Claim";

    [SerializeField] Animator rewardAnimator;
    [SerializeField] UnityEngine.Playables.PlayableDirector sequenceDirector;
    [SerializeField] FilterFunctionDefinition waveFilter;
    [SerializeField] AudioSource claimSound;
    [SerializeField] float waveAmplitude = 0.025f;
    /// <summary>Radians per second.</summary>
    [SerializeField] float waveSpeed = 4f;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    VisualElement m_FilterTarget;
    Label m_RewardState;
    Button m_UiClipToggle;
    Button m_FilterToggle;
    IVisualElementScheduledItem m_FilterTick;
    IVisualElementScheduledItem m_RewardReset;
    Label m_TimelineTime;

    public VisualElement Root { get; private set; }
    public Animator RewardAnimator => rewardAnimator;
    public UnityEngine.Playables.PlayableDirector SequenceDirector => sequenceDirector;
    public int ClaimCount { get; private set; }
    public bool UiClipsPaused { get; private set; }
    public bool FilterEnabled { get; private set; } = true;
    public float FilterPhase { get; private set; }

    public FilterFunctionDefinition WaveFilter
    {
        get => waveFilter;
        set => waveFilter = value;
    }

    public Animator Animator
    {
        get => rewardAnimator;
        set => rewardAnimator = value;
    }

    void Awake()
    {
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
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
        Root = root;

        m_RewardState = root.Q<Label>("reward-state");
        m_FilterTarget = root.Q("filter-target");
        m_UiClipToggle = root.Q<Button>("uiclip-toggle");
        m_FilterToggle = root.Q<Button>("filter-toggle");
        root.Q<Button>("claim-button").clicked += Claim;
        m_UiClipToggle.clicked += () => SetUiClipsPaused(!UiClipsPaused);
        m_FilterToggle.clicked += () => SetFilterEnabled(!FilterEnabled);

        m_TimelineTime = root.Q<Label>("timeline-time");
        root.Q<Button>("timeline-play").clicked += PlaySequence;
        root.schedule.Execute(UpdateTimelineLabel).Every(50);
        m_FilterTick = root.schedule.Execute(TickFilter).Every(16);
        SetUiClipsPaused(false);
        SetFilterEnabled(true);
        m_RewardState.text = "待機中（Idle ステート）";
    }

    /// <summary>Fires the Animator's Claim trigger: Idle → Claim → back to Idle.</summary>
    public void Claim()
    {
        if (!rewardAnimator)
            return;
        ClaimCount++;
        rewardAnimator.SetTrigger(ClaimTrigger);
        if (claimSound) claimSound.Play();
        m_RewardState.text = $"受け取りました！（Claim ステート・{ClaimCount} 回目）";
        m_RewardReset?.Pause();
        m_RewardReset = Root.schedule.Execute(() => m_RewardState.text = "待機中（Idle ステート）").StartingIn(1200);
    }

    /// <summary>Plays the Timeline sequence from the start.</summary>
    public void PlaySequence()
    {
        if (!sequenceDirector)
            return;
        sequenceDirector.time = 0;
        sequenceDirector.Play();
    }

    void UpdateTimelineLabel()
    {
        if (m_TimelineTime == null || !sequenceDirector)
            return;
        var playing = sequenceDirector.state == UnityEngine.Playables.PlayState.Playing;
        m_TimelineTime.text = playing
            ? $"再生中  t = {sequenceDirector.time:0.00} / {sequenceDirector.duration:0.00} s"
            : "停止中（PlayableDirector）";
    }

    /// <summary>Pauses or resumes every UIAnimationClip on the badges through animation-play-state.</summary>
    public void SetUiClipsPaused(bool paused)
    {
        UiClipsPaused = paused;
        Root?.Q("badge-row")?.EnableInClassList("is-paused", paused);
        if (m_UiClipToggle != null)
            m_UiClipToggle.text = paused ? "再生する" : "一時停止";
    }

    public void SetFilterEnabled(bool enabled)
    {
        FilterEnabled = enabled;
        if (m_FilterToggle != null)
            m_FilterToggle.text = enabled ? "フィルターを外す" : "フィルターをかける";
        ApplyFilter();
    }

    void TickFilter(TimerState timer)
    {
        if (!FilterEnabled)
            return;
        FilterPhase = (FilterPhase + timer.deltaTime / 1000f * waveSpeed) % (Mathf.PI * 2f);
        ApplyFilter();
    }

    void ApplyFilter()
    {
        if (m_FilterTarget == null)
            return;
        if (!FilterEnabled || !waveFilter)
        {
            m_FilterTarget.style.filter = new List<FilterFunction>();
            return;
        }
        var wave = new FilterFunction(waveFilter);
        wave.AddParameter(new FilterParameter(waveAmplitude));
        wave.AddParameter(new FilterParameter(FilterPhase));
        m_FilterTarget.style.filter = new List<FilterFunction> { wave };
    }
}
