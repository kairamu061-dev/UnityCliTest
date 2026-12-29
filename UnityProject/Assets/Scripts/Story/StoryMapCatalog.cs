using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The story maps the game shows, in part order. The map screen reads this list, so a new map appears in the
/// game once it is added here (the Story Map Editor's 新規 does that).
/// </summary>
[CreateAssetMenu(menuName = "Story/Story Map Catalog")]
public sealed class StoryMapCatalog : ScriptableObject
{
    [SerializeField] List<StoryMapAsset> maps = new List<StoryMapAsset>();

    public List<StoryMapAsset> Maps => maps;
}
