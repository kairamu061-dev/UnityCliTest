// End-to-end: 新規マップ without the save dialog. Creates a map, then reports what the catalog lists.
var path = "Assets/Data/StoryMaps/ZZ_EditorCheck.asset";
var map = StoryMapEditorWindow.CreateMap(path);
var w = StoryMapEditorWindow.Open(map);
var catalog = StoryMapEditorWindow.FindCatalog();
return "created=" + map.name + " part=" + map.partLabel + " issues=" + w.Issues.Count + " catalog=" + string.Join(",", System.Linq.Enumerable.Select(catalog.Maps, m => m.name));
