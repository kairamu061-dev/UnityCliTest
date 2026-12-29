using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Shows units as portrait cards in a grid, and keeps the ListView's virtualization: each ListView item
/// is one row of cards, so only the visible rows (and their cards) exist. The column count follows the
/// list's width. Selection is the presenter's own, per card, because the ListView only knows rows.
/// </summary>
public sealed class UnitGridPresenter
{
    public const string HostClass = "unit-card-host";
    public const string RowClass = "unit-card-row";
    const int FallbackColumns = 6;

    readonly ListView m_ListView;
    readonly VisualTreeAsset m_CardTemplate;
    readonly Action<VisualElement> m_CardCreated;
    readonly List<UnitData> m_Items = new List<UnitData>();
    readonly List<int> m_Rows = new List<int>();
    readonly HashSet<int> m_Marked = new HashSet<int>();
    int m_Columns;
    int? m_SelectedId;

    /// <param name="cardCreated">Runs once for each card element created (cards are pooled with their row and rebound).</param>
    public UnitGridPresenter(ListView listView, VisualTreeAsset cardTemplate, Action<VisualElement> cardCreated = null)
    {
        m_ListView = listView;
        m_CardTemplate = cardTemplate;
        m_CardCreated = cardCreated;
        m_ListView.selectionType = SelectionType.None;
        m_ListView.makeItem = () =>
        {
            var row = new VisualElement();
            row.AddToClassList(RowClass);
            return row;
        };
        m_ListView.bindItem = BindRow;
        m_ListView.unbindItem = (row, _) =>
        {
            foreach (var card in row.Children())
                card.userData = null;
        };
        m_ListView.itemsSource = m_Rows;
        m_ListView.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
    }

    /// <summary>Raised with the selected unit, or null when the selection is cleared.</summary>
    public event Action<UnitData> SelectionChanged;

    /// <summary>Raised on double click.</summary>
    public event Action<UnitData> ItemChosen;

    public ListView ListView => m_ListView;
    public IReadOnlyList<UnitData> Items => m_Items;
    public int Columns => Mathf.Max(1, m_Columns);

    public UnitData Selected => m_SelectedId.HasValue ? m_Items.Find(u => u.Id == m_SelectedId.Value) : null;

    public void SetItems(IEnumerable<UnitData> units)
    {
        m_Items.Clear();
        m_Items.AddRange(units);
        // The selection survives a sort; a filter that hides the unit clears it, without an event (as before).
        if (Selected == null)
            m_SelectedId = null;
        if (m_Columns <= 0)
            m_Columns = ColumnsFor(m_ListView.resolvedStyle.width);
        RebuildRows();
    }

    public bool Select(int unitId)
    {
        var index = m_Items.FindIndex(u => u.Id == unitId);
        if (index < 0)
            return false;
        SetSelection(m_Items[index]);
        ScrollToIndex(index);
        return true;
    }

    public void ClearSelection()
    {
        if (m_SelectedId.HasValue)
            SetSelection(null);
    }

    /// <summary>Scrolls to the row that holds the unit at this index.</summary>
    public void ScrollToIndex(int index)
    {
        if (m_Items.Count > 0)
            m_ListView.ScrollToItem(Mathf.Clamp(index, 0, m_Items.Count - 1) / Columns);
    }

    /// <summary>Shows a badge on these units (for example, units already in a formation).</summary>
    public void SetMarked(IEnumerable<int> unitIds)
    {
        m_Marked.Clear();
        m_Marked.UnionWith(unitIds);
        m_ListView.RefreshItems();
    }

    public bool IsMarked(int unitId) => m_Marked.Contains(unitId);

    /// <summary>The card elements currently bound to a unit.</summary>
    public IEnumerable<VisualElement> BoundCards()
    {
        foreach (var row in m_ListView.Query(className: RowClass).ToList())
            foreach (var card in row.Children())
                if (card.userData is UnitData)
                    yield return card;
    }

    public void Detach() => m_ListView.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);

    void SetSelection(UnitData unit)
    {
        m_SelectedId = unit?.Id;
        // Only the visible cards need the change: a card bound later gets it from BindRow.
        foreach (var card in BoundCards())
            UnitCardBinder.SetSelected(card, card.userData == unit);
        SelectionChanged?.Invoke(unit);
    }

    void RebuildRows()
    {
        m_Rows.Clear();
        var rowCount = (m_Items.Count + Columns - 1) / Columns;
        for (var i = 0; i < rowCount; i++)
            m_Rows.Add(i);
        m_ListView.RefreshItems();
    }

    void BindRow(VisualElement row, int rowIndex)
    {
        while (row.childCount < Columns)
            row.Add(CreateCard());
        for (var column = 0; column < row.childCount; column++)
        {
            var card = row[column];
            var index = rowIndex * Columns + column;
            if (column >= Columns)
            {
                card.userData = null;
                card.style.display = DisplayStyle.None;
                continue;
            }
            card.style.display = DisplayStyle.Flex;
            if (index < m_Items.Count)
            {
                var unit = m_Items[index];
                card.style.visibility = Visibility.Visible;
                UnitCardBinder.Bind(card, unit, m_Marked.Contains(unit.Id), unit.Id == m_SelectedId);
            }
            else
            {
                // The last row keeps its empty cells so the cards stay left aligned at the same width.
                card.userData = null;
                card.style.visibility = Visibility.Hidden;
            }
        }
    }

    VisualElement CreateCard()
    {
        var card = m_CardTemplate.Instantiate();
        card.AddToClassList(HostClass);
        // Select on press, like the ListView did: the press that starts a drag also shows the unit's detail.
        card.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button != 0 || !(card.userData is UnitData unit))
                return;
            if (unit.Id != m_SelectedId)
                SetSelection(unit);
            if (evt.clickCount == 2)
                ItemChosen?.Invoke(unit);
        });
        m_CardCreated?.Invoke(card);
        return card;
    }

    void OnGeometryChanged(GeometryChangedEvent evt)
    {
        var columns = ColumnsFor(evt.newRect.width);
        if (columns == m_Columns)
            return;
        // Keep the first visible unit in view when the column count changes.
        var firstUnit = (int)((m_ListView.Q<ScrollView>()?.scrollOffset.y ?? 0f) / Mathf.Max(1f, m_ListView.fixedItemHeight)) * Columns;
        m_Columns = columns;
        RebuildRows();
        ScrollToIndex(firstUnit);
    }

    /// <summary>How many cards fit across, from the card pitch set in UnitList.uss.</summary>
    int ColumnsFor(float listWidth)
    {
        if (float.IsNaN(listWidth) || listWidth <= 0f)
            return FallbackColumns;
        // Row padding (2 × 12), the vertical scroller (10 + 2 × 4) and a card pitch of 156 + 12.
        const float rowPadding = 24f, scroller = 18f, cardWidth = 156f, gap = 12f;
        return Mathf.Max(1, Mathf.FloorToInt((listWidth - rowPadding - scroller + gap) / (cardWidth + gap)));
    }
}
