using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The tab of the home screen a scene is on. Every scene is also listed under メニュー.</summary>
public enum HomeTab
{
    [InspectorName("ユニット")] Unit,
    [InspectorName("ストーリー")] Story,
    [InspectorName("ホーム")] Home,
    [InspectorName("演出")] Effects,
    [InspectorName("メニュー")] Menu,
}

/// <summary>The verification scenes listed on the home screen (the Launcher scene). Add an entry to add a scene.</summary>
[CreateAssetMenu(menuName = "Verification/Scene Catalog")]
public sealed class SceneCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public string title;
        [TextArea] public string description;
        public string sceneName;
        [Tooltip("ホーム画面のどのタブに置くか（メニューには全部が並ぶ）")]
        public HomeTab tab = HomeTab.Menu;
    }

    [SerializeField] List<Entry> entries = new List<Entry>();

    public IReadOnlyList<Entry> Entries => entries;
}
