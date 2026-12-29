using UnityEngine.UIElements;

/// <summary>Fills a UnitCard.uxml instance from a unit.</summary>
public static class UnitCardBinder
{
    public const string SelectedClass = "unit-card--selected";
    public const string MarkedClass = "unit-card--marked";

    public static void Bind(VisualElement host, UnitData unit, bool marked, bool selected)
    {
        host.userData = unit;
        var card = host.Q("card");
        UnitRowBinder.ApplyIcon(host.Q("icon"), host.Q<Label>("icon-label"), unit);
        UnitRowBinder.ApplyIcon(host.Q("art-tint"), null, unit);
        UnitRowBinder.ApplyRarity(host.Q<Label>("rarity"), unit.Rarity);
        for (var i = 1; i <= 4; i++)
            card.EnableInClassList("unit-card--r" + i, unit.Rarity == i);
        host.Q<Label>("name").text = unit.Name;
        host.Q<Label>("meta").text = $"{UnitLabels.Role(unit.Role)}・{UnitLabels.Element(unit.Element)}";
        host.Q<Label>("level").text = "Lv " + unit.Level;
        host.Q<Label>("power").text = unit.Power.ToString("N0");
        host.Q<Label>("cost").text = unit.Cost.ToString();
        host.Q("marked-badge").style.display = marked ? DisplayStyle.Flex : DisplayStyle.None;
        card.EnableInClassList(MarkedClass, marked);
        SetSelected(host, selected);
    }

    public static void SetSelected(VisualElement host, bool selected) =>
        host.Q("card")?.EnableInClassList(SelectedClass, selected);
}
