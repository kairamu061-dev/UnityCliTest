public enum UnitRole { Guardian, Striker, Caster, Healer }

public enum UnitElement { Fire, Water, Wind, Earth, Light, Dark }

/// <summary>One unit in the roster. Id is stable, so a formation can refer to it.</summary>
public sealed class UnitData
{
    public UnitData(int id, string name, UnitRole role, UnitElement element, int rarity, int level, int hp, int attack, int defense, int cost)
    {
        Id = id;
        Name = name;
        Role = role;
        Element = element;
        Rarity = rarity;
        Level = level;
        Hp = hp;
        Attack = attack;
        Defense = defense;
        Cost = cost;
    }

    public int Id { get; }
    public string Name { get; }
    public UnitRole Role { get; }
    public UnitElement Element { get; }
    /// <summary>1 (N) to 4 (SSR).</summary>
    public int Rarity { get; }
    public int Level { get; }
    public int Hp { get; }
    public int Attack { get; }
    public int Defense { get; }
    /// <summary>Formation cost.</summary>
    public int Cost { get; }

    public int Power => Hp / 10 + Attack * 2 + Defense * 2;
}
