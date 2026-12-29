using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.UIElements.TestFramework;

public class UnitListScreenStatesTest : RuntimeUITestFixture
{
    const int UnitCount = 150;

    Camera m_Camera;
    UnitListScreenController m_Screen;

    [UnityTest]
    public IEnumerator States()
    {
        // The debug overlay would cover the top-left of the captures.
        DebugStatsOverlay.Instance?.SetVisible(false);
        m_Camera = new GameObject("Background").AddComponent<Camera>();
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = new Color(0.06f, 0.06f, 0.06f);
        var go = new GameObject("UnitListUI");
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        m_Screen = go.AddComponent<UnitListScreenController>();
#if UNITY_EDITOR
        panel.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
        panel.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UnitList/UnitListScreen.uxml");
        m_Screen.CardTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UnitList/UnitCard.uxml");
#endif
        go.SetActive(true);
        yield return null;
        SetPanelRenderer(panel);
        m_Screen.SetUnits(UnitRoster.CreateSample(UnitCount, 7));
        simulate.FrameUpdate();

        var list = rootVisualElement.Q<ListView>("unit-list");
        Assert.That(m_Screen.List.Items.Count, Is.EqualTo(UnitCount));

        // Virtualization: only the visible rows exist, not one per unit.
        var boundRows = list.Query(className: UnitGridPresenter.RowClass).ToList().Count;
        var cards = list.Query(className: "unit-card").ToList().Count;
        Debug.Log($"[UI check] grid: {m_Screen.List.Columns} columns, {boundRows} row elements, {cards} card elements for {UnitCount} units");
        Assert.That(m_Screen.List.Columns, Is.GreaterThanOrEqualTo(4), "several cards side by side");
        Assert.That(boundRows, Is.InRange(1, 12), "only the visible rows exist");
        Assert.That(cards, Is.LessThan(UnitCount / 2), "only the visible rows' cards exist");

        // Sort through the window: 並び替え opens it on the sort tab, and nothing changes before 決定.
        var dialog = m_Screen.ViewDialog;
        simulate.Click(rootVisualElement.Q<Button>("open-sort"));
        simulate.FrameUpdate();
        Assert.That(dialog.IsOpen, Is.True);
        Assert.That(dialog.ActivePage, Is.EqualTo(UnitViewDialog.Page.Sort));
        simulate.Click(rootVisualElement.Q<Button>("sort-key-Level"));
        simulate.FrameUpdate();
        Assert.That(rootVisualElement.Q("sort-key-Level").ClassListContains(UnitViewDialog.SelectedClass), Is.True);
        Assert.That(m_Screen.SortKey, Is.EqualTo(UnitSortKey.Power), "not applied before 決定");
        simulate.Click(rootVisualElement.Q<Button>("view-dialog-apply"));
        simulate.FrameUpdate();
        Assert.That(dialog.IsOpen, Is.False);
        Assert.That(m_Screen.SortKey, Is.EqualTo(UnitSortKey.Level));
        Assert.That(m_Screen.List.Items[0].Level, Is.EqualTo(m_Screen.List.Items.Max(u => u.Level)));
        Assert.That(rootVisualElement.Q<Button>("open-sort").text, Does.Contain("レベル"));

        // The quick order button flips the order without opening the window.
        simulate.Click(rootVisualElement.Q<Button>("toggle-order"));
        simulate.FrameUpdate();
        Assert.That(m_Screen.List.Items[0].Level, Is.EqualTo(m_Screen.List.Items.Min(u => u.Level)));
        simulate.Click(rootVisualElement.Q<Button>("toggle-order"));
        simulate.FrameUpdate();

        // Switching tabs inside the window.
        simulate.Click(rootVisualElement.Q<Button>("open-sort"));
        simulate.FrameUpdate();
        simulate.Click(rootVisualElement.Q<Tab>("tab-filter").tabHeader);
        simulate.FrameUpdate();
        Assert.That(dialog.ActivePage, Is.EqualTo(UnitViewDialog.Page.Filter));

        // Filter: すべて解除 leaves nothing, so 決定 is disabled; then keep only ヒーラー.
        simulate.Click(rootVisualElement.Q<Button>("roles-none"));
        simulate.FrameUpdate();
        Assert.That(rootVisualElement.Q<Label>("view-dialog-result").text, Does.Contain("いません"));
        Assert.That(rootVisualElement.Q("view-dialog-apply").enabledSelf, Is.False);
        simulate.Click(rootVisualElement.Q<Button>("filter-role-Healer"));
        simulate.FrameUpdate();
        Assert.That(rootVisualElement.Q("view-dialog-apply").enabledSelf, Is.True);
        Assert.That(rootVisualElement.Q<Tab>("tab-filter").tabHeader.ClassListContains("view-tabs__header--filtered"), Is.True);
        simulate.Click(rootVisualElement.Q<Button>("view-dialog-apply"));
        simulate.FrameUpdate();
        Assert.That(m_Screen.List.Items.All(u => u.Role == UnitRole.Healer), Is.True);
        Assert.That(rootVisualElement.Q<Label>("filter-summary").text, Does.Contain("ヒーラー"));
        Assert.That(rootVisualElement.Q("open-filter").ClassListContains("view-button--active"), Is.True);

        // キャンセル and the backdrop drop the edit.
        var healers = m_Screen.List.Items.Count;
        simulate.Click(rootVisualElement.Q<Button>("open-filter"));
        simulate.FrameUpdate();
        Assert.That(dialog.ActivePage, Is.EqualTo(UnitViewDialog.Page.Filter));
        simulate.Click(rootVisualElement.Q<Button>("filter-element-Fire"));
        simulate.Click(rootVisualElement.Q<Button>("view-dialog-cancel"));
        simulate.FrameUpdate();
        Assert.That(dialog.IsOpen, Is.False);
        Assert.That(m_Screen.ViewSettings.Elements.Count, Is.EqualTo(UnitViewSettings.AllElements.Length));
        Assert.That(m_Screen.List.Items.Count, Is.EqualTo(healers));
        simulate.Click(rootVisualElement.Q<Button>("open-filter"));
        simulate.FrameUpdate();
        simulate.Click(rootVisualElement.Q("view-dialog-backdrop").worldBound.position + new Vector2(20, 20));
        simulate.FrameUpdate();
        Assert.That(dialog.IsOpen, Is.False, "a press on the backdrop closes the window");

        // Select by clicking a row.
        simulate.Click(list.Q(className: "unit-card"));
        simulate.FrameUpdate();
        Assert.That(m_Screen.Selected, Is.Not.Null);
        Assert.That(rootVisualElement.Q("detail-content").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));

