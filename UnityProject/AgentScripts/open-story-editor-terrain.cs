var map = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapAsset>("Assets/Data/StoryMaps/Part3_SnowPeak.asset");
var w = StoryMapEditorWindow.Open(map);
w.position = new UnityEngine.Rect(80, 80, 1500, 820);
w.SelectStage(2);
w.SelectLayer(1);
return "issues=" + w.Issues.Count + " layer=" + w.SelectedLayer + " points=" + map.terrain[1].points.Count;
