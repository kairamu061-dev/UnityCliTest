using System.Collections.Generic;

/// <summary>Creates a deterministic sample roster for demos and tests.</summary>
public static class UnitRoster
{
    public static List<UnitData> CreateSample(int count, int seed)
    {
        string[] names =
        {
            "アリシア", "ガレス", "セレナ", "ロイド", "ミレイユ", "カイン", "リーゼ", "ヴォルフ",
            "エルナ", "ジーク", "フィオナ", "レオン", "シエル", "バルド", "ノエル", "イリス",
            "クラウス", "ルナ", "オスカー", "ティア", "ディラン", "マリベル", "ユリウス", "サラ",
            "グレン", "ニーナ", "アルト", "ローザ", "ハインツ", "メイ",
        };
        string[] variants = { "", "［覚醒］", "［水着］", "［聖夜］", "［黒衣］" };

        var random = new System.Random(seed);
        var units = new List<UnitData>(count);
        for (var i = 0; i < count; i++)
        {
            var role = (UnitRole)random.Next(4);
            var element = (UnitElement)random.Next(6);
            var roll = random.Next(100);
            var rarity = roll < 8 ? 4 : roll < 30 ? 3 : roll < 65 ? 2 : 1;
            var level = 1 + random.Next(rarity * 20);
            var growth = 1f + level / 20f;
            var hp = (int)((800 + random.Next(400) + (role == UnitRole.Guardian ? 600 : 0)) * growth);
            var attack = (int)((60 + random.Next(40) + (role == UnitRole.Striker ? 40 : 0)) * growth);
            var defense = (int)((40 + random.Next(30) + (role == UnitRole.Guardian ? 30 : 0)) * growth);
            var cost = 4 + rarity * 3 + random.Next(3);
            var name = names[random.Next(names.Length)] + variants[random.Next(variants.Length)];
            units.Add(new UnitData(i + 1, name, role, element, rarity, level, hp, attack, defense, cost));
        }
        return units;
    }
}
