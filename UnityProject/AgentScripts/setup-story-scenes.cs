// Gives two stages of 第1部 a scene of their own: 3「古い石橋」 plays the adventure, 4「砂の遺跡」 the cutscene.
// Their lines stay in the asset (unused while a scene is set). Run with the Editor out of Play Mode.
var map = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapAsset>("Assets/Data/StoryMaps/Part1_StarTower.asset");
var so = new UnityEditor.SerializedObject(map);
var stages = so.FindProperty("stages");
stages.GetArrayElementAtIndex(2).FindPropertyRelative("sceneName").stringValue = "Adventure";
stages.GetArrayElementAtIndex(3).FindPropertyRelative("sceneName").stringValue = "Cutscene";
so.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.AssetDatabase.SaveAssetIfDirty(map);
var issues = StoryMapValidator.Validate(map);
return string.Join(", ", System.Linq.Enumerable.Select(map.stages, s => s.title + (s.PlaysScene ? " → " + s.sceneName : ""))) + " | issues " + issues.Count + " " + string.Join(" / ", System.Linq.Enumerable.Select(issues, x => x.Message));
