using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The sort and filter window: a modal with a 並び替え tab and a 絞り込み tab (a UI Toolkit TabView).
/// It edits a draft copy of the settings; 決定 hands the draft back, キャンセル and the backdrop drop it.
/// </summary>
public sealed class UnitViewDialog
{
    public enum Page { Sort, Filter }

    public const string SelectedClass = "is-selected";
    public const string HiddenClass = "view-dialog--hidden";

    readonly VisualElement m_Dialog;
    readonly TabView m_Tabs;
    readonly Tab m_SortTab;
    readonly Tab m_FilterTab;
    readonly Label m_Result;
    readonly Button m_ApplyButton;
    readonly Func<UnitViewSettings, int> m_CountMatches;
    readonly Action<UnitViewSettings> m_OnApply;
    readonly Action<IVisualElementScheduledItem> m_Track;
    readonly Dictionary<UnitSortKey, Button> m_SortButtons = new Dictionary<UnitSortKey, Button>();
    readonly Dictionary<UnitRole, Button> m_RoleButtons = new Dictionary<UnitRole, Button>();
    readonly Dictionary<UnitElement, Button> m_ElementButtons = new Dictionary<UnitElement, Button>();
    readonly Dictionary<int, Button> m_RarityButtons = new Dictionary<int, Button>();
    readonly Button m_OrderDesc;
    readonly Button m_OrderAsc;

    UnitViewSettings m_Draft = new UnitViewSettings();

    /// <param name="countMatches">How many units the draft would show, for the live count in the footer.</param>
    /// <param name="onApply">Receives a copy of the draft on 決定.</param>
    public UnitViewDialog(VisualElement root, Func<UnitViewSettings, int> countMatches, Action<UnitViewSettings> onApply,
        Action<IVisualElementScheduledItem> track)
    {
        m_CountMatches = countMatches;
        m_OnApply = onApply;
        m_Track = track;
        m_Dialog = root.Q("view-dialog");
        m_Tabs = root.Q<TabView>("view-tabs");
        m_SortTab = root.Q<Tab>("tab-sort");
        m_FilterTab = root.Q<Tab>("tab-filter");
        m_Result = root.Q<Label>("view-dialog-result");
        m_ApplyButton = root.Q<Button>("view-dialog-apply");
        m_OrderDesc = root.Q<Button>("order-desc");
        m_OrderAsc = root.Q<Button>("order-asc");
        // Two tabs always fit, so the header row's scroll arrows go. The TabView sets their display
        // from code (which beats USS and would undo ours), but it leaves visibility alone.
        foreach (var arrowClass in new[] { TabView.nextButtonUssClassName, TabView.previousButtonUssClassName })
            m_Tabs.Query(className: arrowClass).ForEach(b =>
            {
                b.style.visibility = Visibility.Hidden;
                b.pickingMode = PickingMode.Ignore;
            });

        var sortKeys = root.Q("sort-keys");
        foreach (UnitSortKey key in Enum.GetValues(typeof(UnitSortKey)))
        {
            var k = key;
            var button = Choice("sort-key-" + key, UnitViewSettings.SortLabel(key), () => m_Draft.SortKey = k);
            sortKeys.Add(button);
            m_SortButtons[key] = button;
        }
        m_OrderDesc.clicked += () => Edit(() => m_Draft.Descending = true);
        m_OrderAsc.clicked += () => Edit(() => m_Draft.Descending = false);

        var roles = root.Q("filter-roles");
        foreach (var role in UnitViewSettings.AllRoles)
        {
            var r = role;
            var button = Choice("filter-role-" + role, UnitLabels.Role(role), () => Toggle(m_Draft.Roles, r));
            AddDot(button, "choice__dot--role", UnitLabels.RoleInitial(role));
            roles.Add(button);
            m_RoleButtons[role] = button;
        }
        var elements = root.Q("filter-elements");
        foreach (var element in UnitViewSettings.AllElements)
        {
            var e = element;
            var button = Choice("filter-element-" + element, UnitLabels.Element(element) + "属性", () => Toggle(m_Draft.Elements, e));
            AddDot(button, "element--" + element.ToString().ToLowerInvariant(), null);
            elements.Add(button);
            m_ElementButtons[element] = button;
        }
        var rarities = root.Q("filter-rarities");
        foreach (var rarity in UnitViewSettings.AllRarities)
        {
            var value = rarity;
            var button = Choice("filter-rarity-" + rarity, UnitLabels.Rarity(rarity), () => Toggle(m_Draft.Rarities, value));
            button.AddToClassList("choice--rarity-" + rarity);
            rarities.Add(button);
            m_RarityButtons[rarity] = button;
        }

        Bulk(root, "roles", s => s.Roles, UnitViewSettings.AllRoles);
        Bulk(root, "elements", s => s.Elements, UnitViewSettings.AllElements);
        Bulk(root, "rarities", s => s.Rarities, UnitViewSettings.AllRarities);

        root.Q<Button>("view-dialog-reset").clicked += () => Edit(() => m_Draft = new UnitViewSettings());
        root.Q<Button>("view-dialog-cancel").clicked += Close;
        root.Q<Button>("view-dialog-close").clicked += Close;
        m_ApplyButton.clicked += Confirm;
        // A press on the dimmed backdrop closes the window without applying, like キャンセル.
        root.Q("view-dialog-backdrop").RegisterCallback<PointerDownEvent>(_ => Close());
        // Every press inside the window stays there: the list underneath must not react.
        m_Dialog.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());

