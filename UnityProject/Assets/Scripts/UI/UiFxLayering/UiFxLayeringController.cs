using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Particles and UI Toolkit: a ParticleSystem rendered to a RenderTexture and shown between two UI layers,
/// and a world-space panel with particles in front of and behind it.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class UiFxLayeringController : MonoBehaviour
{
    [SerializeField] Camera fxCamera;
    [SerializeField] ParticleSystem screenFx;
    [SerializeField] ParticleSystem worldFxFront;
    [SerializeField] ParticleSystem worldFxBehind;
    [SerializeField] int textureSize = 1024;
    [SerializeField] int burstCount = 80;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;

    public VisualElement Root { get; private set; }
    public RenderTexture FxTexture { get; private set; }
    public ParticleSystem ScreenFx => screenFx;
    public ParticleSystem WorldFxFront => worldFxFront;
    public ParticleSystem WorldFxBehind => worldFxBehind;
    public int BurstCount { get; private set; }

    void Awake()
    {
        FxTexture = new RenderTexture(textureSize, textureSize, 16, RenderTextureFormat.ARGB32) { name = "UiFxLayering FX" };
        FxTexture.Create();
        if (fxCamera)
            fxCamera.targetTexture = FxTexture;
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDestroy()
    {
        if (m_PanelRenderer)
            m_PanelRenderer.UnregisterUIReloadCallback(OnUIReload);
        if (fxCamera)
            fxCamera.targetTexture = null;
        if (FxTexture)
        {
            FxTexture.Release();
            Destroy(FxTexture);
        }
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion)
            return;
        m_UIVersion = version;
        Root = root;
        root.Q("layer-fx").style.backgroundImage = Background.FromRenderTexture(FxTexture);
        root.Q<Button>("burst-button").clicked += Burst;
    }

    /// <summary>Emits an extra burst from every particle system.</summary>
    public void Burst()
    {
        BurstCount++;
        foreach (var fx in new[] { screenFx, worldFxFront, worldFxBehind })
        {
            if (fx)
                fx.Emit(burstCount);
        }
    }
}
