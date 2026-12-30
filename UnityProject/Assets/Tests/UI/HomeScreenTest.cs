using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.UIElements.TestFramework;
using Object = UnityEngine.Object;

/// <summary>
/// The home screen (Launcher scene UI) with simulated taps and stepped panel time: every catalog scene has a working
/// button, the five tabs slide (also with fast taps and a change of mind mid-slide), hidden pages can't be clicked,
/// the tab is remembered, the character talks, missions and gifts pay out, and the layout fits a portrait phone.
/// </summary>
public class HomeScreenTest : RuntimeUITestFixture
{
    const string CaptureFolder = "Temp/UIStates";

    Camera m_Camera;
    readonly List<GameObject> m_Objects = new List<GameObject>();
    readonly List<string> m_Opened = new List<string>();
    LauncherController m_Home;
    SceneCatalog m_Catalog;

    [SetUp]
    public void SetUpSession()
    {
        HomeSession.Reset();
        m_Opened.Clear();
        LauncherController.OpenOverride = m_Opened.Add;
    }

    [TearDown]
    public void TearDownSession()
    {
        LauncherController.OpenOverride = null;
        HomeSession.Reset();
        foreach (var go in m_Objects)
            if (go)
                Object.Destroy(go);
        m_Objects.Clear();
    }

