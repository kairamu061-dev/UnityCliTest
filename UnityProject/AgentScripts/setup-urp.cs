var log = new System.Collections.Generic.List<string>();
var dataPath = "Assets/Settings/URP/UniversalRenderer.asset";
var assetPath = "Assets/Settings/URP/UniversalRP.asset";
var data = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>(dataPath);
if (!data) { data = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.UniversalRendererData>(); UnityEditor.AssetDatabase.CreateAsset(data, dataPath); }
var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(assetPath);
if (!asset) { asset = UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset.Create(data); UnityEditor.AssetDatabase.CreateAsset(asset, assetPath); }
UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = asset;
var current = UnityEngine.QualitySettings.GetQualityLevel();
for (var i = 0; i < UnityEngine.QualitySettings.names.Length; i++) { UnityEngine.QualitySettings.SetQualityLevel(i, false); UnityEngine.QualitySettings.renderPipeline = null; }
UnityEngine.QualitySettings.SetQualityLevel(current, false);
UnityEditor.AssetDatabase.SaveAssets();
log.Add("pipeline=" + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.GetType().Name);

// Built-in particle material -> URP particle material in the FX scene.
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Verification/UiFxLayering.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
var urpParticles = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
foreach (var name in new[] { "World FX Front", "World FX Behind" })
    UnityEngine.GameObject.Find(name).GetComponent<UnityEngine.ParticleSystemRenderer>().sharedMaterial = urpParticles;
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
log.Add("fx scene saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene) + " urpParticles=" + (urpParticles != null));
UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Launcher.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
return string.Join(" | ", log);
