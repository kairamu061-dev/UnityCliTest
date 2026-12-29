var log = new System.Collections.Generic.List<string>();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
// Load assets only after NewScene: it unloads assets nothing references yet.
var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/UiEffects/UiEffectsScreen.uxml");
var row = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/UnitList/UnitRow.uxml");
log.Add("assets=" + (ps != null) + "," + (uxml != null) + "," + (row != null));

var camGo = new UnityEngine.GameObject("Main Camera");
camGo.tag = "MainCamera";
var cam = camGo.AddComponent<UnityEngine.Camera>();
cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
cam.backgroundColor = new UnityEngine.Color(0.08f, 0.086f, 0.11f);
camGo.AddComponent<UnityEngine.AudioListener>();

var go = new UnityEngine.GameObject("UiEffectsUI");
var pr = go.AddComponent<UnityEngine.UIElements.PanelRenderer>();
var so = new UnityEditor.SerializedObject(pr);
so.FindProperty("m_PanelSettings").objectReferenceValue = ps;
so.FindProperty("sourceAsset").objectReferenceValue = uxml;
so.ApplyModifiedPropertiesWithoutUndo();
var controller = go.AddComponent<UiEffectsScreenController>();
var cso = new UnityEditor.SerializedObject(controller);
cso.FindProperty("rowTemplate").objectReferenceValue = row;
cso.ApplyModifiedPropertiesWithoutUndo();
go.AddComponent<SampleRosterProvider>();
go.AddComponent<BackToLauncherBinder>();
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, "Assets/Scenes/Verification/UiEffects.unity"));

var cat = UnityEditor.AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
var catSo = new UnityEditor.SerializedObject(cat);
var entries = catSo.FindProperty("entries");
var index = -1;
for (var i = 0; i < entries.arraySize; i++)
    if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == "UiEffects") index = i;
if (index < 0) { index = entries.arraySize; entries.arraySize++; }
var e = entries.GetArrayElementAtIndex(index);
e.FindPropertyRelative("title").stringValue = "UI 演出（モーダル・パーティクル）";
e.FindPropertyRelative("description").stringValue = "ダブルクリックで背景をぼかした詳細モーダルが拡大しながら開く。お気に入り登録で Painter2D のパーティクルが弾ける。";
e.FindPropertyRelative("sceneName").stringValue = "UiEffects";
catSo.ApplyModifiedPropertiesWithoutUndo();
var ul = entries.GetArrayElementAtIndex(0);
ul.FindPropertyRelative("description").stringValue = "UI Toolkit の ListView で 150 体を仮想化表示。並び替え・絞り込み・詳細表示に、登場・選択・レア度の演出付き。";
catSo.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.EditorUtility.SetDirty(cat);
UnityEditor.AssetDatabase.SaveAssets();

UnityEditor.EditorBuildSettings.scenes = new[]
{
    new UnityEditor.EditorBuildSettingsScene("Assets/Scenes/Launcher.unity", true),
    new UnityEditor.EditorBuildSettingsScene("Assets/Scenes/Verification/UnitList.unity", true),
    new UnityEditor.EditorBuildSettingsScene("Assets/Scenes/Verification/UiEffects.unity", true),
};
UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Launcher.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
log.Add("catalog=" + cat.Entries.Count + " build=" + UnityEditor.EditorBuildSettings.scenes.Length);
return string.Join(" | ", log);
