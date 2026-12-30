// Sets up the home screen (the Launcher scene): each catalog entry's tab, and the home page's background and
// character (the adventure scenario's ミナ). Run with the Editor out of Play Mode. Safe to run again.
var log = new System.Collections.Generic.List<string>();
var cat = UnityEditor.AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
var tabs = new System.Collections.Generic.Dictionary<string, HomeTab>
{
    { "UnitList", HomeTab.Unit },
    { "StoryMap", HomeTab.Story },
    { "Adventure", HomeTab.Story },
    { "UiAnimation", HomeTab.Effects },
    { "UiEffects", HomeTab.Effects },
    { "UiFxLayering", HomeTab.Effects },
    { "UiUrp", HomeTab.Effects },
};
var catSo = new UnityEditor.SerializedObject(cat);
var entries = catSo.FindProperty("entries");
for (var i = 0; i < entries.arraySize; i++)
{
    var e = entries.GetArrayElementAtIndex(i);
    var scene = e.FindPropertyRelative("sceneName").stringValue;
    var tab = tabs.TryGetValue(scene, out var t) ? t : HomeTab.Menu;
    e.FindPropertyRelative("tab").enumValueIndex = (int)tab;
    log.Add(scene + "=" + tab);
}
// The old launcher's wording: "listed on the launcher" is now the home screen.
catSo.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.EditorUtility.SetDirty(cat);
UnityEditor.AssetDatabase.SaveAssets();

UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Launcher.unity");
// Load after OpenScene: opening a scene unloads assets loaded before it.
var scenario = UnityEditor.AssetDatabase.LoadAssetAtPath<AdvScenario>("Assets/Data/Adventure/Episode1.asset");
var background = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Sprite>("Assets/Data/Adventure/Art/bg_rooftop.png");
var controller = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
var so = new UnityEditor.SerializedObject(controller);
so.FindProperty("homeBackground").objectReferenceValue = background;
var mina = scenario.Character("ミナ");
var ch = so.FindProperty("homeCharacter");
ch.FindPropertyRelative("name").stringValue = mina.name;
ch.FindPropertyRelative("color").colorValue = mina.color;
var ex = ch.FindPropertyRelative("expressions");
ex.arraySize = mina.expressions.Count;
for (var i = 0; i < mina.expressions.Count; i++)
{
    ex.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue = mina.expressions[i].id;
    ex.GetArrayElementAtIndex(i).FindPropertyRelative("image").objectReferenceValue = mina.expressions[i].image;
}
so.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.EditorUtility.SetDirty(controller);
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene));
log.Add("bg=" + (background != null) + " expressions=" + mina.expressions.Count);
return string.Join(" | ", log);