    [UnityTest]
    public IEnumerator HomeScreen_TabsButtonsAndCharacter()
    {
        m_Camera = new GameObject("Background").AddComponent<Camera>();
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = Color.black;
        m_Objects.Add(m_Camera.gameObject);
        yield return Build(null);
        var home = m_Home;

        // 1. It opens on ホーム: only that page is shown, with the character on it.
        Assert.That(home.CurrentTab, Is.EqualTo(HomeTab.Home));
        AssertOnlyPageShown(HomeTab.Home);
        Assert.That(home.Character.IsOnStage, Is.True);
        Assert.That(Q<Button>("tab-2").ClassListContains("is-selected"), Is.True);
        Step(600);
        Debug.Log($"[UI check] home: column scale {home.ColumnScale:0.00}, column {Q("home-column").worldBound}");
        yield return Capture("home-start");

        // 2. Every scene in the catalog has a button that opens it: on its tab, and always under メニュー.
        //    Each one is also in the build, so the button can load it.
        foreach (var entry in m_Catalog.Entries)
        {
            if (entry.tab != HomeTab.Menu && entry.tab != HomeTab.Home)
            {
                yield return GoToTab(entry.tab);
                var button = home.Page(entry.tab).Q<Button>("open-" + entry.sceneName);
                Assert.That(button, Is.Not.Null, $"{entry.sceneName} on its tab");
                simulate.Click(button);
                Step(16);
                Assert.That(m_Opened.LastOrDefault(), Is.EqualTo(entry.sceneName), $"{entry.sceneName} opens from its tab");
            }
            yield return GoToTab(HomeTab.Menu);
            var menuButton = home.Page(HomeTab.Menu).Q<Button>("menu-open-" + entry.sceneName);
            Assert.That(menuButton, Is.Not.Null, $"{entry.sceneName} in メニュー");
            simulate.Click(menuButton);
            Step(16);
            Assert.That(m_Opened.LastOrDefault(), Is.EqualTo(entry.sceneName), $"{entry.sceneName} opens from メニュー");
#if UNITY_EDITOR
            Assert.That(UnityEditor.EditorBuildSettings.scenes.Any(s => s.enabled && s.path.EndsWith("/" + entry.sceneName + ".unity")), Is.True, $"{entry.sceneName} is in the build");
#endif
        }
        yield return GoToTab(HomeTab.Story);
        yield return Capture("home-story");
        yield return GoToTab(HomeTab.Effects);
        yield return Capture("home-effects");
        yield return GoToTab(HomeTab.Menu);
        yield return Capture("home-menu");
        yield return GoToTab(HomeTab.Unit);
        yield return Capture("home-unit");

        // 3. A hidden page is display: none, so its buttons can't be reached.
        yield return GoToTab(HomeTab.Home);
        foreach (HomeTab tab in System.Enum.GetValues(typeof(HomeTab)))
            if (tab != HomeTab.Home)
                Assert.That(home.Page(tab).resolvedStyle.display, Is.EqualTo(DisplayStyle.None), $"{tab} hidden");
        var hidden = home.Page(HomeTab.Menu).Q<Button>("menu-open-UnitList");
        var picked = rootVisualElement.panel.Pick(hidden.worldBound.center);
        Assert.That(picked == hidden || (picked != null && hidden.Contains(picked)), Is.False, "a hidden button can't be hit");

        // 4. A slide moves both pages the same way; a tap mid-slide turns it around from where it is.
        simulate.Click(Q<Button>("tab-4"));
        Step(16);
        Step(LauncherController.SlideMs / 2);
        var homeAt = home.PagePosition(HomeTab.Home);
        var menuAt = home.PagePosition(HomeTab.Menu);
        Debug.Log($"[UI check] mid-slide: home {homeAt:0.00}, menu {menuAt:0.00}");
        Assert.That(homeAt, Is.InRange(-0.99f, -0.05f), "ホーム leaves to the left");
        Assert.That(menuAt, Is.InRange(0.05f, 0.99f), "メニュー comes in from the right");
        Assert.That(home.Page(HomeTab.Menu).resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        yield return Capture("home-sliding");
        simulate.Click(Q<Button>("tab-2"));
        Step(16);
        Assert.That(Mathf.Abs(home.PagePosition(HomeTab.Home) - homeAt), Is.LessThan(0.15f), "turns from where it was, no jump");
        Step(LauncherController.SlideMs + 50);
        AssertOnlyPageShown(HomeTab.Home);
        Assert.That(home.PagePosition(HomeTab.Home), Is.EqualTo(0f));

        // Fast taps on every tab: it ends on the last one, with nothing left half-way.
        for (var i = 0; i < 5; i++)
        {
            simulate.Click(Q<Button>("tab-" + i));
            Step(40);
        }
        Step(LauncherController.SlideMs + 50);
        Assert.That(home.CurrentTab, Is.EqualTo(HomeTab.Menu));
        AssertOnlyPageShown(HomeTab.Menu);
        Assert.That(home.IsSliding, Is.False);
        var indicator = Q("tab-indicator").worldBound.center.x;
        Assert.That(Mathf.Abs(indicator - Q("tab-4").worldBound.center.x), Is.LessThan(3f), "the highlight is under the selected tab");

        // 5. The tab is remembered: a new home screen (back from a scene) opens on it.
        yield return GoToTab(HomeTab.Effects);
        yield return Build(null);
        home = m_Home;
        Assert.That(home.CurrentTab, Is.EqualTo(HomeTab.Effects), "back on the tab that was open");
        AssertOnlyPageShown(HomeTab.Effects);
        yield return GoToTab(HomeTab.Home);

        // 6. Tapping the character: a line in a bubble, with a motion; three taps complete a mission.
        // (The catalog check above opened every scene, which would complete the "open" missions: start them over.)
        HomeSession.OpenedScenes.Clear();
        simulate.Click(home.Character.Slot.worldBound.center);
        Step(16);
        Assert.That(home.IsBubbleShown, Is.True);
        Assert.That(home.BubbleText, Does.Contain("おかえりなさい"));
        Assert.That(home.Character.CurrentAction, Is.EqualTo(AdvAction.Hop));
        Step(16);
        Step(16);
        Step(300);
        yield return Capture("home-talk");
        Step(LauncherController.BubbleMs);
        Assert.That(home.IsBubbleShown, Is.False, "the bubble goes away by itself");
        simulate.Click(home.Character.Slot.worldBound.center);
        Step(16);
        simulate.Click(home.Character.Slot.worldBound.center);
        Step(16);
        Assert.That(HomeSession.CharacterTaps, Is.EqualTo(3));
        Assert.That(Q<Label>("home-missions-badge").text, Is.EqualTo("1"), "one mission is ready");

        // 7. ミッション: the finished one pays out once; the others aren't ready.
        OpenSheet("home-missions");
        Assert.That(home.IsSheetOpen, Is.True);
        yield return Capture("home-missions");
        var claimTalk = Q<Button>("claim-talk");
        Assert.That(claimTalk.enabledSelf, Is.True);
        Assert.That(Q<Button>("claim-story").enabledSelf, Is.False, "not opened yet");
        simulate.Click(claimTalk);
        Step(16);
        Step(700);
        Assert.That(HomeSession.Gems, Is.EqualTo(HomeSession.StartGems + LauncherController.MissionReward));
        Assert.That(Q<Label>("gem-count").text, Is.EqualTo((HomeSession.StartGems + LauncherController.MissionReward).ToString("N0")), "the top bar counted up");
        Assert.That(claimTalk.enabledSelf, Is.False, "only once");
        Assert.That(Q<Label>("home-missions-badge").ClassListContains("home-badge--none"), Is.True);
        simulate.Click(Q<Button>("home-sheet-close"));
        Step(16);
        Assert.That(home.IsSheetOpen, Is.False);

        // Opening a scene completes its mission.
        simulate.Click(Q<Button>("home-banner"));
        Step(16);
        Assert.That(m_Opened.LastOrDefault(), Is.EqualTo("Adventure"), "the event banner opens the adventure");
        OpenSheet("home-missions");
        Assert.That(Q<Button>("claim-adventure").enabledSelf, Is.True);
        simulate.Click(Q<Button>("home-sheet-close"));
        Step(16);

        // 8. プレゼント pays coins and gems; お知らせ clears its badge once read.
        OpenSheet("home-gifts");
        simulate.Click(Q<Button>("claim-login"));
        Step(16);
        Step(700);
        Assert.That(HomeSession.Coins, Is.EqualTo(HomeSession.StartCoins + 1000));
        Assert.That(Q<Label>("home-gifts-badge").text, Is.EqualTo("1"));
        simulate.Click(Q<Button>("home-sheet-close"));
        Step(16);
        Assert.That(Q<Label>("home-notice-badge").ClassListContains("home-badge--none"), Is.False);
        OpenSheet("home-notice");
        Assert.That(Q<Label>("home-notice-badge").ClassListContains("home-badge--none"), Is.True);
        simulate.Click(Q<Button>("home-sheet-close"));
        Step(16);

        // The big buttons: ストーリー switches tab, 編成 opens the unit list.
        simulate.Click(Q<Button>("home-go-team"));
        Step(16);
        Assert.That(m_Opened.LastOrDefault(), Is.EqualTo("UnitList"));
        simulate.Click(Q<Button>("home-go-story"));
        Step(LauncherController.SlideMs + 50);
        Assert.That(home.CurrentTab, Is.EqualTo(HomeTab.Story));

        // 9. メニュー: the reset puts the dummy data back.
        yield return GoToTab(HomeTab.Menu);
        simulate.Click(Q<Button>("menu-reset"));
        Step(16);
        Assert.That(HomeSession.Gems, Is.EqualTo(HomeSession.StartGems));
        Assert.That(Q<Label>("gem-count").text, Is.EqualTo(HomeSession.StartGems.ToString("N0")));
        Assert.That(home.CurrentTab, Is.EqualTo(HomeTab.Menu), "and stays on the tab");
        // The tap effect switch turns it off and on again, and its label follows.
        var tapSwitch = Q<Button>("menu-tap-effect");
        Assert.That(TapEffectOverlay.Enabled, Is.True);
        Assert.That(tapSwitch.text, Does.EndWith("ON"));
        simulate.Click(tapSwitch);
        Step(16);
        Assert.That(TapEffectOverlay.Enabled, Is.False);
        Assert.That(tapSwitch.text, Does.EndWith("OFF"));
        simulate.Click(tapSwitch);
        Step(16);
        Assert.That(TapEffectOverlay.Enabled, Is.True);

        // 10. A portrait phone (1080x1920, drawn into a texture): the column fills the whole width.
        var texture = new RenderTexture(1080, 1920, 0);
        yield return Build(texture);
        Step(600);
        Debug.Log($"[UI check] portrait: column scale {m_Home.ColumnScale:0.00}, column {Q("home-column").worldBound}, tab bar {Q("home-tabbar").worldBound}");
        // The panel scales a texture target in its own way (here to about 923x1640 units); the column fills it.
        var screen = rootVisualElement.worldBound;
        Assert.That(screen.width / screen.height, Is.EqualTo(1080f / 1920f).Within(0.01f), "a portrait panel");
        Assert.That(m_Home.ColumnScale, Is.EqualTo(screen.width / LauncherController.LogicalWidth).Within(0.01f));
        Assert.That(Q("home-column").worldBound.width, Is.EqualTo(screen.width).Within(1f), "the column fills the width");
        Assert.That(Q("home-tabbar").worldBound.yMax, Is.EqualTo(screen.yMax).Within(1f), "the tab bar is at the bottom of the screen");
        yield return new WaitForEndOfFrame();
        yield return null;
        SaveTexture(texture, "home-portrait");
        yield return GoToTab(HomeTab.Home);
        Step(600);
        yield return null;
        SaveTexture(texture, "home-portrait-home");
        foreach (var tab in new[] { HomeTab.Unit, HomeTab.Menu })
        {
            yield return GoToTab(tab);
            yield return null;
            SaveTexture(texture, "home-portrait-" + tab.ToString().ToLowerInvariant());
        }
        texture.Release();
    }

    // A fresh home screen, as the Launcher scene builds it; into a texture when one is given.
    IEnumerator Build(RenderTexture target)
    {
        if (m_Home)
            Object.Destroy(m_Home.gameObject);
        var go = new GameObject("HomeUI");
        m_Objects.Add(go);
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        m_Home = go.AddComponent<LauncherController>();
#if UNITY_EDITOR
        var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
        if (target != null)
        {
            settings = Object.Instantiate(settings);
            settings.targetTexture = target;
        }
        panel.panelSettings = settings;
        panel.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Launcher/Launcher.uxml");
        m_Catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
        m_Home.Catalog = m_Catalog;
        var scenario = UnityEditor.AssetDatabase.LoadAssetAtPath<AdvScenario>("Assets/Data/Adventure/Episode1.asset");
        m_Home.SetHomeArt(UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Data/Adventure/Art/bg_rooftop.png"), scenario.Character("ミナ"));
#endif
        go.SetActive(true);
        yield return null;
        SetPanelRenderer(panel);
        simulate.timePerSimulatedFrameMs = 0;
        Step(16);
        Step(16);
    }

    IEnumerator GoToTab(HomeTab tab)
    {
        if (m_Home.CurrentTab != tab)
            simulate.Click(Q<Button>("tab-" + (int)tab));
        Step(16);
        Step(LauncherController.SlideMs + 50);
        Step(16);
        Assert.That(m_Home.CurrentTab, Is.EqualTo(tab));
        yield return null;
    }

    // Opens a sheet and waits for it to slide up (the transition starts a couple of updates after the class change).
    void OpenSheet(string button)
    {
        simulate.Click(Q<Button>(button));
        Step(16);
        Step(16);
        Step(16);
        Step(400);
        Step(16);
    }

    void AssertOnlyPageShown(HomeTab shown)
    {
        foreach (HomeTab tab in System.Enum.GetValues(typeof(HomeTab)))
            Assert.That(m_Home.Page(tab).resolvedStyle.display, Is.EqualTo(tab == shown ? DisplayStyle.Flex : DisplayStyle.None), $"{tab} display");
    }

    VisualElement Q(string name) => rootVisualElement.Q(name);
    T Q<T>(string name) where T : VisualElement => rootVisualElement.Q<T>(name);

    void Step(long ms)
    {
        simulate.timePerSimulatedFrameMs = ms;
        simulate.FrameUpdate();
        simulate.timePerSimulatedFrameMs = 0;
    }

    IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save(CaptureFolder, name);
    }

    static void SaveTexture(RenderTexture texture, string name)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = texture;
        var image = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;
        System.IO.Directory.CreateDirectory(CaptureFolder);
        System.IO.File.WriteAllBytes($"{CaptureFolder}/{name}.png", image.EncodeToPNG());
        Object.Destroy(image);
    }
}
