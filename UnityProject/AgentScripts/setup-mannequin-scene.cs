// Builds the mannequin assets (if missing), the Mannequin verification scene, its home-screen entry (ユニット tab)
// and the build list. Run with the Editor out of Play Mode.
var log = new System.Collections.Generic.List<string>();
if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(MannequinBuilder.PrefabPath) == null)
    log.Add(MannequinBuilder.Build().Replace("\n", " / "));
UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/Mannequin/MannequinScreen.uxml");
var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(MannequinBuilder.PrefabPath);
UnityEngine.Material Lit(string name, UnityEngine.Color c, float smooth)
{
    var path = "Assets/Data/Mannequin/" + name + ".mat";
    var m = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);
    if (m == null) { m = new UnityEngine.Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit")); UnityEditor.AssetDatabase.CreateAsset(m, path); }
    m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
    UnityEditor.EditorUtility.SetDirty(m);
    return m;
}

// Camera: the controller places it.
var camGo = new UnityEngine.GameObject("Main Camera"); camGo.tag = "MainCamera";
var cam = camGo.AddComponent<UnityEngine.Camera>();
cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
cam.backgroundColor = new UnityEngine.Color(0.11f, 0.12f, 0.16f);
cam.fieldOfView = 32f;
cam.nearClipPlane = 0.05f;
camGo.AddComponent<UnityEngine.AudioListener>();

// Lights: a warm key with soft shadows, a cool fill from behind, and a soft sky/ground ambient.
var key = new UnityEngine.GameObject("Key Light").AddComponent<UnityEngine.Light>();
key.type = UnityEngine.LightType.Directional; key.intensity = 1.25f; key.color = new UnityEngine.Color(1f, 0.96f, 0.9f);
key.shadows = UnityEngine.LightShadows.Soft; key.shadowStrength = 0.8f;
key.transform.rotation = UnityEngine.Quaternion.Euler(40, 32, 0); // from the front left, as the camera looks
var rim = new UnityEngine.GameObject("Rim Light").AddComponent<UnityEngine.Light>();
rim.type = UnityEngine.LightType.Directional; rim.intensity = 0.7f; rim.color = new UnityEngine.Color(0.6f, 0.75f, 1f);
rim.shadows = UnityEngine.LightShadows.None;
rim.transform.rotation = UnityEngine.Quaternion.Euler(22, 205, 0); // from behind, for an edge light
UnityEngine.RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
UnityEngine.RenderSettings.ambientSkyColor = new UnityEngine.Color(0.42f, 0.46f, 0.56f);
UnityEngine.RenderSettings.ambientEquatorColor = new UnityEngine.Color(0.28f, 0.29f, 0.33f);
UnityEngine.RenderSettings.ambientGroundColor = new UnityEngine.Color(0.12f, 0.12f, 0.14f);
// Fog the colour of the background, so the floor fades out instead of ending in a hard horizon.
UnityEngine.RenderSettings.fog = true; UnityEngine.RenderSettings.fogMode = UnityEngine.FogMode.Linear;
UnityEngine.RenderSettings.fogColor = cam.backgroundColor; UnityEngine.RenderSettings.fogStartDistance = 6f; UnityEngine.RenderSettings.fogEndDistance = 16f;

// Floor: a round stage on a dark floor.
var floor = UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Plane);
// The floor sits 3 cm under the stage: two faces at the same height flicker (z-fighting).
floor.name = "Floor"; floor.transform.localScale = new UnityEngine.Vector3(4, 1, 4); floor.transform.position = new UnityEngine.Vector3(0, -0.03f, 0);
floor.GetComponent<UnityEngine.Renderer>().sharedMaterial = Lit("Floor", new UnityEngine.Color(0.16f, 0.17f, 0.21f), 0.2f);
UnityEngine.Object.DestroyImmediate(floor.GetComponent<UnityEngine.Collider>());
var stage = UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Cylinder);
stage.name = "Stage"; stage.transform.localScale = new UnityEngine.Vector3(1.6f, 0.01f, 1.6f); stage.transform.position = new UnityEngine.Vector3(0, -0.01f, 0); // top at y = 0, where the feet are
stage.GetComponent<UnityEngine.Renderer>().sharedMaterial = Lit("Stage", new UnityEngine.Color(0.3f, 0.33f, 0.4f), 0.45f);
UnityEngine.Object.DestroyImmediate(stage.GetComponent<UnityEngine.Collider>());

var model = (UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, scene);
model.transform.rotation = UnityEngine.Quaternion.Euler(0, 180, 0);

var go = new UnityEngine.GameObject("MannequinUI");
var panel = go.AddComponent<UnityEngine.UIElements.PanelRenderer>();
var so = new UnityEditor.SerializedObject(panel);
so.FindProperty("m_PanelSettings").objectReferenceValue = ps;
so.FindProperty("sourceAsset").objectReferenceValue = uxml;
so.ApplyModifiedPropertiesWithoutUndo();
var controller = go.AddComponent<MannequinStageController>();
var cso = new UnityEditor.SerializedObject(controller);
cso.FindProperty("mannequin").objectReferenceValue = model.GetComponent<UnityEngine.Animator>();
cso.FindProperty("stageCamera").objectReferenceValue = cam;
cso.ApplyModifiedPropertiesWithoutUndo();
go.AddComponent<BackToLauncherBinder>();
var scenePath = "Assets/Scenes/Verification/Mannequin.unity";
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, scenePath));

var cat = UnityEditor.AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
var catSo = new UnityEditor.SerializedObject(cat);
var entries = catSo.FindProperty("entries");
var index = -1;
for (var i = 0; i < entries.arraySize; i++) if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == "Mannequin") index = i;
if (index < 0) { index = entries.arraySize; entries.arraySize++; }
var e = entries.GetArrayElementAtIndex(index);
e.FindPropertyRelative("title").stringValue = "3D マネキン";
e.FindPropertyRelative("description").stringValue = "メッシュ・骨・Humanoid アバター・モーションを全部コードで作ったのっぺらぼうのマネキン。ドラッグで回転、ボタンでモーションと色を切り替え。";
e.FindPropertyRelative("sceneName").stringValue = "Mannequin";
e.FindPropertyRelative("tab").enumValueIndex = (int)HomeTab.Unit;
catSo.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.EditorUtility.SetDirty(cat);
UnityEditor.AssetDatabase.SaveAssets();
var scenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
if (!scenes.Exists(x => x.path == scenePath)) scenes.Add(new UnityEditor.EditorBuildSettingsScene(scenePath, true));
UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
log.Add("catalog=" + cat.Entries.Count + " build=" + UnityEditor.EditorBuildSettings.scenes.Length);
return string.Join(" | ", log);
