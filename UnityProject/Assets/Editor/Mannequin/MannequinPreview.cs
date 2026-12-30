using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Renders the mannequin into a contact sheet (one PNG) without touching the open scenes: each tile is a pose seen
/// from a direction, drawn in a preview scene with its own camera and lights.
/// </summary>
public static class MannequinPreview
{
    public static string RenderSheet(string path, IList<(string label, MannequinPose pose, float yaw)> tiles, int columns = 4, int tile = 360, float focusY = 0.88f, float distance = 4.4f) =>
        Render(path, tiles.Count, (n, model, bones) =>
        {
            MannequinBuilder.Apply(bones, tiles[n].pose);
            if (tiles[n].pose.Grounded)
                bones[0].localPosition += Vector3.down * MannequinBuilder.SoleHeight(bones) + Vector3.up * tiles[n].pose.Lift;
            return tiles[n].yaw;
        }, columns, tile, focusY, distance);

    /// <summary>Frames of a motion played through the Animator (as the game plays it), from the controller's clip.</summary>
    public static string RenderClip(string path, string motion, float[] times, float yaw, int columns = 4, int tile = 360)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(MannequinBuilder.Folder + "Mannequin_" + motion + ".anim");
        UnityEngine.Playables.PlayableGraph graph = default;
        try
        {
            return Render(path, times.Length, (n, model, bones) =>
            {
                if (!graph.IsValid())
                {
                    var animator = model.GetComponent<Animator>();
                    animator.enabled = true;
                    graph = UnityEngine.Playables.PlayableGraph.Create("MannequinPreview");
                    graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
                    var output = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "out", animator);
                    var play = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip);
                    // The clips carry no foot goals: foot IK would pull the feet to the origin.
                    play.SetApplyFootIK(false);
                    output.SetSourcePlayable(play);
                }
                graph.GetRootPlayable(0).SetTime(times[n]);
                graph.Evaluate();
                return yaw;
            }, columns, tile, 0.88f, 4.4f);
        }
        finally
        {
            if (graph.IsValid())
                graph.Destroy();
        }
    }

    static string Render(string path, int count, Func<int, GameObject, Transform[], float> poseTile, int columns, int tile, float focusY, float distance)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MannequinBuilder.PrefabPath);
        if (prefab == null)
            return "no prefab: build first";
        var scene = EditorSceneManager.NewPreviewScene();
        var objects = new List<Object>();
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            objects.Add(model);
            model.GetComponent<Animator>().enabled = false;
            // Several renders in one Editor frame: skin again for each, not once per frame.
            model.GetComponentInChildren<SkinnedMeshRenderer>().forceMatrixRecalculationPerRender = true;
            var bones = new Transform[MannequinModel.Bones.Length];
            for (var i = 0; i < bones.Length; i++)
                bones[i] = FindDeep(model.transform, MannequinModel.Bones[i].Name);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            objects.Add(floor);
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.rotation = Quaternion.Euler(90, 0, 0);
            floor.transform.localScale = Vector3.one * 6f;
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            floorMat.SetColor("_BaseColor", new Color(0.32f, 0.34f, 0.38f));
            objects.Add(floorMat);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            var key = new GameObject("Key").AddComponent<Light>();
            objects.Add(key.gameObject);
            SceneManager.MoveGameObjectToScene(key.gameObject, scene);
            key.type = LightType.Directional;
            key.intensity = 1.3f;
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(40, -35, 0);
            var fill = new GameObject("Fill").AddComponent<Light>();
            objects.Add(fill.gameObject);
            SceneManager.MoveGameObjectToScene(fill.gameObject, scene);
            fill.type = LightType.Directional;
            fill.intensity = 0.45f;
            fill.color = new Color(0.75f, 0.85f, 1f);
            fill.transform.rotation = Quaternion.Euler(20, 150, 0);

            var cam = new GameObject("Camera").AddComponent<Camera>();
            objects.Add(cam.gameObject);
            SceneManager.MoveGameObjectToScene(cam.gameObject, scene);
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.18f, 0.2f, 0.24f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.cameraType = CameraType.Game;

            var rows = Mathf.CeilToInt(count / (float)columns);
            var sheet = new Texture2D(columns * tile, rows * tile, TextureFormat.RGB24, false);
            var rt = RenderTexture.GetTemporary(tile, tile, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            var read = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            for (var n = 0; n < count; n++)
            {
                var yaw = poseTile(n, model, bones);
                var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                cam.transform.position = new Vector3(0, focusY, 0) + dir * distance + Vector3.up * 0.08f * distance;
                cam.transform.LookAt(new Vector3(0, focusY, 0));
                cam.Render();
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
                read.Apply();
                var x = n % columns * tile;
                var y = (rows - 1 - n / columns) * tile;
                sheet.SetPixels(x, y, tile, tile, read.GetPixels());
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            Object.DestroyImmediate(read);
            return Path.GetFullPath(path);
        }
        finally
        {
            foreach (var o in objects)
                if (o)
                    Object.DestroyImmediate(o);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name)
            return t;
        foreach (Transform child in t)
        {
            var found = FindDeep(child, name);
            if (found)
                return found;
        }
        return null;
    }

    /// <summary>The standard check: T-pose and rest from four sides, then stress poses.</summary>
    public static string RenderChecks(string path)
    {
        var tiles = new List<(string, MannequinPose, float)>();
        foreach (var yaw in new[] { 0f, 45f, 90f, 180f })
            tiles.Add(("T", new MannequinPose(), yaw));
        foreach (var yaw in new[] { 0f, 45f, 90f, 180f })
            tiles.Add(("rest", MannequinMotions.Standing(), yaw));
        var elbow = MannequinMotions.Standing().Both("LowerArm", 0, 80, 0);
        var knee = MannequinMotions.Standing();
        knee.Rotate("LeftUpperLeg", -80, 0, 0).Rotate("LeftLowerLeg", 90, 0, 0);
        tiles.Add(("elbow", elbow, 30f));
        tiles.Add(("knee", knee, 60f));
        tiles.Add(("wave", MannequinMotions.Wave(1.2f), 20f));
        tiles.Add(("jump", MannequinMotions.Jump(0.3f), 60f));
        return RenderSheet(path, tiles);
    }
}
