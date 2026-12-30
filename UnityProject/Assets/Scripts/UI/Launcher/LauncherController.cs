using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// What the home screen remembers while the game runs (memory only; reset when Play starts): the tab you left,
/// the dummy currencies, and which missions, gifts and notices are done.
/// </summary>
public static class HomeSession
{
    public const int StartGems = 1250;
    public const int StartCoins = 34800;

    public static HomeTab LastTab = HomeTab.Home;
    public static int Gems = StartGems;
    public static int Coins = StartCoins;
    public static int CharacterTaps;
    public static bool NoticesRead;
    public static readonly HashSet<string> OpenedScenes = new HashSet<string>();
    public static readonly HashSet<string> Claimed = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        LastTab = HomeTab.Home;
        Gems = StartGems;
        Coins = StartCoins;
        CharacterTaps = 0;
        NoticesRead = false;
        OpenedScenes.Clear();
        Claimed.Clear();
    }
}

/// <summary>
/// The home screen of a mobile game, in the Launcher scene: a top bar (name, level, currencies), five pages and a tab
/// bar at the bottom. ホーム has the character (tap her), an event banner, お知らせ / ミッション / プレゼント and two big
/// buttons; ユニット, ストーリー and 演出 list the catalog's scenes of that tab; メニュー has settings and every scene.
/// The column is phone-shaped: the whole screen in portrait, 9:16 of the height in the middle of a landscape screen.
/// Pages slide in the direction of the tab; a tap during a slide turns it from where it is.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class LauncherController : MonoBehaviour
{
    public const long SlideMs = 280;
    public const long IndicatorMs = 260;
    public const long BubbleMs = 2600;
    public const float PhoneAspect = 9f / 16f;
    /// <summary>The column is laid out this wide and scaled to the screen, like a phone's logical width.</summary>
    public const float LogicalWidth = 540f;
    public const int MissionReward = 50;

    [SerializeField] SceneCatalog catalog;
    [SerializeField] AudioSource clickSound;
    [SerializeField] Sprite homeBackground;
    [SerializeField] AdvCharacter homeCharacter = new AdvCharacter();

    /// <summary>For tests: called instead of loading the scene.</summary>
    public static Action<string> OpenOverride;

    static readonly (string text, string expression, AdvAction action)[] Lines =
    {
        ("おかえりなさい！　今日はどこから見る？", "smile", AdvAction.Hop),
        ("ストーリーの続き、気になるなあ。", "normal", AdvAction.Nod),
        ("わっ、びっくりした！", "surprised", AdvAction.Surprise),
        ("もう、つつかないでってば！", "angry", AdvAction.Tremble),
        ("……ちょっと休憩しない？", "sad", AdvAction.Droop),
        ("新しい演出、もう見た？", "smile", AdvAction.Spin),
    };

    static readonly (string title, string text)[] Notices =
    {
        ("ホーム画面ができました", "下のタブで 5 つの画面を切り替えられます。検証シーンはそれぞれのタブから開けます。"),
        ("イベント「流星群の夜」開催中", "アドベンチャーの第1話を読んでみましょう。"),
        ("メンテナンスのおしらせ", "これはダミーのお知らせです。"),
    };

    static readonly (string id, string title, string scene, int goal)[] Missions =
    {
        ("talk", "ホームでミナに 3 回話しかける", "", 3),
        ("story", "ストーリーマップを開く", "StoryMap", 1),
        ("adventure", "アドベンチャーを開く", "Adventure", 1),
    };

    static readonly (string id, string title, bool gems, int amount)[] Gifts =
    {
        ("login", "ログインボーナス　コイン×1,000", false, 1000),
        ("sorry", "おわびの品　ジェム×100", true, 100),
    };

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    readonly List<VisualElement> m_Pages = new List<VisualElement>();
    readonly List<Button> m_Tabs = new List<Button>();
    readonly List<(Button button, Action action)> m_Wired = new List<(Button, Action)>();
    float[] m_Pos = new float[5], m_From = new float[5], m_To = new float[5], m_Elapsed = new float[5];
    float m_IndicatorX, m_IndicatorFrom, m_IndicatorTo, m_IndicatorElapsed = IndicatorMs;
    IVisualElementScheduledItem m_Tick;
    IVisualElementScheduledItem m_BubbleHide;
    IVisualElementScheduledItem m_GemCount, m_CoinCount;
    VisualElement m_Column;
    VisualElement m_TabBar;
    VisualElement m_Indicator;
    Label m_Bubble;
    Label m_Gems, m_Coins;
    VisualElement m_Sheet;
    int m_LineIndex;

    public VisualElement Root { get; private set; }
    public SceneCatalog Catalog
    {
        get => catalog;
        set => catalog = value;
    }
    public HomeTab CurrentTab { get; private set; } = HomeTab.Home;
    public AdvCharacterView Character { get; private set; }
    public VisualElement Page(HomeTab tab) => m_Pages[(int)tab];
    public float PagePosition(HomeTab tab) => m_Pos[(int)tab];
    public bool IsSliding { get; private set; }
    public string SheetKind { get; private set; } = "";
    public bool IsSheetOpen => m_Sheet != null && m_Sheet.ClassListContains("home-sheet--open");
    public string BubbleText => m_Bubble?.text;
    /// <summary>True from a tap on the character until the bubble goes away (it fades in from the next update).</summary>
    public bool IsBubbleShown { get; private set; }

    /// <summary>For tests: the art the home page shows, set before the UI is built.</summary>
    public void SetHomeArt(Sprite background, AdvCharacter character)
    {
        homeBackground = background;
        homeCharacter = character;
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
        Detach();
    }

    void Detach()
    {
        m_Tick?.Pause();
        m_BubbleHide?.Pause();
        m_GemCount?.Pause();
        m_CoinCount?.Pause();
        Character?.Dispose();
        Character = null;
        foreach (var (button, action) in m_Wired)
            button.clicked -= action;
        m_Wired.Clear();
        m_Pages.Clear();
        m_Tabs.Clear();
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion)
            return;
        m_UIVersion = version;
        Detach();
        Root = root;
        m_Column = root.Q("home-column");
        m_TabBar = root.Q("home-tabbar");
        m_Indicator = root.Q("tab-indicator");
        m_Bubble = root.Q<Label>("home-bubble");
        m_Gems = root.Q<Label>("gem-count");
        m_Coins = root.Q<Label>("coin-count");
        m_Sheet = root.Q("home-sheet");
        root.RegisterCallback<GeometryChangedEvent>(_ => FitColumn());
        m_TabBar.RegisterCallback<GeometryChangedEvent>(_ => PlaceIndicator(true));
        if (homeBackground != null)
            root.Q("home-backdrop").style.backgroundImage = new StyleBackground(homeBackground);

        for (var i = 0; i < 5; i++)
        {
            m_Pages.Add(root.Q("page-" + i));
            // Phone-like: the pages scroll by drag without a scroll bar.
            if (m_Pages[i] is ScrollView scroll)
            {
                scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            }
            var tab = (HomeTab)i;
            var button = root.Q<Button>("tab-" + i);
            m_Tabs.Add(button);
            Wire(button, () => SelectTab(tab));
        }
        BuildScenePage(HomeTab.Unit, "ユニット", "一覧と編成。カードの並び替え・絞り込みや、ドラッグで編成を組む画面です。", "");
        BuildScenePage(HomeTab.Story, "ストーリー", "マップを進むストーリーと、キャラが動くアドベンチャー。", "launcher-entry--story");
        BuildScenePage(HomeTab.Effects, "演出", "UI Toolkit のアニメーション・エフェクト・URP の機能を試すシーン。", "launcher-entry--effects");
        BuildMenuPage();
        BuildHomePage(root.Q("page-2"));
        Wire(root.Q<Button>("home-sheet-close"), CloseSheet);
        root.Q("home-sheet-backdrop").RegisterCallback<ClickEvent>(_ => CloseSheet());

        m_Tick = root.schedule.Execute(timer => Tick(timer.deltaTime)).Every(16);
        RefreshCurrencies(false);
        RefreshBadges();
        // Back from a scene: the tab that was open when it was opened.
        ShowTab(HomeSession.LastTab);
        FitColumn();
    }

    // ---- Tabs and pages ----

    /// <summary>Slides to a tab. A tap during a slide turns it from where the pages are now.</summary>
    public void SelectTab(HomeTab tab)
    {
        var target = (int)tab;
        var previous = (int)CurrentTab;
        if (target == previous && !IsSliding)
            return;
        CurrentTab = tab;
        HomeSession.LastTab = tab;
        for (var k = 0; k < m_Pages.Count; k++)
        {
            var desired = k < target ? -1f : k > target ? 1f : 0f;
            var visible = Mathf.Abs(m_Pos[k]) < 0.999f;
            if (!visible)
                // Off screen: wait on the side the slide comes from (or goes to).
                m_Pos[k] = k == target ? (target > previous ? 1f : -1f) : desired;
            m_From[k] = m_Pos[k];
            m_To[k] = desired;
            m_Elapsed[k] = 0f;
        }
        IsSliding = true;
        RefreshTabs();
        PlaceIndicator(false);
        ApplyPages();
    }

    // At once, no slide (on load).
    void ShowTab(HomeTab tab)
    {
        CurrentTab = tab;
        for (var k = 0; k < m_Pages.Count; k++)
        {
            m_Pos[k] = m_From[k] = m_To[k] = k < (int)tab ? -1f : k > (int)tab ? 1f : 0f;
            m_Elapsed[k] = SlideMs;
        }
        IsSliding = false;
        RefreshTabs();
        PlaceIndicator(true);
        ApplyPages();
    }

    void RefreshTabs()
    {
        for (var i = 0; i < m_Tabs.Count; i++)
            m_Tabs[i].EnableInClassList("is-selected", i == (int)CurrentTab);
    }

    void Tick(long deltaMs)
    {
        if (deltaMs <= 0)
            return;
        var dt = (float)deltaMs;
        if (IsSliding)
        {
            var done = true;
            for (var k = 0; k < m_Pages.Count; k++)
            {
                m_Elapsed[k] = Mathf.Min(SlideMs, m_Elapsed[k] + dt);
                var t = m_Elapsed[k] / SlideMs;
                m_Pos[k] = Mathf.Lerp(m_From[k], m_To[k], 1f - (1f - t) * (1f - t) * (1f - t));
                done &= t >= 1f;
            }
            IsSliding = !done;
            ApplyPages();
        }
        if (m_IndicatorElapsed < IndicatorMs)
        {
            m_IndicatorElapsed = Mathf.Min(IndicatorMs, m_IndicatorElapsed + dt);
            var t = m_IndicatorElapsed / IndicatorMs;
            m_IndicatorX = Mathf.Lerp(m_IndicatorFrom, m_IndicatorTo, 1f - (1f - t) * (1f - t) * (1f - t));
            m_Indicator.style.translate = new Translate(m_IndicatorX, 0f);
        }
    }

    void ApplyPages()
    {
        var width = m_Column.contentRect.width;
        for (var k = 0; k < m_Pages.Count; k++)
        {
            var visible = Mathf.Abs(m_Pos[k]) < 0.999f;
            // A page off screen is display: none, so its buttons can't be reached.
            m_Pages[k].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            m_Pages[k].style.translate = new Translate(m_Pos[k] * width, 0f);
        }
    }

    void PlaceIndicator(bool atOnce)
    {
        if (m_Tabs.Count == 0)
            return;
        var tab = m_Tabs[(int)CurrentTab];
        var width = tab.layout.width;
        if (width <= 0f)
            return;
        m_Indicator.style.width = width - 8f;
        m_IndicatorFrom = m_IndicatorX;
        // The translate is from where the indicator sits without it (its layout ignores the translate).
        m_IndicatorTo = tab.layout.x + 4f - m_Indicator.layout.x;
        m_IndicatorElapsed = atOnce ? IndicatorMs : 0f;
        if (atOnce)
        {
            m_IndicatorX = m_IndicatorTo;
            m_Indicator.style.translate = new Translate(m_IndicatorX, 0f);
        }
    }

    /// <summary>How much the column is scaled up from its logical size.</summary>
    public float ColumnScale { get; private set; } = 1f;

    // The whole screen in portrait; 9:16 of the height in landscape. The column is laid out at LogicalWidth and
    // scaled to that width (from its top centre), so a portrait phone and a landscape window show the same layout
    // with text the same size relative to the column.
    void FitColumn()
    {
        var size = Root.contentRect.size;
        if (size.x <= 0f || size.y <= 0f)
            return;
        var width = Mathf.Min(size.x, size.y * PhoneAspect);
        ColumnScale = width / LogicalWidth;
        m_Column.style.width = LogicalWidth;
        m_Column.style.height = size.y / ColumnScale;
        m_Column.style.scale = new Scale(new Vector2(ColumnScale, ColumnScale));
        m_Column.schedule.Execute(() =>
        {
            ApplyPages();
            PlaceIndicator(true);
        });
    }

    // ---- Pages ----

    void BuildScenePage(HomeTab tab, string title, string lead, string cardClass)
    {
        var content = (ScrollView)Page(tab);
        content.Clear();
        AddTitle(content, title, lead);
        if (!catalog)
            return;
        foreach (var entry in catalog.Entries)
            if (entry.tab == tab)
                content.Add(SceneCard(entry, "open-", cardClass));
    }

    void BuildMenuPage()
    {
        var content = (ScrollView)Page(HomeTab.Menu);
        content.Clear();
        AddTitle(content, "メニュー", "設定と、すべての画面の一覧。");
        AddSection(content, "設定");
        var overlay = new Button { name = "menu-debug-overlay" };
        overlay.AddToClassList("home-setting");
        void RefreshOverlay() => overlay.text = $"デバッグ表示（F3）　{(DebugStatsOverlay.Instance != null && DebugStatsOverlay.Instance.Visible ? "ON" : "OFF")}";
        Wire(overlay, () =>
        {
            var instance = DebugStatsOverlay.Instance;
            if (instance != null)
                instance.SetVisible(!instance.Visible);
            RefreshOverlay();
        });
        content.Add(overlay);
        RefreshOverlay();
        var tap = new Button { name = "menu-tap-effect" };
        tap.AddToClassList("home-setting");
        void RefreshTap() => tap.text = $"タップエフェクト　{(TapEffectOverlay.Enabled ? "ON" : "OFF")}";
        Wire(tap, () =>
        {
            TapEffectOverlay.Enabled = !TapEffectOverlay.Enabled;
            RefreshTap();
        });
        content.Add(tap);
        RefreshTap();
        var reset = new Button { name = "menu-reset", text = "ホームのデータを初期化（ジェム・コイン・ミッション）" };
        reset.AddToClassList("home-setting");
        Wire(reset, () =>
        {
            var tab = CurrentTab;
            HomeSession.Reset();
            HomeSession.LastTab = tab;
            RefreshCurrencies(false);
            RefreshBadges();
        });
        content.Add(reset);
        AddSection(content, "すべての画面");
        if (catalog)
            foreach (var entry in catalog.Entries)
                content.Add(SceneCard(entry, "menu-open-", "launcher-entry--compact"));
        var version = new Label($"Unity {Application.unityVersion}　·　UI Toolkit");
        version.AddToClassList("home-version");
        content.Add(version);
    }

    void BuildHomePage(VisualElement page)
    {
        var stage = page.Q("home-stage");
        Character = new AdvCharacterView(stage, page) { HeightShare = 0.86f };
        if (homeCharacter != null && homeCharacter.expressions.Count > 0)
            Character.Enter(homeCharacter, homeCharacter.DefaultExpression, AdvStagePosition.Center);
        Character.Slot.RegisterCallback<ClickEvent>(_ => TalkToCharacter());

        Wire(page.Q<Button>("home-banner"), () => Open("Adventure"));
        Wire(page.Q<Button>("home-go-story"), () => SelectTab(HomeTab.Story));
        Wire(page.Q<Button>("home-go-team"), () => Open("UnitList"));
        Wire(page.Q<Button>("home-notice"), () => OpenSheet("notice"));
        Wire(page.Q<Button>("home-missions"), () => OpenSheet("missions"));
        Wire(page.Q<Button>("home-gifts"), () => OpenSheet("gifts"));
    }

    /// <summary>A tap on the character: the next line in a bubble, with an expression and a motion.</summary>
    public void TalkToCharacter()
    {
        if (Character == null || !Character.IsOnStage)
            return;
        var (text, expression, action) = Lines[m_LineIndex % Lines.Length];
        m_LineIndex++;
        HomeSession.CharacterTaps++;
        Character.SetExpression(expression);
        Character.Play(action);
        m_Bubble.text = text;
        IsBubbleShown = true;
        UiMotion.PlayFrom(m_Bubble, "home-bubble--hidden");
        m_BubbleHide?.Pause();
        m_BubbleHide = m_Bubble.schedule.Execute(() =>
        {
            m_Bubble.AddToClassList("home-bubble--hidden");
            IsBubbleShown = false;
            Character?.SetExpression(homeCharacter.DefaultExpression);
        }).StartingIn(BubbleMs);
        RefreshBadges();
    }

    VisualElement SceneCard(SceneCatalog.Entry entry, string prefix, string cardClass)
    {
        var sceneName = entry.sceneName;
        var button = new Button { name = prefix + sceneName };
        button.AddToClassList("launcher-entry");
        if (!string.IsNullOrEmpty(cardClass))
            button.AddToClassList(cardClass);
        var title = new Label(entry.title);
        title.AddToClassList("launcher-entry__title");
        button.Add(title);
        if (prefix == "open-")
        {
            var description = new Label(entry.description);
            description.AddToClassList("launcher-entry__description");
            button.Add(description);
        }
        Wire(button, () => Open(sceneName));
        return button;
    }

    static void AddTitle(VisualElement content, string title, string lead)
    {
        var heading = new Label(title);
        heading.AddToClassList("home-page__title");
        content.Add(heading);
        var text = new Label(lead);
        text.AddToClassList("home-page__lead");
        content.Add(text);
    }

    static void AddSection(VisualElement content, string text)
    {
        var label = new Label(text);
        label.AddToClassList("home-section");
        content.Add(label);
    }

    public void Open(string sceneName)
    {
        if (clickSound) clickSound.Play();
        HomeSession.OpenedScenes.Add(sceneName);
        HomeSession.LastTab = CurrentTab;
        if (OpenOverride != null)
            OpenOverride(sceneName);
        else
            SceneNavigator.Open(sceneName);
        RefreshBadges();
    }

    // ---- お知らせ / ミッション / プレゼント ----

    public void OpenSheet(string kind)
    {
        SheetKind = kind;
        var list = Root.Q<ScrollView>("home-sheet-list");
        list.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        list.Clear();
        var title = Root.Q<Label>("home-sheet-title");
        switch (kind)
        {
            case "notice":
                title.text = "お知らせ";
                foreach (var (heading, text) in Notices)
                    list.Add(Item(heading, text, null));
                HomeSession.NoticesRead = true;
                break;
            case "missions":
                title.text = "ミッション";
                foreach (var mission in Missions)
                {
                    var progress = Mathf.Min(mission.goal, MissionProgress(mission.id, mission.scene));
                    var item = Item(mission.title, $"{progress} / {mission.goal}　報酬：ジェム×{MissionReward}", ClaimButton("claim-" + mission.id, progress >= mission.goal, () => AddGems(MissionReward)));
                    var bar = new VisualElement();
                    bar.AddToClassList("home-progress");
                    var fill = new VisualElement();
                    fill.AddToClassList("home-progress__fill");
                    fill.style.width = Length.Percent(100f * progress / mission.goal);
                    bar.Add(fill);
                    item.Q(className: "home-sheet__item-body").Add(bar);
                    list.Add(item);
                }
                break;
            case "gifts":
                title.text = "プレゼント";
                foreach (var gift in Gifts)
                {
                    var g = gift;
                    list.Add(Item(g.title, "受け取り期限：なし", ClaimButton("claim-" + g.id, true, () =>
                    {
                        if (g.gems)
                            AddGems(g.amount);
                        else
                            AddCoins(g.amount);
                    })));
                }
                break;
        }
        m_Sheet.AddToClassList("home-sheet--open");
        UiMotion.PlayFrom(m_Sheet, "home-sheet--enter");
        RefreshBadges();
    }

    public void CloseSheet()
    {
        m_Sheet.RemoveFromClassList("home-sheet--open");
        SheetKind = "";
    }

    static int MissionProgress(string id, string scene) =>
        id == "talk" ? HomeSession.CharacterTaps : HomeSession.OpenedScenes.Contains(scene) ? 1 : 0;

    VisualElement Item(string heading, string text, Button action)
    {
        var item = new VisualElement();
        item.AddToClassList("home-sheet__item");
        var body = new VisualElement();
        body.AddToClassList("home-sheet__item-body");
        var title = new Label(heading);
        title.AddToClassList("home-sheet__item-title");
        var detail = new Label(text);
        detail.AddToClassList("home-sheet__item-text");
        body.Add(title);
        body.Add(detail);
        item.Add(body);
        if (action != null)
            item.Add(action);
        return item;
    }

    // 受け取る: once only (remembered for the session), and only when it is ready.
    Button ClaimButton(string id, bool ready, Action reward)
    {
        var claimed = HomeSession.Claimed.Contains(id);
        var button = new Button { name = id, text = claimed ? "受け取り済み" : ready ? "受け取る" : "未達成" };
        button.AddToClassList("home-claim");
        button.SetEnabled(ready && !claimed);
        Wire(button, () =>
        {
            if (HomeSession.Claimed.Contains(id))
                return;
            HomeSession.Claimed.Add(id);
            reward();
            button.text = "受け取り済み";
            button.SetEnabled(false);
            RefreshBadges();
        });
        return button;
    }

    void AddGems(int amount)
    {
        HomeSession.Gems += amount;
        RefreshCurrencies(true);
    }

    void AddCoins(int amount)
    {
        HomeSession.Coins += amount;
        RefreshCurrencies(true);
    }

    void RefreshCurrencies(bool countUp)
    {
        if (countUp)
        {
            m_GemCount?.Pause();
            m_CoinCount?.Pause();
            m_GemCount = UiMotion.CountUp(m_Gems, ParseCount(m_Gems.text), HomeSession.Gems, 600);
            m_CoinCount = UiMotion.CountUp(m_Coins, ParseCount(m_Coins.text), HomeSession.Coins, 600);
            return;
        }
        m_Gems.text = HomeSession.Gems.ToString("N0");
        m_Coins.text = HomeSession.Coins.ToString("N0");
    }

    static int ParseCount(string text) => int.TryParse(text.Replace(",", ""), out var value) ? value : 0;

    // The red numbers on お知らせ / ミッション / プレゼント: what is waiting there.
    void RefreshBadges()
    {
        if (Root == null)
            return;
        var missions = 0;
        foreach (var m in Missions)
            if (MissionProgress(m.id, m.scene) >= m.goal && !HomeSession.Claimed.Contains("claim-" + m.id))
                missions++;
        var gifts = 0;
        foreach (var g in Gifts)
            if (!HomeSession.Claimed.Contains("claim-" + g.id))
                gifts++;
        SetBadge("home-notice-badge", HomeSession.NoticesRead ? 0 : Notices.Length);
        SetBadge("home-missions-badge", missions);
        SetBadge("home-gifts-badge", gifts);
    }

    void SetBadge(string name, int count)
    {
        var badge = Root.Q<Label>(name);
        badge.text = count.ToString();
        badge.EnableInClassList("home-badge--none", count == 0);
    }

    void Wire(Button button, Action action)
    {
        button.clicked += action;
        m_Wired.Add((button, action));
    }
}
