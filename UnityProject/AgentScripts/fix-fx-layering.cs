UnityEditor.AssetDatabase.Refresh();
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Verification/UiFxLayering.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
var log = new System.Collections.Generic.List<string>();
var matPath = "Assets/UI/UiFxLayering/ParticleToUI.mat";
var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(matPath);
if (!mat)
{
    mat = new UnityEngine.Material(UnityEngine.Shader.Find("FX/ParticleToUI"));
    mat.mainTexture = UnityEditor.AssetDatabase.GetBuiltinExtraResource<UnityEngine.Material>("Default-ParticleSystem.mat").mainTexture;
    UnityEditor.AssetDatabase.CreateAsset(mat, matPath);
}
log.Add("shader=" + mat.shader.name + " tex=" + (mat.mainTexture ? mat.mainTexture.name : "null"));
UnityEngine.GameObject.Find("Screen FX").GetComponent<UnityEngine.ParticleSystemRenderer>().sharedMaterial = mat;
var ground = UnityEngine.GameObject.Find("Ground");
if (ground) UnityEngine.Object.DestroyImmediate(ground);
var sign = UnityEngine.GameObject.Find("World Sign");
var pr = sign.GetComponent<UnityEngine.UIElements.PanelRenderer>();
pr.worldSpaceSize = new UnityEngine.Vector2(560, 300);
sign.transform.position = new UnityEngine.Vector3(2.8f, 1.4f, 0f);
sign.transform.localScale = UnityEngine.Vector3.one * 0.6f;
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene));
return string.Join(" | ", log);
