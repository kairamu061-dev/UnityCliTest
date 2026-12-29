/// <summary>Display text for unit enums.</summary>
public static class UnitLabels
{
    public static string Role(UnitRole role) => role switch
    {
        UnitRole.Guardian => "ガーディアン",
        UnitRole.Striker => "ストライカー",
        UnitRole.Caster => "キャスター",
        UnitRole.Healer => "ヒーラー",
        _ => role.ToString(),
    };

    public static string RoleInitial(UnitRole role) => role switch
    {
        UnitRole.Guardian => "盾",
        UnitRole.Striker => "剣",
        UnitRole.Caster => "魔",
        UnitRole.Healer => "癒",
        _ => "?",
    };

    public static string Element(UnitElement element) => element switch
    {
        UnitElement.Fire => "火",
        UnitElement.Water => "水",
        UnitElement.Wind => "風",
        UnitElement.Earth => "土",
        UnitElement.Light => "光",
        UnitElement.Dark => "闇",
        _ => element.ToString(),
    };

    public static string Rarity(int rarity) => rarity switch
    {
        4 => "SSR",
        3 => "SR",
        2 => "R",
        _ => "N",
    };
}
