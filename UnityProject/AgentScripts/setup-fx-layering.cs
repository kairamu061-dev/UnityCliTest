var log = new System.Collections.Generic.List<string>();
// World-space Panel Settings (a panel's render mode belongs to its Panel Settings).
var wpsPath = "Assets/UI/WorldSpacePanelSettings.asset";
var wps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(wpsPath);
if (!wps) { wps = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>(); UnityEditor.AssetDatabase.CreateAsset(wps, wpsPath); }
wps.renderMode = UnityEngine.UIElements.PanelRenderMode.WorldSpace;
wps.themeStyleSheet = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>("Assets/UI/GameTheme.tss");
UnityEditor.EditorUtility.SetDirty(wps);
UnityEditor.AssetDatabase.SaveAssets();

var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
wps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(wpsPath);
var screenUxml = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/UiFxLayering/UiFxLayeringScreen.uxml");
var signUxml = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/UiFxLayering/WorldSign.uxml");
var particleMat = UnityEditor.AssetDatabase.GetBuiltinExtraResource<UnityEngine.Material>("Default-ParticleSystem.mat");
const int fxLayer = 1; // TransparentFX: only the FX camera renders it

var camGo = new UnityEngine.GameObject("Main Camera"); camGo.tag = "MainCamera";
camGo.transform.position = new UnityEngine.Vector3(0f, 1.4f, -7f);
var cam = camGo.AddComponent<UnityEngine.Camera>();
cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; cam.backgroundColor = new UnityEngine.Color(0.05f, 0.06f, 0.09f);
cam.fieldOfView = 50f; cam.cullingMask = ~(1 << fxLayer);
camGo.AddComponent<UnityEngine.AudioListener>();
var light = new UnityEngine.GameObject("Directional Light").AddComponent<UnityEngine.Light>();
light.type = UnityEngine.LightType.Directional; light.transform.rotation = UnityEngine.Quaternion.Euler(50, -30, 0);
var ground = UnityEngine.GameObject.CreatePrimitive(UnityEngine.PrimitiveType.Plane); ground.name = "Ground";
ground.transform.position = new UnityEngine.Vector3(2.5f, -0.6f, 0f);

UnityEngine.ParticleSystem MakeFx(string name, UnityEngine.Vector3 position, int layer, UnityEngine.Color a, UnityEngine.Color b, float speed, float size)
{
    var go = new UnityEngine.GameObject(name);
    go.layer = layer;
    go.transform.position = position;
    var fx = go.AddComponent<UnityEngine.ParticleSystem>();
    fx.Stop(true, UnityEngine.ParticleSystemStopBehavior.StopEmittingAndClear);
    var main = fx.main;
    main.loop = true; main.playOnAwake = true; main.duration = 2f;
    main.startLifetime = new UnityEngine.ParticleSystem.MinMaxCurve(1.0f, 1.8f);
    main.startSpeed = new UnityEngine.ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
    main.startSize = new UnityEngine.ParticleSystem.MinMaxCurve(size * 0.5f, size);
    main.startColor = new UnityEngine.ParticleSystem.MinMaxGradient(a, b);
    main.gravityModifier = 0.25f;
    main.maxParticles = 600;
    var emission = fx.emission; emission.rateOverTime = 40f;
    var shape = fx.shape; shape.shapeType = UnityEngine.ParticleSystemShapeType.Sphere; shape.radius = 0.2f;
    var col = fx.colorOverLifetime; col.enabled = true;
    var grad = new UnityEngine.Gradient();
    grad.SetKeys(new[] { new UnityEngine.GradientColorKey(UnityEngine.Color.white, 0), new UnityEngine.GradientColorKey(UnityEngine.Color.white, 1) },
                 new[] { new UnityEngine.GradientAlphaKey(1, 0), new UnityEngine.GradientAlphaKey(1, 0.6f), new UnityEngine.GradientAlphaKey(0, 1) });
    col.color = grad;
    go.GetComponent<UnityEngine.ParticleSystemRenderer>().sharedMaterial = particleMat;
    return fx;
}

