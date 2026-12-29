using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The verification scenes listed on the launcher. Add an entry to add a scene.</summary>
[CreateAssetMenu(menuName = "Verification/Scene Catalog")]
public sealed class SceneCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public string title;
        [TextArea] public string description;
        public string sceneName;
    }

    [SerializeField] List<Entry> entries = new List<Entry>();

    public IReadOnlyList<Entry> Entries => entries;
}
