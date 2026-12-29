var log = new System.Collections.Generic.List<string>();
UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
// Load assets after NewScene: NewScene unloads assets loaded before it.
var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/StoryMap/StoryMapScreen.uxml");
log.Add("assets=" + (ps != null) + "," + (uxml != null));
var camGo = new UnityEngine.GameObject("Main Camera"); camGo.tag = "MainCamera";
var cam = camGo.AddComponent<UnityEngine.Camera>(); cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = new UnityEngine.Color(0.05f, 0.06f, 0.09f);
camGo.AddComponent<UnityEngine.AudioListener>();
var go = new UnityEngine.GameObject("StoryMapUI");
var panel = go.AddComponent<UnityEngine.UIElements.PanelRenderer>();
var so = new UnityEditor.SerializedObject(panel);
so.FindProperty("m_PanelSettings").objectReferenceValue = ps;
so.FindProperty("sourceAsset").objectReferenceValue = uxml;
so.ApplyModifiedPropertiesWithoutUndo();
go.AddComponent<StoryMapScreenController>();
go.AddComponent<BackToLauncherBinder>();
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, "Assets/Scenes/Verification/StoryMap.unity"));

var cat = UnityEditor.AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
var catSo = new UnityEditor.SerializedObject(cat);
var entries = catSo.FindProperty("entries");
var index = -1;
for (var i = 0; i < entries.arraySize; i++) if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == "StoryMap") index = i;
if (index < 0) { index = entries.arraySize; entries.arraySize++; }
var e = entries.GetArrayElementAtIndex(index);
e.FindPropertyRelative("title").stringValue = "ストーリーマップ";
e.FindPropertyRelative("description").stringValue = "2D マップのアイコンをタップすると物語が進み、クリア後にアイコンから道が伸びて次のステージが現れる。Painter2D の線と、パネル時間で動く演出。";
e.FindPropertyRelative("sceneName").stringValue = "StoryMap";
catSo.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.EditorUtility.SetDirty(cat);
UnityEditor.AssetDatabase.SaveAssets();
var scenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
if (!scenes.Exists(s => s.path == "Assets/Scenes/Verification/StoryMap.unity")) scenes.Add(new UnityEditor.EditorBuildSettingsScene("Assets/Scenes/Verification/StoryMap.unity", true));
UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
log.Add("catalog=" + cat.Entries.Count + " build=" + UnityEditor.EditorBuildSettings.scenes.Length);
return string.Join(" | ", log);
