var map = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapAsset>("Assets/Data/StoryMaps/Part2_Archipelago.asset");
var w = StoryMapEditorWindow.Open(map);
w.position = new UnityEngine.Rect(80, 80, 1500, 820);
w.SelectStage(3);
return "issues=" + w.Issues.Count + " stage=" + w.SelectedStage;
