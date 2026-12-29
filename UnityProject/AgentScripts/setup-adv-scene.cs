// Sets up the Adventure verification scene: the sample scenario (only if it doesn't exist yet, so edits are kept),
// the scene, its Launcher entry and the build list. Run with the Editor out of Play Mode.
var log = new System.Collections.Generic.List<string>();
var scenarioPath = "Assets/Data/Adventure/Episode1.asset";
var art = "Assets/Data/Adventure/Art/";
UnityEngine.Sprite S(string name) => UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Sprite>(art + name + ".png");
UnityEngine.Color C(string hex) { UnityEngine.ColorUtility.TryParseHtmlString(hex, out var c); return c; }

if (UnityEditor.AssetDatabase.LoadAssetAtPath<AdvScenario>(scenarioPath) == null)
{
    var s = UnityEngine.ScriptableObject.CreateInstance<AdvScenario>();
    s.chapter = "第1話　放課後の約束";
    var mina = new AdvCharacter { name = "ミナ", color = C("#f08cb4") };
    foreach (var id in new[] { "normal", "smile", "surprised", "angry", "sad" })
        mina.expressions.Add(new AdvExpression { id = id, image = S("mina_" + id) });
    s.characters.Add(mina);
    s.characters.Add(new AdvCharacter { name = "リオ", color = C("#7ab8f0") });
    foreach (var id in new[] { "classroom", "street_night", "rooftop" })
        s.backgrounds.Add(new AdvBackground { id = id, image = S("bg_" + id) });

    AdvLine L(string speaker, string text) { var l = new AdvLine { speaker = speaker, text = text }; s.lines.Add(l); return l; }
    var l1 = L("", "放課後の教室。窓の外は、もう夕焼け色に染まっていた。");
    l1.background = "classroom"; l1.place = "教室"; l1.time = "4月8日　16:30";
    var l2 = L("ミナ", "あ、リオくん。まだ残ってたんだ。"); l2.character = AdvCharacterChange.Enter; l2.expression = "normal";
    L("リオ", "ミナこそ。日直？");
    var l4 = L("ミナ", "うん。でも、もう終わり！"); l4.expression = "smile"; l4.action = AdvAction.Nod;
    var l5 = L("ミナ", "ねえねえ、今日の夜って空いてる？"); l5.action = AdvAction.Hop;
    L("リオ", "夜？　何かあるの？");
    var l7 = L("ミナ", "えっ、知らないの！？　今夜は【流星群】なんだよ！"); l7.expression = "surprised"; l7.action = AdvAction.Surprise; l7.effect = AdvEffect.Flash;
    var l8 = L("ミナ", "だから……一緒に見ようよ。"); l8.expression = "normal"; l8.action = AdvAction.LeanIn;
    L("リオ", "夜の学校は入れないだろ。");
    var l10 = L("ミナ", "もう、そういうところ！"); l10.expression = "angry"; l10.action = AdvAction.Tremble;
    var l11 = L("ミナ", "……ううん、怒ってないよ。ちょっとだけ。"); l11.expression = "normal"; l11.action = AdvAction.ShakeHead;
    var l12 = L("ミナ", "でも、だめなら……ひとりで見るね。"); l12.expression = "sad"; l12.action = AdvAction.Droop;
    L("リオ", "わかったよ。正門の前なら見えるだろ。");
    var l14 = L("ミナ", "やった！　じゃあ、<color=#ff9cc6>7時に正門</color>ね！"); l14.expression = "smile"; l14.action = AdvAction.Spin;
    var l15 = L("", "そう言うと、ミナは駆け足で教室を出ていった。"); l15.character = AdvCharacterChange.Exit;
    var l16 = L("", "夜。約束の正門の前。");
    l16.background = "street_night"; l16.transition = AdvTransition.FadeBlack; l16.place = "学校前の通り"; l16.time = "4月8日　19:00";
    var l17 = L("ミナ", "リオくーん！　こっち！"); l17.character = AdvCharacterChange.Enter; l17.position = AdvStagePosition.Right; l17.expression = "smile"; l17.action = AdvAction.Jump;
    var l18 = L("ミナ", "見て、もう流れてる！"); l18.position = AdvStagePosition.Center; l18.expression = "surprised"; l18.effect = AdvEffect.Flash;
    L("リオ", "……すごいな。");
    var l20 = L("ミナ", "でしょ。来てよかったでしょ？"); l20.expression = "smile"; l20.action = AdvAction.Nod;
    var l21 = L("", "ミナは満足そうに笑って、手を振って帰っていった。"); l21.character = AdvCharacterChange.Exit;
    var l22 = L("", "次の日の昼休み。屋上には、気持ちのいい風が吹いていた。");
    l22.background = "rooftop"; l22.transition = AdvTransition.FadeBlack; l22.place = "屋上"; l22.time = "4月9日　12:10";
    var l23 = L("ミナ", "わっ、風つよい！"); l23.character = AdvCharacterChange.Enter; l23.position = AdvStagePosition.Left; l23.expression = "surprised"; l23.action = AdvAction.Surprise; l23.effect = AdvEffect.ScreenShake;
    var l24 = L("ミナ", "昨日はありがとね。……また、<b>一緒に</b>見よう？"); l24.position = AdvStagePosition.Center; l24.expression = "normal";
    L("リオ", "うん。約束だ。");
    var l26 = L("ミナ", "えへへ。約束！"); l26.expression = "smile"; l26.action = AdvAction.Hop;
    UnityEditor.AssetDatabase.CreateAsset(s, scenarioPath);
    log.Add("scenario created (" + s.lines.Count + " lines)");
}
else
{
    log.Add("scenario kept");
}

UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
// Load assets after NewScene: NewScene unloads assets loaded before it.
var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/Adventure/AdvScreen.uxml");
var scenario = UnityEditor.AssetDatabase.LoadAssetAtPath<AdvScenario>(scenarioPath);
log.Add("assets=" + (ps != null) + "," + (uxml != null) + "," + (scenario != null));
var camGo = new UnityEngine.GameObject("Main Camera"); camGo.tag = "MainCamera";
var cam = camGo.AddComponent<UnityEngine.Camera>(); cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = UnityEngine.Color.black;
camGo.AddComponent<UnityEngine.AudioListener>();
var go = new UnityEngine.GameObject("AdventureUI");
var panel = go.AddComponent<UnityEngine.UIElements.PanelRenderer>();
var so = new UnityEditor.SerializedObject(panel);
so.FindProperty("m_PanelSettings").objectReferenceValue = ps;
so.FindProperty("sourceAsset").objectReferenceValue = uxml;
so.ApplyModifiedPropertiesWithoutUndo();
var controller = go.AddComponent<AdvScreenController>();
var cso = new UnityEditor.SerializedObject(controller);
cso.FindProperty("scenario").objectReferenceValue = scenario;
cso.ApplyModifiedPropertiesWithoutUndo();
go.AddComponent<BackToLauncherBinder>();
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, "Assets/Scenes/Verification/Adventure.unity"));

var cat = UnityEditor.AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
var catSo = new UnityEditor.SerializedObject(cat);
var entries = catSo.FindProperty("entries");
var index = -1;
for (var i = 0; i < entries.arraySize; i++) if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == "Adventure") index = i;
if (index < 0) { index = entries.arraySize; entries.arraySize++; }
var e = entries.GetArrayElementAtIndex(index);
e.FindPropertyRelative("title").stringValue = "アドベンチャー";
e.FindPropertyRelative("description").stringValue = "背景・左上の場所と時間・中央のキャラの一枚絵・下のテキストウィンドウ。キャラは登場、ジャンプ、うなずき、びっくりなど色々動く。シナリオはデータ（AdvScenario）。";
e.FindPropertyRelative("sceneName").stringValue = "Adventure";
catSo.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.EditorUtility.SetDirty(cat);
UnityEditor.AssetDatabase.SaveAssets();
var scenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
if (!scenes.Exists(x => x.path == "Assets/Scenes/Verification/Adventure.unity")) scenes.Add(new UnityEditor.EditorBuildSettingsScene("Assets/Scenes/Verification/Adventure.unity", true));
UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
log.Add("catalog=" + cat.Entries.Count + " build=" + UnityEditor.EditorBuildSettings.scenes.Length);
log.Add("issues=" + string.Join(" / ", AdvScenarioValidator.Validate(scenario)));
return string.Join(" | ", log);
