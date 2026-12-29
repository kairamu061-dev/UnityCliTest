using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Drives a virtualized ListView of units. Independent of any screen, so a formation screen can reuse it.
/// </summary>
public sealed class UnitListPresenter
{
    readonly ListView m_ListView;
    readonly List<UnitData> m_Items = new List<UnitData>();
    readonly HashSet<int> m_Marked = new HashSet<int>();

    /// <param name="rowCreated">Runs once for each row element the ListView creates (rows are pooled and rebound).</param>
    public UnitListPresenter(ListView listView, VisualTreeAsset rowTemplate, Action<VisualElement> rowCreated = null)
    {
        m_ListView = listView;
        m_ListView.makeItem = () =>
        {
            var row = rowTemplate.Instantiate();
            row.AddToClassList("unit-row-host");
            rowCreated?.Invoke(row);
            return row;
        };
        m_ListView.bindItem = (element, index) => UnitRowBinder.Bind(element, m_Items[index], m_Marked.Contains(m_Items[index].Id));
        m_ListView.unbindItem = (element, index) => element.userData = null;
        m_ListView.itemsSource = m_Items;
        m_ListView.selectionChanged += OnSelectionChanged;
        m_ListView.itemsChosen += OnItemsChosen;
    }

    /// <summary>Raised with the selected unit, or null when the selection is cleared.</summary>
    public event Action<UnitData> SelectionChanged;

    /// <summary>Raised on double click or submit.</summary>
    public event Action<UnitData> ItemChosen;

    public ListView ListView => m_ListView;
    public IReadOnlyList<UnitData> Items => m_Items;

    public UnitData Selected
    {
        get
        {
            var index = m_ListView.selectedIndex;
            return index >= 0 && index < m_Items.Count ? m_Items[index] : null;
        }
    }

    public void SetItems(IEnumerable<UnitData> units)
    {
        var selectedId = Selected?.Id;
        m_Items.Clear();
        m_Items.AddRange(units);
        m_ListView.RefreshItems();
        var index = selectedId.HasValue ? m_Items.FindIndex(u => u.Id == selectedId.Value) : -1;
        if (index >= 0)
            m_ListView.SetSelectionWithoutNotify(new[] { index });
        else
            m_ListView.ClearSelection();
    }

    public bool Select(int unitId)
    {
        var index = m_Items.FindIndex(u => u.Id == unitId);
        if (index < 0)
            return false;
        m_ListView.SetSelection(index);
        m_ListView.ScrollToItem(index);
        return true;
    }

    public void ClearSelection() => m_ListView.ClearSelection();

    public void ScrollToIndex(int index)
    {
        if (m_Items.Count > 0)
            m_ListView.ScrollToItem(Mathf.Clamp(index, 0, m_Items.Count - 1));
    }

    /// <summary>Shows a badge on these units (for example, units already in a formation).</summary>
    public void SetMarked(IEnumerable<int> unitIds)
    {
        m_Marked.Clear();
        m_Marked.UnionWith(unitIds);
        m_ListView.RefreshItems();
    }

    public bool IsMarked(int unitId) => m_Marked.Contains(unitId);

    public void Detach()
    {
        m_ListView.selectionChanged -= OnSelectionChanged;
        m_ListView.itemsChosen -= OnItemsChosen;
    }

    void OnSelectionChanged(IEnumerable<object> _) => SelectionChanged?.Invoke(Selected);

    void OnItemsChosen(IEnumerable<object> chosen)
    {
        foreach (var item in chosen)
        {
            if (item is UnitData unit)
            {
                ItemChosen?.Invoke(unit);
                return;
            }
        }
    }
}
