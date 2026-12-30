using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the mannequin's assets from <see cref="MannequinModel"/>: the skinned mesh, a Humanoid avatar, a material,
/// the motions (as Humanoid muscle clips, so any Humanoid character can play them), an Animator Controller and the
/// prefab. Everything is saved under <see cref="Folder"/>; building again replaces it.
/// </summary>
public static class MannequinBuilder
{
    public const string Folder = "Assets/Data/Mannequin/";
    public const string PrefabPath = Folder + "Mannequin.prefab";
    public const string ControllerPath = Folder + "Mannequin.controller";
    public const float Cell = 0.0085f;

    /// <summary>The motions: name, length (s), looping, and the pose at a time.</summary>
    public static readonly (string name, float length, bool loop, Func<float, MannequinPose> pose)[] Motions =
    {
        ("Idle", 4f, true, MannequinMotions.Idle),
        ("Walk", MannequinMotions.WalkLength, true, MannequinMotions.Walk),
        ("Wave", 2.6f, false, MannequinMotions.Wave),
        ("Bow", 2.4f, false, MannequinMotions.Bow),
        ("Jump", 1.5f, false, MannequinMotions.Jump),
    };

    [MenuItem("Tools/Mannequin/Build Assets")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build()
    {
        var log = new List<string>();
        Directory.CreateDirectory(Folder);
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var rig = CreateRig(out var bones);
        try
        {
            // Mesh.
            var mesh = MannequinModel.BuildMesh(Cell, bones, rig.transform);
            log.Add($"mesh {mesh.vertexCount} vertices, {mesh.triangles.Length / 3} triangles, flipped {MannequinModel.LastFlipped}, {watch.ElapsedMilliseconds} ms");
            mesh = SaveAsset(mesh, Folder + "MannequinMesh.asset");

            // Avatar.
            var avatar = BuildAvatar(rig);
            log.Add($"avatar valid {avatar.isValid}, human {avatar.isHuman}");
            avatar = SaveAsset(avatar, Folder + "MannequinAvatar.asset");

            // Material.
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Mannequin.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, Folder + "Mannequin.mat");
            }
            material.SetColor("_BaseColor", new Color(0.86f, 0.78f, 0.68f));
            material.SetFloat("_Smoothness", 0.55f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);

            // Clips and controller.
            var clips = new List<AnimationClip>();
            foreach (var motion in Motions)
                clips.Add(SaveAsset(BuildClip(rig, bones, avatar, motion.name, motion.length, motion.loop, motion.pose), Folder + "Mannequin_" + motion.name + ".anim"));
            var controller = BuildController(clips);
            log.Add($"clips {string.Join(", ", clips.Select(c => c.name + " " + c.length.ToString("0.0") + "s"))}");

            // The prefab is imported as it is saved: write the mesh and clips to disk first, or it can load without its mesh.
            AssetDatabase.SaveAssets();
            // Building the clips posed the rig: back to the T-pose for the prefab.
            Apply(bones, new MannequinPose());

            // Prefab: the rig with the skinned body and an Animator.
            var body = new GameObject("Body");
            body.transform.SetParent(rig.transform, false);
            var skin = body.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = bones[0];
            skin.sharedMaterial = material;
            skin.updateWhenOffscreen = false;
            skin.localBounds = new Bounds(new Vector3(0, -0.05f, 0), new Vector3(2f, 2.2f, 1.2f));
            var animator = rig.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(rig, PrefabPath);
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);
            log.Add("prefab " + PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(rig);
        }
        AssetDatabase.SaveAssets();
        log.Add($"total {watch.ElapsedMilliseconds} ms");
        return string.Join("\n", log);
    }

    /// <summary>The bone hierarchy in T-pose, under a root named Mannequin. In a preview scene, not in any open scene.</summary>
    static UnityEngine.SceneManagement.Scene s_RigScene;

    public static GameObject CreateRig(out Transform[] bones)
    {
        // In a preview scene of its own, so the open scenes are not changed.
        if (!s_RigScene.IsValid())
            s_RigScene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Mannequin");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, s_RigScene);
        var model = MannequinModel.Bones;
        bones = new Transform[model.Length];
        for (var i = 0; i < model.Length; i++)
        {
            var t = new GameObject(model[i].Name).transform;
            t.SetParent(model[i].Parent < 0 ? root.transform : bones[model[i].Parent], false);
            t.position = model[i].Position;
            bones[i] = t;
        }
        return root;
    }

    static Avatar BuildAvatar(GameObject rig)
    {
        var human = MannequinModel.Bones.Select(b => new HumanBone
        {
            boneName = b.Name,
            humanName = HumanTrait.BoneName[(int)b.Human],
            limit = new HumanLimit { useDefaultValues = true },
        }).ToArray();
        var skeleton = rig.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
        {
            name = t.name,
            position = t.localPosition,
            rotation = t.localRotation,
            scale = t.localScale,
        }).ToArray();
        var description = new HumanDescription
        {
            human = human,
            skeleton = skeleton,
            upperArmTwist = 0.5f,
            lowerArmTwist = 0.5f,
            upperLegTwist = 0.5f,
            lowerLegTwist = 0.5f,
            armStretch = 0.05f,
            legStretch = 0.05f,
            feetSpacing = 0f,
            hasTranslationDoF = false,
        };
        var avatar = AvatarBuilder.BuildHumanAvatar(rig, description);
        avatar.name = "MannequinAvatar";
        return avatar;
    }

    /// <summary>Puts a pose on the rig: bone rotations from the T-pose, and the hips' offset.</summary>
    public static void Apply(Transform[] bones, MannequinPose pose)
    {
        for (var i = 0; i < bones.Length; i++)
        {
            bones[i].localPosition = MannequinModel.Bones[i].Parent < 0
                ? MannequinModel.Bones[i].Position
                : MannequinModel.Bones[i].Position - MannequinModel.Bones[MannequinModel.Bones[i].Parent].Position;
            bones[i].localRotation = pose.Rotation(i);
        }
        bones[0].localPosition += pose.HipsOffset;
    }

    static readonly int[] SoleBones = { MannequinModel.BoneIndex("LeftFoot"), MannequinModel.BoneIndex("RightFoot"), MannequinModel.BoneIndex("LeftToes"), MannequinModel.BoneIndex("RightToes") };

    /// <summary>
    /// How fast the walk moves over the ground (m/s): the planted foot slides backwards under the in-place body at
    /// this speed, so moving the body forwards at it keeps that foot still.
    /// </summary>
    public static float MeasureWalkSpeed()
    {
        var rig = CreateRig(out var bones);
        try
        {
            const int frames = 66;
            var dt = MannequinMotions.WalkLength / frames;
            var speeds = new List<float>();
            int[] feet = { MannequinModel.BoneIndex("LeftFoot"), MannequinModel.BoneIndex("RightFoot") };
            var previous = new Vector3[2];
            var planted = -1;
            for (var f = 0; f <= frames; f++)
            {
                Apply(bones, MannequinMotions.Walk(f * dt));
                bones[0].localPosition += Vector3.down * SoleHeight(bones);
                var now = new[] { bones[feet[0]].position, bones[feet[1]].position };
                // The planted foot is the lower one.
                var lower = now[0].y < now[1].y ? 0 : 1;
                if (f > 0 && lower == planted)
                    speeds.Add(-(now[lower].z - previous[lower].z) / dt);
                planted = lower;
                previous = now;
            }
            speeds.Sort();
            return speeds[speeds.Count / 2]; // the median ignores the frames where the feet swap
        }
        finally
        {
            Object.DestroyImmediate(rig);
        }
    }

    /// <summary>The lowest point of the soles, for a pose already on the rig.</summary>
    public static float SoleHeight(Transform[] bones)
    {
        var lowest = float.MaxValue;
        foreach (var b in SoleBones)
        {
            var bone = MannequinModel.Bones[b];
            var isToe = bone.Name.EndsWith("Toes");
            var x = bone.Position.x;
            var points = isToe ? new[] { new Vector3(x, 0, 0.17f) } : new[] { new Vector3(x, 0, -0.045f), new Vector3(x, 0, 0.085f) };
            foreach (var p in points)
                lowest = Mathf.Min(lowest, bones[b].TransformPoint(p - bone.Position).y);
        }
        return lowest;
    }

    static AnimationClip BuildClip(GameObject rig, Transform[] bones, Avatar avatar, string name, float length, bool loop, Func<float, MannequinPose> poseAt)
    {
        const float fps = 30f;
        var handler = new HumanPoseHandler(avatar, rig.transform);
        var frames = Mathf.RoundToInt(length * fps);
        var muscleCount = HumanTrait.MuscleCount;
        var curves = new AnimationCurve[muscleCount];
        for (var m = 0; m < muscleCount; m++)
            curves[m] = new AnimationCurve();
        var rootT = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
        var rootQ = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
        var hp = new HumanPose();
        for (var f = 0; f <= frames; f++)
        {
            var time = f / fps;
            // A loop's last frame is its first, so the two ends match exactly.
            var pose = poseAt(loop && f == frames ? 0f : time);
            Apply(bones, pose);
            if (pose.Grounded)
                bones[0].localPosition += Vector3.down * SoleHeight(bones) + Vector3.up * pose.Lift;
            handler.GetHumanPose(ref hp);
            for (var m = 0; m < muscleCount; m++)
                curves[m].AddKey(new Keyframe(time, hp.muscles[m]));
            for (var c = 0; c < 3; c++)
                rootT[c].AddKey(new Keyframe(time, hp.bodyPosition[c]));
            for (var c = 0; c < 4; c++)
                rootQ[c].AddKey(new Keyframe(time, hp.bodyRotation[c]));
        }
        handler.Dispose();

        var clip = new AnimationClip { name = "Mannequin_" + name, frameRate = fps };
        void Set(string property, AnimationCurve curve)
        {
            for (var k = 0; k < curve.length; k++)
                curve.SmoothTangents(k, 0f);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property), curve);
        }
        for (var m = 0; m < muscleCount; m++)
        {
            var muscle = HumanTrait.MuscleName[m];
            // The mannequin has no fingers (and finger muscles are named differently in clips).
            if (HumanTrait.BoneFromMuscle(m) >= (int)HumanBodyBones.LeftThumbProximal && HumanTrait.BoneFromMuscle(m) <= (int)HumanBodyBones.RightLittleDistal)
                continue;
            Set(muscle, curves[m]);
        }
        Set("RootT.x", rootT[0]); Set("RootT.y", rootT[1]); Set("RootT.z", rootT[2]);
        Set("RootQ.x", rootQ[0]); Set("RootQ.y", rootQ[1]); Set("RootQ.z", rootQ[2]); Set("RootQ.w", rootQ[3]);

        // In place: the body's height, sway and turn stay in the pose; nothing becomes root motion.
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.loopBlend = false;
        settings.loopBlendOrientation = true;
        settings.loopBlendPositionY = true;
        settings.loopBlendPositionXZ = true;
        settings.keepOriginalOrientation = true;
        settings.keepOriginalPositionY = true;
        settings.keepOriginalPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        return clip;
    }

    static AnimatorController BuildController(List<AnimationClip> clips)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine = controller.layers[0].stateMachine;
        var states = new Dictionary<string, AnimatorState>();
        foreach (var clip in clips)
        {
            var state = machine.AddState(clip.name.Replace("Mannequin_", ""));
            state.motion = clip;
            state.iKOnFeet = false; // the clips have no foot goals
            states[state.name] = state;
        }
        machine.defaultState = states["Idle"];
        // One-shots go back to Idle when they end.
        foreach (var motion in Motions.Where(m => !m.loop))
        {
            var back = states[motion.name].AddTransition(states["Idle"]);
            back.hasExitTime = true;
            back.exitTime = 0.92f;
            back.duration = 0.2f;
            back.hasFixedDuration = true;
        }
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static T SaveAsset<T>(T asset, string path) where T : Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing is Mesh target && asset is Mesh source)
        {
            // Not CopySerialized: that leaves the mesh's GPU data the old size, and it stops rendering.
            target.Clear();
            target.indexFormat = source.indexFormat;
            target.vertices = source.vertices;
            target.normals = source.normals;
            target.tangents = source.tangents;
            target.boneWeights = source.boneWeights;
            target.bindposes = source.bindposes;
            target.triangles = source.triangles;
            target.bounds = source.bounds;
            EditorUtility.SetDirty(target);
            Object.DestroyImmediate(source);
            return existing;
        }
        if (existing != null)
        {
            EditorUtility.CopySerialized(asset, existing);
            existing.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(asset);
            return existing;
        }
        asset.name = Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }
}

