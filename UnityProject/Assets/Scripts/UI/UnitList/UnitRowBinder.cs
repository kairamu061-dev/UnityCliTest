using UnityEngine.UIElements;

/// <summary>Fills a UnitRow.uxml instance (or any element with the same names) from a unit.</summary>
public static class UnitRowBinder
{
    public static void Bind(VisualElement row, UnitData unit, bool marked)
    {
        row.userData = unit;
        ApplyIcon(row.Q("icon"), row.Q<Label>("icon-label"), unit);
        ApplyRarity(row.Q<Label>("rarity"), unit.Rarity);
        SetModifier(row.Q("rarity-stripe"), "rarity", unit.Rarity.ToString(), 1, 4);
        row.Q<Label>("name").text = unit.Name;
        row.Q<Label>("meta").text = $"{UnitLabels.Role(unit.Role)}  ·  {UnitLabels.Element(unit.Element)}属性  ·  Lv {unit.Level}";
        row.Q<Label>("power").text = unit.Power.ToString("N0");
        row.Q<Label>("cost").text = unit.Cost.ToString();
        row.Q("marked-badge").style.display = marked ? DisplayStyle.Flex : DisplayStyle.None;
        row.EnableInClassList("unit-row--marked", marked);
    }

    public static void ApplyIcon(VisualElement icon, Label label, UnitData unit)
    {
        if (icon != null)
        {
            foreach (UnitElement element in System.Enum.GetValues(typeof(UnitElement)))
                icon.EnableInClassList("element--" + element.ToString().ToLowerInvariant(), element == unit.Element);
        }
        if (label != null)
            label.text = UnitLabels.RoleInitial(unit.Role);
    }

    public static void ApplyRarity(Label badge, int rarity)
    {
        if (badge == null)
            return;
        badge.text = UnitLabels.Rarity(rarity);
        SetModifier(badge, "rarity", rarity.ToString(), 1, 4);
        // The frame around the badge clips the SSR shine; a Label with children would size to them instead of its text.
        if (badge.parent != null && badge.parent.ClassListContains("rarity-frame"))
            SetModifier(badge.parent, "rarity", rarity.ToString(), 1, 4);
    }

    static void SetModifier(VisualElement element, string prefix, string value, int min, int max)
    {
        if (element == null)
            return;
        for (var i = min; i <= max; i++)
            element.EnableInClassList($"{prefix}--{i}", i.ToString() == value);
    }
}
