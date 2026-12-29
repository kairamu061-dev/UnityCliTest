using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Builds one button per catalog entry and opens its scene.</summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class LauncherController : MonoBehaviour
{
    [SerializeField] SceneCatalog catalog;
    [SerializeField] AudioSource clickSound;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;

    public VisualElement Root { get; private set; }

    public SceneCatalog Catalog
    {
        get => catalog;
        set => catalog = value;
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

        var list = root.Q("entry-list");
        list.Clear();
        var count = catalog ? catalog.Entries.Count : 0;
        root.Q<Label>("entry-count").text = $"{count} 件の検証シーン";
        if (!catalog)
            return;

        foreach (var entry in catalog.Entries)
        {
            var sceneName = entry.sceneName;
            var button = new Button(() => Open(sceneName)) { name = "open-" + sceneName };
            button.AddToClassList("launcher-entry");
            var title = new Label(entry.title);
            title.AddToClassList("launcher-entry__title");
            var description = new Label(entry.description);
            description.AddToClassList("launcher-entry__description");
            button.Add(title);
            button.Add(description);
            list.Add(button);
        }
    }

    public void Open(string sceneName)
    {
        if (clickSound) clickSound.Play();
        SceneNavigator.Open(sceneName);
    }
}
