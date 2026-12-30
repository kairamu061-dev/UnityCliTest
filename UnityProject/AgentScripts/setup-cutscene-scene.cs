// Builds the cutscene: a Timeline asset (camera shots, two mannequins' motions and moves, captions, fades), the
// Cutscene scene that plays it, its home-screen entry (ストーリー tab) and the build list. Out of Play Mode only.
using UnityEngine;
using UnityEngine.Timeline;
using UnityEditor;
var log = new System.Collections.Generic.List<string>();
const string folder = "Assets/Data/Cutscene/";
var speed = MannequinBuilder.MeasureWalkSpeed();
log.Add("walk speed " + speed.ToString("0.000"));

Material Lit(string path, Color c, float smooth, float metal = 0f)
{
    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
    if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
    m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
    EditorUtility.SetDirty(m);
    return m;
}
var soraMat = Lit(folder + "Sora.mat", new Color(0.86f, 0.78f, 0.68f), 0.55f);
var kuroMat = Lit(folder + "Kuro.mat", new Color(0.13f, 0.13f, 0.15f), 0.75f);
var floorMat = Lit(folder + "Ground.mat", new Color(0.2f, 0.21f, 0.25f), 0.25f);
var propMat = Lit(folder + "Props.mat", new Color(0.32f, 0.34f, 0.4f), 0.4f);
var lampMat = Lit(folder + "Lamp.mat", new Color(1f, 0.85f, 0.55f), 0.6f);
lampMat.EnableKeyword("_EMISSION"); lampMat.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.45f) * 2.5f);
lampMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

// ---- Scene ----
UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
var ps = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
var uxml = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/Cutscene/CutsceneScreen.uxml");
var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MannequinBuilder.PrefabPath);
var clips = new System.Collections.Generic.Dictionary<string, AnimationClip>();
foreach (var m in MannequinBuilder.Motions) clips[m.name] = AssetDatabase.LoadAssetAtPath<AnimationClip>(MannequinBuilder.Folder + "Mannequin_" + m.name + ".anim");

var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
var cam = camGo.AddComponent<Camera>();
cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.11f, 0.16f);
cam.fieldOfView = 30f; cam.nearClipPlane = 0.05f;
camGo.AddComponent<AudioListener>();
var key = new GameObject("Key Light").AddComponent<Light>();
key.type = LightType.Directional; key.intensity = 1.2f; key.color = new Color(1f, 0.93f, 0.82f);
key.shadows = LightShadows.Soft; key.shadowStrength = 0.8f;
key.transform.rotation = Quaternion.Euler(34, 38, 0);
var rim = new GameObject("Rim Light").AddComponent<Light>();
rim.type = LightType.Directional; rim.intensity = 0.75f; rim.color = new Color(0.55f, 0.7f, 1f); rim.shadows = LightShadows.None;
rim.transform.rotation = Quaternion.Euler(20, 210, 0);
RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
RenderSettings.ambientSkyColor = new Color(0.4f, 0.44f, 0.56f);
RenderSettings.ambientEquatorColor = new Color(0.3f, 0.28f, 0.3f);
RenderSettings.ambientGroundColor = new Color(0.12f, 0.12f, 0.14f);
RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = cam.backgroundColor;
RenderSettings.fogStartDistance = 7f; RenderSettings.fogEndDistance = 18f;

GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, Transform parent = null)
{
    var g = GameObject.CreatePrimitive(type); g.name = name;
    g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
    g.GetComponent<Renderer>().sharedMaterial = mat;
    Object.DestroyImmediate(g.GetComponent<Collider>());
    return g;
}
var set = new GameObject("Set").transform;
// The ground sits 3 cm under the paving: two faces at the same height flicker (z-fighting).
Prim(PrimitiveType.Plane, "Ground", new Vector3(0, -0.03f, 0), new Vector3(5, 1, 5), floorMat, set);
// A plaza: paving in a square, two lamp posts, a bench and low planters.
Prim(PrimitiveType.Cube, "Paving", new Vector3(0, -0.005f, 1.5f), new Vector3(7f, 0.01f, 9f), propMat, set);
foreach (var x in new[] { -2.6f, 2.6f })
{
    var lamp = new GameObject("Lamp").transform; lamp.SetParent(set, false); lamp.localPosition = new Vector3(x, 0, 2.2f);
    Prim(PrimitiveType.Cylinder, "Post", new Vector3(0, 1.4f, 0), new Vector3(0.08f, 1.4f, 0.08f), propMat, lamp);
    Prim(PrimitiveType.Sphere, "Globe", new Vector3(0, 2.9f, 0), Vector3.one * 0.32f, lampMat, lamp);
    var l = new GameObject("Glow").AddComponent<Light>(); l.transform.SetParent(lamp, false); l.transform.localPosition = new Vector3(0, 2.9f, 0);
    l.type = LightType.Point; l.range = 4.5f; l.intensity = 1.6f; l.color = new Color(1f, 0.8f, 0.5f);
}
var bench = new GameObject("Bench").transform; bench.SetParent(set, false); bench.localPosition = new Vector3(1.6f, 0, 3.4f);
Prim(PrimitiveType.Cube, "Seat", new Vector3(0, 0.45f, 0), new Vector3(1.6f, 0.08f, 0.45f), propMat, bench);
Prim(PrimitiveType.Cube, "Back", new Vector3(0, 0.8f, 0.2f), new Vector3(1.6f, 0.5f, 0.06f), propMat, bench);
foreach (var x in new[] { -0.7f, 0.7f }) Prim(PrimitiveType.Cube, "Leg", new Vector3(x, 0.22f, 0), new Vector3(0.08f, 0.45f, 0.4f), propMat, bench);
foreach (var x in new[] { -3.3f, 3.3f }) Prim(PrimitiveType.Cube, "Planter", new Vector3(x, 0.25f, -0.5f), new Vector3(0.6f, 0.5f, 3.5f), propMat, set);

(Transform root, Animator animator) Actor(string name, Material mat, Vector3 pos, float yaw)
{
    var root = new GameObject(name).transform;
    root.position = pos; root.rotation = Quaternion.Euler(0, yaw, 0);
    var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
    model.transform.SetParent(root, false);
    model.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial = mat;
    // Only the Timeline moves it: without its own controller, nothing plays over a paused cutscene.
    model.GetComponent<Animator>().runtimeAnimatorController = null;
    return (root, model.GetComponent<Animator>());
}
var sora = Actor("Sora", soraMat, new Vector3(-4.2f, 0, 0), 90f);
var kuro = Actor("Kuro", kuroMat, new Vector3(0.9f, 0, 0), 90f);

// ---- Timeline ----
var path = folder + "Meeting.playable";
AssetDatabase.DeleteAsset(path);
var tl = ScriptableObject.CreateInstance<TimelineAsset>();
AssetDatabase.CreateAsset(tl, path);
tl.editorSettings.frameRate = 60;

var camTrack = tl.CreateTrack<CameraShotTrack>(null, "Camera");
void Shot(string name, double start, double end, Vector3 fp, Vector3 fl, Vector3 tp, Vector3 tlook, float fov0, float fov1)
{
    var c = camTrack.CreateClip<CameraShotClip>(); c.displayName = name; c.start = start; c.duration = end - start;
    var a = (CameraShotClip)c.asset; a.fromPosition = fp; a.fromLookAt = fl; a.toPosition = tp; a.toLookAt = tlook; a.fromFov = fov0; a.toFov = fov1;
}
ActorMoveTrack MoveTrack(string name) => tl.CreateTrack<ActorMoveTrack>(null, name);
void Move(ActorMoveTrack track, string name, double start, double end, Vector3 from, Vector3 to, float yaw0, float yaw1, bool linear)
{
    var c = track.CreateClip<ActorMoveClip>(); c.displayName = name; c.start = start; c.duration = end - start;
    var a = (ActorMoveClip)c.asset; a.from = from; a.to = to; a.fromYaw = yaw0; a.toYaw = yaw1; a.linear = linear;
}
const double blend = 0.25;
void Motions(string trackName, Animator target, params (string motion, double start)[] steps)
{
    var track = tl.CreateTrack<AnimationTrack>(null, trackName);
    track.trackOffset = TrackOffset.ApplySceneOffsets;
    TimelineClip previous = null;
    for (var i = 0; i < steps.Length; i++)
    {
        var c = track.CreateClip(clips[steps[i].motion]);
        c.displayName = steps[i].motion;
        c.start = steps[i].start;
        var end = i + 1 < steps.Length ? steps[i + 1].start + blend : 0;
        c.duration = i + 1 < steps.Length ? end - c.start : System.Math.Max(0.5, tEnd - c.start);
        var asset = (AnimationPlayableAsset)c.asset;
        asset.applyFootIK = false; // the clips have no foot goals
        asset.removeStartOffset = false;
        if (previous != null) { previous.blendOutDuration = blend; c.blendInDuration = blend; }
        previous = c;
    }
    bindings.Add((track, target));
}
var bindings = new System.Collections.Generic.List<(TrackAsset, Object)>();

