using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Wires a verification screen's back button: to the scene it was opened from, else the launcher.</summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class BackToLauncherBinder : MonoBehaviour
{
    [SerializeField] string buttonName = "back-button";
    [SerializeField] AudioSource clickSound;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;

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

        var button = root.Q<Button>(buttonName);
        if (button != null)
            button.clicked += Back;
    }

    void Back()
    {
        if (clickSound) clickSound.Play();
        // Back to where this scene was opened from (the story map, for a stage), else the launcher.
        SceneNavigator.Back();
    }
}
