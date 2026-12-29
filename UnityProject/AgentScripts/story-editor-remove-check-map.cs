// Removes the map story-editor-create-map.cs made, from the catalog and the project.
var path = "Assets/Data/StoryMaps/ZZ_EditorCheck.asset";
var map = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapAsset>(path);
var catalog = StoryMapEditorWindow.FindCatalog();
catalog.Maps.Remove(map);
catalog.Maps.RemoveAll(m => m == null);
UnityEditor.EditorUtility.SetDirty(catalog);
UnityEditor.AssetDatabase.SaveAssets();
var deleted = UnityEditor.AssetDatabase.DeleteAsset(path);
UnityEditor.Undo.ClearAll();
return "deleted=" + deleted + " catalog=" + string.Join(",", System.Linq.Enumerable.Select(catalog.Maps, m => m.name));
