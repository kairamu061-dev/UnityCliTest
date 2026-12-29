var log = new System.Collections.Generic.List<string>();
var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
var pr = typeof(UnityEngine.UIElements.PanelRenderer);

UnityEngine.AnimationCurve Keys(params float[] tv)
{
    var keys = new UnityEngine.Keyframe[tv.Length / 2];
    for (var i = 0; i < keys.Length; i++) keys[i] = new UnityEngine.Keyframe(tv[i * 2], tv[i * 2 + 1]);
    var c = new UnityEngine.AnimationCurve(keys);
    for (var i = 0; i < keys.Length; i++) UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c, i, UnityEditor.AnimationUtility.TangentMode.ClampedAuto);
    for (var i = 0; i < keys.Length; i++) UnityEditor.AnimationUtility.SetKeyRightTangentMode(c, i, UnityEditor.AnimationUtility.TangentMode.ClampedAuto);
    return c;
}
void Set(UnityEngine.AnimationClip clip, string property, UnityEngine.AnimationCurve curve) =>
    UnityEditor.AnimationUtility.SetEditorCurve(clip, UnityEditor.EditorCurveBinding.FloatCurve("", pr, property), curve);

// ---- UIAnimationClips (curves are relative to the element the clip is applied to) ----
System.Type factory = null;
foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "UnityEditor.UIToolkitAuthoringModule") factory = a.GetType("Unity.UIToolkit.Editor.Utilities.UIAnimationClipFactory");
var innerProp = typeof(UnityEngine.UIElements.UIAnimationClip).GetProperty("animationClip", flags);
UnityEngine.AnimationClip UiClip(string name)
{
    var path = "Assets/UI/UiAnimation/Clips/" + name + ".asset";
    var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.UIAnimationClip>(path);
    if (!clip) clip = (UnityEngine.UIElements.UIAnimationClip)factory.GetMethod("CreateNewAsset", flags).Invoke(null, new object[] { path });
    var inner = (UnityEngine.AnimationClip)innerProp.GetValue(clip);
    inner.ClearCurves();
    UnityEditor.EditorUtility.SetDirty(clip);
    return inner;
}
var spin = UiClip("BadgeSpin");
Set(spin, "Rotate", UnityEngine.AnimationCurve.Linear(0, 0, 1, 360));
var pulse = UiClip("BadgePulse");
Set(pulse, "Scale.x", Keys(0, 1, 1, 1.18f)); Set(pulse, "Scale.y", Keys(0, 1, 1, 1.18f)); Set(pulse, "Opacity", Keys(0, 1, 1, 0.75f));
var floatClip = UiClip("BadgeFloat");
Set(floatClip, "Translate.y.value", Keys(0, 0, 1, -18));
log.Add("uiclips ok");

// ---- AnimationClips for the Animator (paths are #name segments from the panel root) ----
const string icon = "#screen/#card-animator/#reward-stage/#reward-icon/";
const string glow = "#screen/#card-animator/#reward-stage/#reward-glow/";
UnityEngine.AnimationClip AnimClip(string name, bool loop)
{
    var path = "Assets/UI/UiAnimation/Animator/" + name + ".anim";
    var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>(path);
    if (!clip) { clip = new UnityEngine.AnimationClip { frameRate = 60 }; UnityEditor.AssetDatabase.CreateAsset(clip, path); }
    clip.ClearCurves();
    var settings = UnityEditor.AnimationUtility.GetAnimationClipSettings(clip);
    settings.loopTime = loop;
    UnityEditor.AnimationUtility.SetAnimationClipSettings(clip, settings);
    return clip;
}
var idle = AnimClip("RewardIdle", true);
Set(idle, icon + "Translate.y.value", Keys(0, 0, 0.6f, -14, 1.2f, 0));
Set(idle, icon + "Scale.x", Keys(0, 1, 1.2f, 1)); Set(idle, icon + "Scale.y", Keys(0, 1, 1.2f, 1)); Set(idle, icon + "Rotate", Keys(0, 0, 1.2f, 0));
Set(idle, glow + "Opacity", Keys(0, 0.35f, 0.6f, 0.75f, 1.2f, 0.35f));
Set(idle, glow + "Scale.x", Keys(0, 1, 0.6f, 1.12f, 1.2f, 1)); Set(idle, glow + "Scale.y", Keys(0, 1, 0.6f, 1.12f, 1.2f, 1));
var claim = AnimClip("RewardClaim", false);
Set(claim, icon + "Translate.y.value", Keys(0, 0, 0.15f, -30, 0.7f, 0));
Set(claim, icon + "Scale.x", Keys(0, 1, 0.15f, 1.35f, 0.35f, 0.95f, 0.7f, 1)); Set(claim, icon + "Scale.y", Keys(0, 1, 0.15f, 1.35f, 0.35f, 0.95f, 0.7f, 1));
Set(claim, icon + "Rotate", Keys(0, 0, 0.15f, -12, 0.35f, 10, 0.7f, 0));
Set(claim, glow + "Opacity", Keys(0, 0.4f, 0.15f, 1, 0.7f, 0.35f));
Set(claim, glow + "Scale.x", Keys(0, 1, 0.15f, 1.6f, 0.7f, 1)); Set(claim, glow + "Scale.y", Keys(0, 1, 0.15f, 1.6f, 0.7f, 1));
UnityEditor.EditorUtility.SetDirty(idle); UnityEditor.EditorUtility.SetDirty(claim);

