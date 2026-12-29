using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;


/// <summary>The unit list screen: filter and sort bar, the list, and a detail pane.</summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class UnitListScreenController : MonoBehaviour, IUnitRosterTarget
{
    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("rowTemplate")] VisualTreeAsset cardTemplate;
    [SerializeField] AudioSource selectSound;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;

    readonly List<UnitData> m_AllUnits = new List<UnitData>();
    readonly List<(Button button, Action action)> m_Wired = new List<(Button, Action)>();
    readonly List<IVisualElementScheduledItem> m_Motions = new List<IVisualElementScheduledItem>();
    readonly Dictionary<Label, int> m_StatValues = new Dictionary<Label, int>();
    IVisualElementScheduledItem m_ShineLoop;
    bool m_RowIntroPending;

    public const long RowStaggerMs = 35; // per step of the diagonal wave across the card grid
    public const long CountUpMs = 450;
    public const long ShineIntervalMs = 2600;

    public VisualElement Root { get; private set; }
    public UnitGridPresenter List { get; private set; }
    /// <summary>The sort and filter in use. Change it through SetViewSettings or the window.</summary>
    public UnitViewSettings ViewSettings { get; } = new UnitViewSettings();
    public UnitSortKey SortKey => ViewSettings.SortKey;
    public UnitViewDialog ViewDialog { get; private set; }
    public UnitData Selected => List?.Selected;
    public Formation Formation { get; private set; }
    public FormationBar FormationBar { get; private set; }

    /// <summary>UnitCard.uxml: one card of the grid.</summary>
    public VisualTreeAsset CardTemplate
    {
        get => cardTemplate;
        set => cardTemplate = value;
    }

    void Awake()
    {
        Formation = new Formation(FormationBar.CostLimit, FindUnit);
        Formation.Changed += OnFormationChanged;
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDestroy()
    {
        if (m_PanelRenderer)
            m_PanelRenderer.UnregisterUIReloadCallback(OnUIReload);
        DetachList();
    }

    // Elements and handlers survive disable and re-enable; the tree is only rebuilt when the version changes.
    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion || !cardTemplate)
            return;
        m_UIVersion = version;

        DetachList();
        m_Wired.Clear();
        Root = root;
        FormationBar = new FormationBar(root, Formation, Track);
        List = new UnitGridPresenter(Root.Q<ListView>("unit-list"), cardTemplate, FormationBar.AttachToRow);
        List.SelectionChanged += OnSelectionChanged;

        ViewDialog = new UnitViewDialog(root, s => s.Apply(m_AllUnits).Count(), SetViewSettings, Track);
        root.Q("view-dialog-host").pickingMode = PickingMode.Ignore;
        Wire("open-sort", () => ViewDialog.Open(ViewSettings, UnitViewDialog.Page.Sort));
        Wire("open-filter", () => ViewDialog.Open(ViewSettings, UnitViewDialog.Page.Filter));
        Wire("toggle-order", ToggleOrder);

        m_RowIntroPending = true;
        m_ShineLoop = Root.schedule.Execute(RunShine).Every(ShineIntervalMs);
        ApplyView();
        ShowDetail(null, false);
        PlayScreenEnter();
    }

    void DetachList()
    {
        CancelMotions();
        FormationBar?.Detach();
        FormationBar = null;
        m_ShineLoop?.Pause();
        m_ShineLoop = null;
        foreach (var (button, action) in m_Wired)
            button.clicked -= action;
        m_Wired.Clear();
        if (List != null)
        {
            List.SelectionChanged -= OnSelectionChanged;
            List.Detach();
        }
        List = null;
    }

    public void SetUnits(IEnumerable<UnitData> units)
    {
        m_AllUnits.Clear();
        m_AllUnits.AddRange(units);
        ApplyView();
    }

    public void SetSort(UnitSortKey key)
    {
        var settings = ViewSettings.Clone();
        settings.SortKey = key;
        SetViewSettings(settings);
    }

    /// <summary>Applies a sort and filter (the window calls this on 決定).</summary>
    public void SetViewSettings(UnitViewSettings settings)
    {
        ViewSettings.CopyFrom(settings);
        ApplyView();
        List?.ScrollToIndex(0);
        PlayRowStagger();
    }

    /// <summary>The quick 降順/昇順 button next to 並び替え.</summary>
    public void ToggleOrder()
    {
        var settings = ViewSettings.Clone();
        settings.Descending = !settings.Descending;
        SetViewSettings(settings);
    }

    public bool SelectUnit(int unitId) => List != null && List.Select(unitId);

    public void ResetState()
    {
        ViewSettings.CopyFrom(new UnitViewSettings());
        ViewDialog?.Close();
        if (List == null)
            return;
        Formation.Clear();
        FormationBar?.Drag.CancelDrag();
        FormationBar?.HideToast();
        CancelMotions();
        Root.Q<RarityAura>("detail-aura")?.Stop();
        List.SetMarked(Array.Empty<int>());
        List.ClearSelection();
        ApplyView();
        List.ScrollToIndex(0);
    }

    void Wire(string buttonName, Action action)
    {
        var button = Root.Q<Button>(buttonName);
        if (button == null)
            return;
        button.clicked += action;
        m_Wired.Add((button, action));
    }

    void ApplyView()
    {
        if (List == null)
            return;

        List.SetItems(ViewSettings.Apply(m_AllUnits).ToList());

        Root.Q<Label>("count-label").text = $"表示 {List.Items.Count} / 所持 {m_AllUnits.Count}";
        UpdateToolbar();
        ShowDetail(List.Selected, false);

        if (m_RowIntroPending && List.Items.Count > 0)
        {
            m_RowIntroPending = false;
            PlayRowStagger();
        }
    }

    void UpdateToolbar()
    {
        var s = ViewSettings;
        Root.Q<Button>("open-sort").text = "並び替え：" + UnitViewSettings.SortLabel(s.SortKey);
        Root.Q<Button>("toggle-order").text = s.Descending ? "降順 ▼" : "昇順 ▲";
        Root.Q("open-filter").EnableInClassList("view-button--active", s.IsFiltered);
        var summary = Root.Q<Label>("filter-summary");
        summary.text = s.IsFiltered ? "絞り込み中：" + FilterSummary(s) : "絞り込みなし";
        summary.EnableInClassList("filter-summary--active", s.IsFiltered);
    }

    // Only the groups that hide something, e.g. "ヒーラー / 火・水 / SSR".
    static string FilterSummary(UnitViewSettings s)
    {
        var parts = new List<string>();
        if (s.Roles.Count < UnitViewSettings.AllRoles.Length)
            parts.Add(s.Roles.Count == 0 ? "ロールなし" : string.Join("・", UnitViewSettings.AllRoles.Where(s.Roles.Contains).Select(UnitLabels.Role)));
        if (s.Elements.Count < UnitViewSettings.AllElements.Length)
            parts.Add(s.Elements.Count == 0 ? "属性なし" : string.Join("・", UnitViewSettings.AllElements.Where(s.Elements.Contains).Select(UnitLabels.Element)));
        if (s.Rarities.Count < UnitViewSettings.AllRarities.Length)
            parts.Add(s.Rarities.Count == 0 ? "レア度なし" : string.Join("・", UnitViewSettings.AllRarities.Where(s.Rarities.Contains).Select(UnitLabels.Rarity)));
        return string.Join(" / ", parts);
    }

    void OnSelectionChanged(UnitData unit)
    {
        if (unit != null && selectSound) selectSound.Play();
        ShowDetail(unit, true);
    }

    void ShowDetail(UnitData unit, bool animate)
    {
        Root.Q("detail-empty").style.display = unit == null ? DisplayStyle.Flex : DisplayStyle.None;
        var content = Root.Q("detail-content");
        content.style.display = unit == null ? DisplayStyle.None : DisplayStyle.Flex;
        var aura = Root.Q<RarityAura>("detail-aura");
        if (unit == null)
        {
            aura?.Stop();
            return;
        }

        UnitRowBinder.ApplyIcon(Root.Q("detail-icon"), Root.Q<Label>("detail-icon-label"), unit);
        UnitRowBinder.ApplyRarity(Root.Q<Label>("detail-rarity"), unit.Rarity);
        aura?.Show(unit.Rarity);
        Root.Q<Label>("detail-name").text = unit.Name;
        Root.Q<Label>("detail-meta").text = $"{UnitLabels.Role(unit.Role)}  ·  {UnitLabels.Element(unit.Element)}属性  ·  No.{unit.Id:000}";
        SetStat("stat-level", unit.Level, "N0", animate);
        SetStat("stat-hp", unit.Hp, "N0", animate);
        SetStat("stat-attack", unit.Attack, "N0", animate);
        SetStat("stat-defense", unit.Defense, "N0", animate);
        SetStat("stat-cost", unit.Cost, "N0", animate);
        SetStat("stat-power", unit.Power, "N0", animate);
        Root.Q("detail-marked").style.display = List.IsMarked(unit.Id) ? DisplayStyle.Flex : DisplayStyle.None;

        if (!animate)
            return;
        Track(UiMotion.PlayFrom(content, "detail-content--enter"));
        Track(UiMotion.PlayFrom(Root.Q("detail-icon"), "unit-icon--pop"));
    }

    void SetStat(string labelName, int value, string format, bool animate)
    {
        var label = Root.Q<Label>(labelName);
        m_StatValues.TryGetValue(label, out var previous);
        m_StatValues[label] = value;
        if (animate)
            Track(UiMotion.CountUp(label, previous, value, CountUpMs, format));
        else
            label.text = value.ToString(format);
    }

    /// <summary>Places a unit by id; false when the cost limit would be exceeded or the id is unknown.</summary>
    public bool PlaceInSlot(int slot, int unitId)
    {
        var unit = FindUnit(unitId);
        return unit != null && Formation.Place(slot, unit);
    }

    public void SwapSlots(int a, int b) => Formation.Swap(a, b);

    public void RemoveFromSlot(int slot) => Formation.Remove(slot);

    UnitData FindUnit(int unitId) => m_AllUnits.Find(u => u.Id == unitId);

    void OnFormationChanged()
    {
        if (List == null)
            return;
        List.SetMarked(Formation.UnitIds);
        ShowDetail(List.Selected, false);
    }

    /// <summary>Fades the header and body in when the screen opens.</summary>
    void PlayScreenEnter()
    {
        Track(UiMotion.PlayFrom(Root.Q("screen-header"), "motion-enter--hidden"));
        Track(UiMotion.PlayFrom(Root.Q("formation-bar"), "motion-enter--hidden", 50));
        Track(UiMotion.PlayFrom(Root.Q("screen-body"), "motion-enter--hidden", 100));
    }

    /// <summary>Slides the visible rows in one after another. Rows bound later while scrolling don't replay it.</summary>
    public void PlayRowStagger()
    {
        if (List == null)
            return;
        // Right after the first SetItems the ListView hasn't made its rows yet: wait one UI update for them.
        if (!StaggerVisibleRows())
            Track(List.ListView.schedule.Execute(() => StaggerVisibleRows()));
    }

    bool StaggerVisibleRows()
    {
        if (List == null)
            return true;
        // A diagonal wave: each card starts one step after the card to its left and the card above it.
        var columns = List.Columns;
        var cards = List.BoundCards().ToList();
        var indexOf = new Dictionary<UnitData, int>();
        for (var i = 0; i < List.Items.Count; i++)
            indexOf[List.Items[i]] = i;
        var firstRow = cards.Count > 0 ? cards.Min(c => indexOf[(UnitData)c.userData]) / columns : 0;
        foreach (var host in cards)
        {
            var index = indexOf[(UnitData)host.userData];
            var step = index / columns - firstRow + index % columns;
            Track(UiMotion.PlayFrom(host.Q("card"), "unit-card--intro", step * RowStaggerMs));
        }
        return cards.Count > 0;
    }

    /// <summary>Runs the shine sweep on every SSR badge that is currently shown.</summary>
    void RunShine()
    {
        Root.Query(className: "rarity-shine").ForEach(shine =>
        {
            if (shine.parent == null || !shine.parent.ClassListContains("rarity--4"))
                return;
            shine.AddToClassList("rarity-shine--run");
            shine.schedule.Execute(() => shine.RemoveFromClassList("rarity-shine--run")).StartingIn(900);
        });
    }

    void Track(IVisualElementScheduledItem item)
    {
        if (m_Motions.Count > 200)
            m_Motions.RemoveAll(m => !m.isActive);
        m_Motions.Add(item);
    }

    void CancelMotions()
    {
        foreach (var motion in m_Motions)
            motion.Pause();
        m_Motions.Clear();
        Root?.Query(className: "unit-card--intro").ForEach(e => e.RemoveFromClassList("unit-card--intro"));
        Root?.Query(className: "rarity-shine--run").ForEach(e => e.RemoveFromClassList("rarity-shine--run"));
        foreach (var pair in m_StatValues)
            pair.Key.text = pair.Value.ToString("N0");
    }
}
