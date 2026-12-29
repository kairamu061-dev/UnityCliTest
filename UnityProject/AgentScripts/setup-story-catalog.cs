// Creates the story map catalog if it doesn't exist yet (listing the map assets already in the project) and
// assigns it to the StoryMap scene. It never changes or overwrites a map asset.
var log = new System.Collections.Generic.List<string>();
const string path = "Assets/Data/StoryMaps/StoryMapCatalog.asset";
var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapCatalog>(path);
if (catalog == null)
{
    catalog = UnityEngine.ScriptableObject.CreateInstance<StoryMapCatalog>();
    foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:StoryMapAsset", new[] { "Assets/Data/StoryMaps" }))
        catalog.Maps.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapAsset>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
    catalog.Maps.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
    UnityEditor.AssetDatabase.CreateAsset(catalog, path);
    UnityEditor.AssetDatabase.SaveAssets();
    log.Add("created catalog");
}
log.Add("catalog=" + string.Join(",", System.Linq.Enumerable.Select(catalog.Maps, m => m.name)));
UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Verification/StoryMap.unity");
// OpenScene unloads assets loaded before it: load the catalog again by path.
catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapCatalog>(path);
var controller = UnityEngine.Object.FindAnyObjectByType<StoryMapScreenController>();
var so = new UnityEditor.SerializedObject(controller);
so.FindProperty("catalog").objectReferenceValue = catalog;
so.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
log.Add("scene saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene) + " catalog in scene=" + (controller.Catalog != null ? controller.Catalog.name : "null"));
return string.Join(" | ", log);