// Timing: walking takes distance / speed, so the planted foot stays put.
var walkIn = new Vector3(-4.2f, 0, 0); var standSora = new Vector3(-0.9f, 0, 0); var standKuro = new Vector3(0.9f, 0, 0);
double tA = 0.3 + Vector3.Distance(walkIn, standSora) / speed; // Sora arrives
double tWave = tA + 0.2, t3 = tWave + 2.6, tTurn = t3 + 0.2, tJump = tTurn + 0.7, t4 = tJump + 1.7;
double tBow = t4 + 0.2, t5 = tBow + 3.3, tTurnAway = t5 + 0.2, tWalkOff = tTurnAway + 0.6;
var endSora = new Vector3(-0.4f, 0, 6f); var endKuro = new Vector3(0.4f, 0, 6f);
double walkOff = Vector3.Distance(standSora, endSora) / speed, tStop = tWalkOff + walkOff;
double tFadeOut = tStop - 1.4, tTitle = tStop + 0.5, tEnd = tTitle + 1.8;
var yawOffSora = Mathf.Atan2(endSora.x - standSora.x, endSora.z - standSora.z) * Mathf.Rad2Deg;
var yawOffKuro = Mathf.Atan2(endKuro.x - standKuro.x, endKuro.z - standKuro.z) * Mathf.Rad2Deg;

// Shots.
Shot("1 広場（引き）", 0, tA, new Vector3(-2.8f, 1.5f, -6.2f), new Vector3(-2.3f, 0.95f, 0), new Vector3(-1.2f, 1.4f, -5.4f), new Vector3(-0.5f, 0.95f, 0), 30, 30);
Shot("2 ソラ（寄り）", tA, t3, new Vector3(0.75f, 1.4f, -1.75f), new Vector3(-0.9f, 1.12f, 0), new Vector3(0.55f, 1.4f, -1.5f), new Vector3(-0.9f, 1.18f, 0), 32, 30);
Shot("3 ソラの肩越しにクロ", t3, t4, new Vector3(-2.75f, 1.55f, -1.2f), new Vector3(0.9f, 1.25f, 0), new Vector3(-2.6f, 1.55f, -1.12f), new Vector3(0.9f, 1.3f, 0), 33, 30);
Shot("4 ふたり（横から）", t4, t5, new Vector3(0, 1.15f, -3.6f), new Vector3(0, 0.95f, 0), new Vector3(0, 1.1f, -3.1f), new Vector3(0, 0.95f, 0), 32, 32);
Shot("5 歩き去る（クレーン）", t5, tEnd, new Vector3(2.4f, 0.85f, -3.0f), new Vector3(0, 1.05f, 0.8f), new Vector3(0, 3.0f, -5.4f), new Vector3(0, 0.5f, 5.5f), 32, 36);

// Moves.
var soraMove = MoveTrack("Sora Move");
Move(soraMove, "歩いてくる", 0.3, tA, walkIn, standSora, 90, 90, true);
Move(soraMove, "向きを変える", tTurnAway, tWalkOff, standSora, standSora, 90, yawOffSora, false);
Move(soraMove, "歩き去る", tWalkOff, tStop, standSora, endSora, yawOffSora, yawOffSora, true);
bindings.Add((soraMove, sora.root));
var kuroMove = MoveTrack("Kuro Move");
Move(kuroMove, "待っている", 0, tTurn, standKuro, standKuro, 90, 90, false);
Move(kuroMove, "振り向く", tTurn, tTurn + 0.6, standKuro, standKuro, 90, 270, false);
Move(kuroMove, "向きを変える", tTurnAway, tWalkOff, standKuro, standKuro, 270, 360 + yawOffKuro, false);
Move(kuroMove, "歩き去る", tWalkOff, tStop, standKuro, endKuro, yawOffKuro, yawOffKuro, true);
bindings.Add((kuroMove, kuro.root));

// Motions.
Motions("Sora Motion", sora.animator, ("Walk", 0), ("Idle", tA), ("Wave", tWave), ("Idle", tWave + 2.45), ("Bow", tBow), ("Idle", tBow + 2.3), ("Walk", tWalkOff - 0.1), ("Idle", tStop));
Motions("Kuro Motion", kuro.animator, ("Idle", 0), ("Jump", tJump), ("Idle", tJump + 1.4), ("Bow", tBow + 0.15), ("Idle", tBow + 2.45), ("Walk", tWalkOff - 0.1), ("Idle", tStop));

