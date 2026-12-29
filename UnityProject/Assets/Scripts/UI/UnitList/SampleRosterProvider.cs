using UnityEngine;

/// <summary>Demo data: fills the screen on this GameObject with a generated roster.</summary>
public sealed class SampleRosterProvider : MonoBehaviour
{
    [SerializeField] int unitCount = 150;
    [SerializeField] int seed = 7;

    void Start() => GetComponent<IUnitRosterTarget>()?.SetUnits(UnitRoster.CreateSample(unitCount, seed));
}