        // Scrolling to the end binds the last unit.
        m_Screen.ResetState();
        simulate.FrameUpdate();
        var last = m_Screen.List.Items[m_Screen.List.Items.Count - 1];
        m_Screen.List.ScrollToIndex(m_Screen.List.Items.Count - 1);
        for (var i = 0; i < 3; i++)
            simulate.FrameUpdate();
        Assert.That(list.Query(className: "unit-card-host").ToList().Any(r => r.userData == last), Is.True, "last unit not bound after scrolling");

        // Let the Game view render a few real frames before the first capture.
        for (var i = 0; i < 3; i++)
            yield return null;

        yield return Capture("default",() => { }, "unit-list", "detail-pane", "back-button", "open-sort");
        yield return Capture("selected", () => m_Screen.SelectUnit(m_Screen.List.Items[2].Id), "detail-icon", "detail-name", "stat-power");
        yield return Capture("level-healer", () => m_Screen.SetViewSettings(LevelHealers()), "unit-list", "filter-summary", "open-filter");
        m_Screen.ViewDialog.Open(m_Screen.ViewSettings, UnitViewDialog.Page.Sort);
        for (var i = 0; i < 5; i++) simulate.FrameUpdate();
        var next = rootVisualElement.Q(className: "unity-tab-view__next-button");
        Assert.That(next.resolvedStyle.visibility, Is.EqualTo(Visibility.Hidden), "two tabs fit: no scroll arrow on the tab row");
        m_Screen.ViewDialog.Close();
        yield return Capture("dialog-sort", () => m_Screen.ViewDialog.Open(m_Screen.ViewSettings, UnitViewDialog.Page.Sort), "view-dialog-window", "sort-key-Power");
        yield return Capture("dialog-filter", () => m_Screen.ViewDialog.Open(SomeFilters(), UnitViewDialog.Page.Filter), "view-dialog-window", "filter-role-Healer", "filter-element-Fire", "filter-rarity-4");
        yield return Capture("marked", () =>
        {
            var ids = m_Screen.List.Items.Take(3).Select(u => u.Id).ToArray();
            m_Screen.List.SetMarked(ids);
            m_Screen.SelectUnit(ids[1]);
        }, "detail-marked");
        yield return Capture("scrolled-end", () => m_Screen.List.ScrollToIndex(m_Screen.List.Items.Count - 1), "unit-list");

        DebugStatsOverlay.Instance?.SetVisible(false); // back to the default (off)

        Object.Destroy(go);
        Object.Destroy(m_Camera.gameObject);
    }

    static UnitViewSettings LevelHealers()
    {
        var settings = new UnitViewSettings { SortKey = UnitSortKey.Level };
        settings.Roles.Clear();
        settings.Roles.Add(UnitRole.Healer);
        return settings;
    }

    static UnitViewSettings SomeFilters()
    {
        var settings = new UnitViewSettings();
        settings.Elements.Remove(UnitElement.Fire);
        settings.Elements.Remove(UnitElement.Dark);
        settings.Rarities.Remove(1);
        return settings;
    }

    IEnumerator Capture(string state, System.Action setState, params string[] sized)
    {
        // The screen has its own background, so a dark backdrop is enough.
        var background = "dark";
        m_Screen.ResetState();
        setState();
        for (var frame = 0; frame < 5; frame++)
            simulate.FrameUpdate();
        yield return new WaitForEndOfFrame();
        var log = $"[UI check] {state}:";
        foreach (var name in sized)
        {
            var element = rootVisualElement.Q(name);
            Assert.That(element, Is.Not.Null, name);
            Assert.That(element.layout.width > 0 && element.layout.height > 0, $"{name} has no size");
            log += $" {name} {element.layout.width:0}x{element.layout.height:0}";
        }
        Debug.Log(log);
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        var width = Mathf.Min(1024, shot.width);
        var height = shot.height * width / shot.width;
        var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(shot, target);
        RenderTexture.active = target;
        var small = new Texture2D(width, height, TextureFormat.RGB24, false);
        small.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(target);
        Directory.CreateDirectory("Temp/UIStates");
        File.WriteAllBytes($"Temp/UIStates/{state}-{background}.png", small.EncodeToPNG());
        Object.Destroy(shot);
        Object.Destroy(small);
    }
}