// Captions and fades.
var captions = tl.CreateTrack<CaptionTrack>(null, "Captions");
void Caption(double start, double end, string speaker, string text, CaptionStyle style)
{
    var c = captions.CreateClip<CaptionClip>(); c.displayName = (speaker ?? "") + " " + text; c.start = start; c.duration = end - start;
    var a = (CaptionClip)c.asset; a.speaker = speaker; a.text = text; a.style = style;
}
Caption(0.6, tA - 0.2, null, "放課後の広場", CaptionStyle.Place);
Caption(tWave + 0.2, t3 - 0.1, "ソラ", "おーい、クロ！", CaptionStyle.Line);
Caption(tJump, t4 - 0.1, "クロ", "あっ、ソラ！", CaptionStyle.Line);
Caption(tBow, tBow + 1.4, "ソラ", "おまたせ！", CaptionStyle.Line);
Caption(tBow + 1.5, t5 - 0.05, "クロ", "ううん、いま来たところ", CaptionStyle.Line);
Caption(tTitle, tEnd, null, "おしまい", CaptionStyle.Title);
var fades = tl.CreateTrack<FadeTrack>(null, "Fade");
void Fade(double start, double end, float from, float to) { var c = fades.CreateClip<FadeClip>(); c.displayName = from > to ? "フェードイン" : "フェードアウト"; c.start = start; c.duration = end - start; var a = (FadeClip)c.asset; a.from = from; a.to = to; }
Fade(0, 1.2, 1, 0);
Fade(tFadeOut, tStop + 0.2, 0, 1);
EditorUtility.SetDirty(tl);
AssetDatabase.SaveAssets();

// Director and UI.
var directorGo = new GameObject("Cutscene");
var director = directorGo.AddComponent<UnityEngine.Playables.PlayableDirector>();
director.playableAsset = tl;
director.playOnAwake = false;
director.extrapolationMode = UnityEngine.Playables.DirectorWrapMode.Hold;
var ui = new GameObject("CutsceneUI");
var panel = ui.AddComponent<UnityEngine.UIElements.PanelRenderer>();
var so = new SerializedObject(panel);
so.FindProperty("m_PanelSettings").objectReferenceValue = ps;
so.FindProperty("sourceAsset").objectReferenceValue = uxml;
so.ApplyModifiedPropertiesWithoutUndo();
var screen = ui.AddComponent<CutsceneScreen>();
var sso = new SerializedObject(screen);
sso.FindProperty("director").objectReferenceValue = director;
sso.ApplyModifiedPropertiesWithoutUndo();
ui.AddComponent<BackToLauncherBinder>();
director.SetGenericBinding(camTrack, cam);
director.SetGenericBinding(captions, screen);
director.SetGenericBinding(fades, screen);
foreach (var (track, target) in bindings) director.SetGenericBinding(track, target);
director.time = 0; director.Evaluate();
var scenePath = "Assets/Scenes/Verification/Cutscene.unity";
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, scenePath));
log.Add($"duration {tl.duration:0.00}s: arrive {tA:0.00}, wave {tWave:0.00}, shot3 {t3:0.00}, shot4 {t4:0.00}, shot5 {t5:0.00}, walk off {tWalkOff:0.00}-{tStop:0.00}");

// Catalog and build list.
var cat = AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
var catSo = new SerializedObject(cat);
var entries = catSo.FindProperty("entries");
var index = -1;
for (var i = 0; i < entries.arraySize; i++) if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == "Cutscene") index = i;
if (index < 0) { index = entries.arraySize; entries.arraySize++; }
var e = entries.GetArrayElementAtIndex(index);
e.FindPropertyRelative("title").stringValue = "カットシーン";
e.FindPropertyRelative("description").stringValue = "マネキン 2 体の短い待ち合わせシーン。Timeline でカメラのカット・キャラの移動とモーション・セリフ・フェードを並べた。";
e.FindPropertyRelative("sceneName").stringValue = "Cutscene";
e.FindPropertyRelative("tab").enumValueIndex = (int)HomeTab.Story;
catSo.ApplyModifiedPropertiesWithoutUndo();
EditorUtility.SetDirty(cat);
AssetDatabase.SaveAssets();
var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
if (!scenes.Exists(x => x.path == scenePath)) scenes.Add(new EditorBuildSettingsScene(scenePath, true));
EditorBuildSettings.scenes = scenes.ToArray();
log.Add("catalog=" + cat.Entries.Count + " build=" + EditorBuildSettings.scenes.Length);
return string.Join("\n", log);