        m_Dialog.style.display = DisplayStyle.None;
    }

    public bool IsOpen => m_Dialog.style.display == DisplayStyle.Flex;
    public UnitViewSettings Draft => m_Draft;
    public Page ActivePage => m_Tabs.activeTab == m_FilterTab ? Page.Filter : Page.Sort;

    public void Open(UnitViewSettings current, Page page)
    {
        m_Draft = current.Clone();
        m_Tabs.activeTab = page == Page.Filter ? m_FilterTab : m_SortTab;
        m_Dialog.style.display = DisplayStyle.Flex;
        Refresh();
        m_Track?.Invoke(UiMotion.PlayFrom(m_Dialog, HiddenClass));
    }

    public void ShowPage(Page page) => m_Tabs.activeTab = page == Page.Filter ? m_FilterTab : m_SortTab;

    public void Close() => m_Dialog.style.display = DisplayStyle.None;

    public void Confirm()
    {
        if (!IsOpen || m_CountMatches(m_Draft) == 0)
            return;
        Close();
        m_OnApply(m_Draft.Clone());
    }

    Button Choice(string name, string text, Action edit)
    {
        var button = new Button { name = name, text = text };
        button.AddToClassList("choice");
        button.clicked += () => Edit(edit);
        return button;
    }

    // A small mark in front of the text: the role initial, or the element's color. A Button draws its own
    // text over its children, so the text moves into a child Label next to the mark.
    static void AddDot(Button button, string colorClass, string glyph)
    {
        var text = new Label(button.text) { pickingMode = PickingMode.Ignore };
        text.AddToClassList("choice__text");
        button.text = "";
        var dot = new Label(glyph ?? "") { pickingMode = PickingMode.Ignore };
        dot.AddToClassList("choice__dot");
        dot.AddToClassList(colorClass);
        button.Add(dot);
        button.Add(text);
        button.AddToClassList("choice--with-dot");
    }

    void Bulk<T>(VisualElement root, string prefix, Func<UnitViewSettings, HashSet<T>> set, T[] all)
    {
        root.Q<Button>(prefix + "-all").clicked += () => Edit(() => set(m_Draft).UnionWith(all));
        root.Q<Button>(prefix + "-none").clicked += () => Edit(() => set(m_Draft).Clear());
    }

    static void Toggle<T>(HashSet<T> set, T value)
    {
        if (!set.Remove(value))
            set.Add(value);
    }

    void Edit(Action change)
    {
        change();
        Refresh();
    }

    void Refresh()
    {
        foreach (var pair in m_SortButtons)
            pair.Value.EnableInClassList(SelectedClass, pair.Key == m_Draft.SortKey);
        m_OrderDesc.EnableInClassList(SelectedClass, m_Draft.Descending);
        m_OrderAsc.EnableInClassList(SelectedClass, !m_Draft.Descending);
        foreach (var pair in m_RoleButtons)
            pair.Value.EnableInClassList(SelectedClass, m_Draft.Roles.Contains(pair.Key));
        foreach (var pair in m_ElementButtons)
            pair.Value.EnableInClassList(SelectedClass, m_Draft.Elements.Contains(pair.Key));
        foreach (var pair in m_RarityButtons)
            pair.Value.EnableInClassList(SelectedClass, m_Draft.Rarities.Contains(pair.Key));

        // The filter tab's header shows a mark while something is filtered out.
        m_FilterTab.tabHeader?.EnableInClassList("view-tabs__header--filtered", m_Draft.IsFiltered);

        var count = m_CountMatches(m_Draft);
        m_Result.text = count > 0 ? $"該当 {count} 体" : "条件に合うユニットがいません";
        m_Result.EnableInClassList("view-dialog__result--empty", count == 0);
        m_ApplyButton.SetEnabled(count > 0);
    }
}