var controllerPath = "Assets/UI/UiAnimation/Animator/RewardBox.controller";
UnityEditor.AssetDatabase.DeleteAsset(controllerPath);
var controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
controller.AddParameter("Claim", UnityEngine.AnimatorControllerParameterType.Trigger);
var sm = controller.layers[0].stateMachine;
var idleState = sm.AddState("Idle"); idleState.motion = idle;
var claimState = sm.AddState("Claim"); claimState.motion = claim;
sm.defaultState = idleState;
var toClaim = idleState.AddTransition(claimState); toClaim.hasExitTime = false; toClaim.duration = 0.05f; toClaim.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Claim");
var again = claimState.AddTransition(claimState); again.hasExitTime = false; again.duration = 0.05f; again.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Claim");
var back = claimState.AddTransition(idleState); back.hasExitTime = true; back.exitTime = 1f; back.duration = 0.1f;
log.Add("animator ok");

// ---- Custom filter ----
var matPath = "Assets/UI/UiAnimation/Filters/WaveFilter.mat";
var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(matPath);
if (!mat) { mat = new UnityEngine.Material(UnityEngine.Shader.Find("UI/WaveFilter")); UnityEditor.AssetDatabase.CreateAsset(mat, matPath); }
var defPath = "Assets/UI/UiAnimation/Filters/WaveFilter.asset";
var def = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.FilterFunctionDefinition>(defPath);
if (!def) { def = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.UIElements.FilterFunctionDefinition>(); UnityEditor.AssetDatabase.CreateAsset(def, defPath); }
def.filterName = "wave";
def.parameters = new[]
{
    new UnityEngine.UIElements.FilterParameterDeclaration { name = "amplitude", interpolationDefaultValue = new UnityEngine.UIElements.FilterParameter(0f) },
    new UnityEngine.UIElements.FilterParameterDeclaration { name = "phase", interpolationDefaultValue = new UnityEngine.UIElements.FilterParameter(0f) },
};
def.passes = new[]
{
    new UnityEngine.UIElements.PostProcessingPass
    {
        material = mat,
        passIndex = 0,
        parameterBindings = new[]
        {
            new UnityEngine.UIElements.ParameterBinding { index = 0, name = "_Amplitude" },
            new UnityEngine.UIElements.ParameterBinding { index = 1, name = "_Phase" },
        },
    },
};
UnityEditor.EditorUtility.SetDirty(def);
UnityEditor.AssetDatabase.SaveAssets();
UnityEditor.AssetDatabase.ImportAsset("Assets/UI/UiAnimation/UiAnimation.uss", UnityEditor.ImportAssetOptions.ForceUpdate);
log.Add("filter shader=" + (mat.shader != null ? mat.shader.name : "null") + " supported=" + mat.shader.isSupported);

// ---- Scene ----
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/UiAnimation/UiAnimationScreen.uxml");
var ctrlAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(controllerPath);
var defAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.FilterFunctionDefinition>(defPath);
var camGo = new UnityEngine.GameObject("Main Camera"); camGo.tag = "MainCamera";
var cam = camGo.AddComponent<UnityEngine.Camera>(); cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = new UnityEngine.Color(0.08f, 0.086f, 0.11f);
camGo.AddComponent<UnityEngine.AudioListener>();
var go = new UnityEngine.GameObject("UiAnimationUI");
var panel = go.AddComponent<UnityEngine.UIElements.PanelRenderer>();
var so = new UnityEditor.SerializedObject(panel);
so.FindProperty("m_PanelSettings").objectReferenceValue = ps;
so.FindProperty("sourceAsset").objectReferenceValue = uxml;
so.ApplyModifiedPropertiesWithoutUndo();
var animator = go.AddComponent<UnityEngine.Animator>();
animator.runtimeAnimatorController = ctrlAsset;
var c = go.AddComponent<UiAnimationScreenController>();
var cso = new UnityEditor.SerializedObject(c);
cso.FindProperty("rewardAnimator").objectReferenceValue = animator;
cso.FindProperty("waveFilter").objectReferenceValue = defAsset;
cso.ApplyModifiedPropertiesWithoutUndo();
go.AddComponent<BackToLauncherBinder>();
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, "Assets/Scenes/Verification/UiAnimation.unity"));

// ---- Catalog and build list ----
var cat = UnityEditor.AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
var catSo = new UnityEditor.SerializedObject(cat);
var entries = catSo.FindProperty("entries");
var index = -1;
for (var i = 0; i < entries.arraySize; i++) if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == "UiAnimation") index = i;
if (index < 0) { index = entries.arraySize; entries.arraySize++; }
var e = entries.GetArrayElementAtIndex(index);
e.FindPropertyRelative("title").stringValue = "UI アニメーション機能（AnimationClip・UIAnimationClip・カスタムフィルター）";
e.FindPropertyRelative("description").stringValue = "Animator のステートマシンで UI を動かす、USS の animation-name で UIAnimationClip を再生する、自作シェーダーのフィルターを UI にかける。";
e.FindPropertyRelative("sceneName").stringValue = "UiAnimation";
catSo.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.EditorUtility.SetDirty(cat);
UnityEditor.AssetDatabase.SaveAssets();
var scenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
if (!scenes.Exists(s => s.path == "Assets/Scenes/Verification/UiAnimation.unity")) scenes.Add(new UnityEditor.EditorBuildSettingsScene("Assets/Scenes/Verification/UiAnimation.unity", true));
UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
log.Add("catalog=" + cat.Entries.Count + " build=" + UnityEditor.EditorBuildSettings.scenes.Length);
return string.Join(" | ", log);
