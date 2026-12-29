using System.Collections.Generic;
using Unity.UI.Shaders.UITK.Sample;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// URP-only UI Toolkit features: UI Shader Graph materials on elements, and backdrop-filter
/// (a built-in blur and a custom Shader Graph filter) over content that keeps moving behind it.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class UiUrpScreenController : MonoBehaviour
{
    [SerializeField] Material backgroundMaterial;
    [SerializeField] Material buttonMaterial;
    [SerializeField] Material progressMaterial;
    [SerializeField] FilterFunctionDefinition pixelationFilter;
    /// <summary>Panel pixels per second.</summary>
    [SerializeField] float marqueeSpeed = 120f;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    VisualElement m_MarqueeTrack;
    VisualElement m_GlassPixel;
    MeterBinding m_Meter;
    Label m_ProgressLabel;
    Button m_BackdropToggle;
    float m_PixelTime;

    public VisualElement Root { get; private set; }
    public bool BackdropEnabled { get; private set; } = true;
    public bool MarqueePaused { get; set; }
    public float MarqueeOffset { get; private set; }
    public float ProgressValue => m_Meter?.Value ?? 0f;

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

        // UI Shader Graph: the sample's manipulators clone the material per element and feed it size and state.
        var background = root.Q("urp-bg");
        background.AddManipulator(new ElementSizeBinding(backgroundMaterial));
        var button = root.Q<Button>("sg-button");
        button.AddManipulator(new ElementSizeBinding(buttonMaterial));
        button.AddManipulator(new InteractiveElementStateBinding(buttonMaterial));
        var progress = root.Q("sg-progress");
        progress.AddManipulator(new ElementSizeBinding(progressMaterial));
        m_Meter = new MeterBinding(progressMaterial);
        progress.AddManipulator(m_Meter);
        m_ProgressLabel = root.Q<Label>("sg-progress-label");

        BuildMarquee(root.Q("marquee-track"));
        m_GlassPixel = root.Q("glass-pixel");
        m_BackdropToggle = root.Q<Button>("backdrop-toggle");
        m_BackdropToggle.clicked += () => SetBackdropEnabled(!BackdropEnabled);

        root.schedule.Execute(Tick).Every(16);
        SetBackdropEnabled(true);
    }

    void BuildMarquee(VisualElement track)
    {
        m_MarqueeTrack = track;
        track.Clear();
        var units = UnitRoster.CreateSample(14, 21);
        // Two copies side by side, so the strip can wrap around without a gap.
        for (var copy = 0; copy < 2; copy++)
        {
            foreach (var unit in units)
            {
                var card = new VisualElement();
                card.AddToClassList("marquee-card");
                var icon = new VisualElement();
                icon.AddToClassList("unit-icon");
                var label = new Label();
                label.AddToClassList("unit-icon__label");
                icon.Add(label);
                UnitRowBinder.ApplyIcon(icon, label, unit);
                var name = new Label(unit.Name);
                name.AddToClassList("marquee-card__name");
                card.Add(icon);
                card.Add(name);
                track.Add(card);
            }
        }
    }

    /// <summary>Turns both backdrop filters on or off; the content behind stays the same.</summary>
    public void SetBackdropEnabled(bool enabled)
    {
        BackdropEnabled = enabled;
        Root?.Q("glass-row")?.EnableInClassList("backdrop-off", !enabled);
        if (m_BackdropToggle != null)
            m_BackdropToggle.text = enabled ? "背景フィルターを外す" : "背景フィルターをかける";
        ApplyPixelation();
    }

    void Tick(TimerState timer)
    {
        var dt = timer.deltaTime / 1000f;
        if (!MarqueePaused && m_MarqueeTrack != null)
        {
            var loop = m_MarqueeTrack.layout.width * 0.5f;
            if (loop > 1f)
            {
                MarqueeOffset = (MarqueeOffset + marqueeSpeed * dt) % loop;
                m_MarqueeTrack.style.translate = new Translate(-MarqueeOffset, 0);
            }
        }
        if (m_Meter != null)
        {
            m_Meter.Value = Mathf.Repeat(Time.time * 0.25f, 1f);
            m_ProgressLabel.text = $"{Mathf.RoundToInt(m_Meter.Value * 100)}%";
        }
        m_PixelTime += dt;
        ApplyPixelation();
    }

    void ApplyPixelation()
    {
        if (m_GlassPixel == null)
            return;
        if (!BackdropEnabled || !pixelationFilter)
        {
            m_GlassPixel.style.backdropFilter = new List<FilterFunction>();
            return;
        }
        var cell = Mathf.Lerp(8f, 28f, 0.5f + 0.5f * Mathf.Sin(m_PixelTime * 1.2f));
        var pixelate = new FilterFunction(pixelationFilter);
        pixelate.AddParameter(new FilterParameter(cell));
        m_GlassPixel.style.backdropFilter = new List<FilterFunction> { pixelate };
    }
}