// Screen FX: rendered by its own orthographic camera into a RenderTexture, far from the 3D scene.
var fxRig = new UnityEngine.Vector3(0f, -100f, 0f);
var fxCamGo = new UnityEngine.GameObject("FX Camera");
fxCamGo.transform.position = fxRig + new UnityEngine.Vector3(0, 0, -10);
var fxCam = fxCamGo.AddComponent<UnityEngine.Camera>();
fxCam.orthographic = true; fxCam.orthographicSize = 3f;
fxCam.clearFlags = UnityEngine.CameraClearFlags.SolidColor; fxCam.backgroundColor = new UnityEngine.Color(0, 0, 0, 0);
fxCam.cullingMask = 1 << fxLayer; fxCam.depth = -10;
var screenFx = MakeFx("Screen FX", fxRig, fxLayer, new UnityEngine.Color(1f, 0.8f, 0.3f), new UnityEngine.Color(1f, 0.4f, 0.65f), 3.5f, 0.35f);

// World space: a sign panel with particles in front of it (closer to the camera) and behind it.
var signGo = new UnityEngine.GameObject("World Sign");
signGo.transform.position = new UnityEngine.Vector3(2.7f, 1.4f, 0f);
var sign = signGo.AddComponent<UnityEngine.UIElements.PanelRenderer>();
var sso = new UnityEditor.SerializedObject(sign);
sso.FindProperty("m_PanelSettings").objectReferenceValue = wps;
sso.FindProperty("sourceAsset").objectReferenceValue = signUxml;
sso.ApplyModifiedPropertiesWithoutUndo();
sign.worldSpaceSizeMode = UnityEngine.UIElements.WorldSpaceSizeMode.Fixed;
sign.worldSpaceSize = new UnityEngine.Vector2(340, 220);
var front = MakeFx("World FX Front", new UnityEngine.Vector3(2.2f, 1.0f, -1.2f), 0, new UnityEngine.Color(0.4f, 0.9f, 1f), new UnityEngine.Color(0.6f, 1f, 0.7f), 2.2f, 0.3f);
var behind = MakeFx("World FX Behind", new UnityEngine.Vector3(3.2f, 1.6f, 1.2f), 0, new UnityEngine.Color(1f, 0.35f, 0.3f), new UnityEngine.Color(1f, 0.7f, 0.2f), 2.2f, 0.3f);

// Screen-space UI
var uiGo = new UnityEngine.GameObject("UiFxLayeringUI");
var panel = uiGo.AddComponent<UnityEngine.UIElements.PanelRenderer>();
var pso = new UnityEditor.SerializedObject(panel);
pso.FindProperty("m_PanelSettings").objectReferenceValue = ps;
pso.FindProperty("sourceAsset").objectReferenceValue = screenUxml;
pso.ApplyModifiedPropertiesWithoutUndo();
var c = uiGo.AddComponent<UiFxLayeringController>();
var cso = new UnityEditor.SerializedObject(c);
cso.FindProperty("fxCamera").objectReferenceValue = fxCam;
cso.FindProperty("screenFx").objectReferenceValue = screenFx;
cso.FindProperty("worldFxFront").objectReferenceValue = front;
cso.FindProperty("worldFxBehind").objectReferenceValue = behind;
cso.ApplyModifiedPropertiesWithoutUndo();
uiGo.AddComponent<BackToLauncherBinder>();
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, "Assets/Scenes/Verification/UiFxLayering.unity"));

var cat = UnityEditor.AssetDatabase.LoadAssetAtPath<SceneCatalog>("Assets/Settings/SceneCatalog.asset");
var catSo = new UnityEditor.SerializedObject(cat);
var entries = catSo.FindProperty("entries");
var index = -1;
for (var i = 0; i < entries.arraySize; i++) if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == "UiFxLayering") index = i;
if (index < 0) { index = entries.arraySize; entries.arraySize++; }
var e = entries.GetArrayElementAtIndex(index);
e.FindPropertyRelative("title").stringValue = "エフェクトの重ね方（ParticleSystem × UI Toolkit）";
e.FindPropertyRelative("description").stringValue = "RenderTexture 経由で UI と UI の間に ParticleSystem を表示する。ワールドスペースの UI 看板の手前と奥にパーティクルを置いて前後関係を見る。";
e.FindPropertyRelative("sceneName").stringValue = "UiFxLayering";
catSo.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.EditorUtility.SetDirty(cat);
UnityEditor.AssetDatabase.SaveAssets();
var scenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
if (!scenes.Exists(s => s.path == "Assets/Scenes/Verification/UiFxLayering.unity")) scenes.Add(new UnityEditor.EditorBuildSettingsScene("Assets/Scenes/Verification/UiFxLayering.unity", true));
UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
log.Add("catalog=" + cat.Entries.Count + " build=" + UnityEditor.EditorBuildSettings.scenes.Length + " wps=" + wps.renderMode);
return string.Join(" | ", log);