/// <summary>A pose: each bone's rotation from the T-pose, and how far the hips move. Grounded poses keep the
/// lowest sole on the floor.</summary>
public sealed class MannequinPose
{
    readonly Quaternion[] m_Rotations = Enumerable.Repeat(Quaternion.identity, MannequinModel.Bones.Length).ToArray();
    public Vector3 HipsOffset;
    public bool Grounded = true;
    /// <summary>Height above the floor for a grounded pose (a jump).</summary>
    public float Lift;

    public Quaternion Rotation(int bone) => m_Rotations[bone];

    /// <summary>Rotates a bone (degrees, Unity's Z, X, Y order) on top of what it has.</summary>
    public MannequinPose Rotate(string bone, float x, float y, float z)
    {
        var i = MannequinModel.BoneIndex(bone);
        m_Rotations[i] = Quaternion.Euler(x, y, z) * m_Rotations[i];
        return this;
    }

    /// <summary>The same rotation on the left bone and mirrored on the right (Y and Z turn the other way).</summary>
    public MannequinPose Both(string bone, float x, float y, float z) =>
        Rotate("Left" + bone, x, y, z).Rotate("Right" + bone, x, -y, -z);

    public static MannequinPose Lerp(MannequinPose a, MannequinPose b, float t)
    {
        var p = new MannequinPose { HipsOffset = Vector3.Lerp(a.HipsOffset, b.HipsOffset, t), Lift = Mathf.Lerp(a.Lift, b.Lift, t), Grounded = t < 0.5f ? a.Grounded : b.Grounded };
        for (var i = 0; i < p.m_Rotations.Length; i++)
            p.m_Rotations[i] = Quaternion.Slerp(a.m_Rotations[i], b.m_Rotations[i], t);
        return p;
    }
}
