using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

/// <summary>
/// The built mannequin: a valid Humanoid avatar, a skinned mesh with sound weights, and motions that move the right
/// bones when played through the Animator (as in the game), loop cleanly and keep the feet on the floor.
/// </summary>
public class MannequinAssetTests
{
    GameObject m_Prefab;
    UnityEngine.SceneManagement.Scene m_Scene;
    GameObject m_Instance;
    Transform[] m_Bones;
    PlayableGraph m_Graph;

    [SetUp]
    public void SetUp()
    {
        m_Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MannequinBuilder.PrefabPath);
        Assert.That(m_Prefab, Is.Not.Null, "build the mannequin first (Tools/Mannequin/Build Assets)");
        m_Scene = EditorSceneManager.NewPreviewScene();
        m_Instance = (GameObject)PrefabUtility.InstantiatePrefab(m_Prefab, m_Scene);
        var skin = m_Instance.GetComponentInChildren<SkinnedMeshRenderer>();
        m_Bones = skin.bones;
    }

    [TearDown]
    public void TearDown()
    {
        if (m_Graph.IsValid())
            m_Graph.Destroy();
        Object.DestroyImmediate(m_Instance);
        EditorSceneManager.ClosePreviewScene(m_Scene);
    }

    Transform Bone(string name) => m_Bones[MannequinModel.BoneIndex(name)];

    // Plays a motion's clip through the Animator at a time, without foot IK (the clips have no foot goals).
    void Sample(string motion, float time)
    {
        if (m_Graph.IsValid())
            m_Graph.Destroy();
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(MannequinBuilder.Folder + "Mannequin_" + motion + ".anim");
        Assert.That(clip, Is.Not.Null, motion);
        m_Graph = PlayableGraph.Create("MannequinTest");
        m_Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var output = AnimationPlayableOutput.Create(m_Graph, "out", m_Instance.GetComponent<Animator>());
        var play = AnimationClipPlayable.Create(m_Graph, clip);
        play.SetApplyFootIK(false);
        output.SetSourcePlayable(play);
        play.SetTime(time);
        m_Graph.Evaluate();
    }

    [Test]
    public void Avatar_IsHumanoid_AndThePrefabIsWired()
    {
        var animator = m_Prefab.GetComponent<Animator>();
        Assert.That(animator.avatar, Is.Not.Null);
        Assert.That(animator.avatar.isValid && animator.avatar.isHuman, Is.True);
        Assert.That(animator.runtimeAnimatorController, Is.Not.Null);
        Assert.That(animator.applyRootMotion, Is.False);
        var mapped = animator.avatar.humanDescription.human.Select(h => h.humanName).ToList();
        foreach (var required in new[] { "Hips", "Spine", "Head", "LeftUpperArm", "RightLowerArm", "LeftHand", "RightUpperLeg", "LeftLowerLeg", "RightFoot" })
            Assert.That(mapped, Does.Contain(required));
        var states = ((UnityEditor.Animations.AnimatorController)animator.runtimeAnimatorController).layers[0].stateMachine.states.Select(s => s.state.name).ToList();
        foreach (var motion in MannequinStageController.Motions)
            Assert.That(states, Does.Contain(motion.state), "the screen's buttons name Animator states");
    }

    [Test]
    public void Mesh_IsSkinnedSoundly()
    {
        var skin = m_Prefab.GetComponentInChildren<SkinnedMeshRenderer>();
        var mesh = skin.sharedMesh;
        Assert.That(mesh, Is.Not.Null);
        Assert.That(mesh.vertexCount, Is.InRange(10000, 60000));
        Assert.That(mesh.bindposes.Length, Is.EqualTo(skin.bones.Length));
        Assert.That(skin.bones.All(b => b != null), Is.True);
        foreach (var w in mesh.boneWeights)
        {
            Assert.That(w.weight0 + w.weight1 + w.weight2 + w.weight3, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 }.All(i => i >= 0 && i < skin.bones.Length), Is.True);
        }
        // Left and right match; it stands on the floor, about as tall as designed.
        var b = mesh.bounds;
        Assert.That(b.center.x, Is.EqualTo(0f).Within(0.01f));
        Assert.That(b.min.y, Is.EqualTo(0f).Within(0.01f));
        Assert.That(b.max.y, Is.EqualTo(MannequinModel.Height).Within(0.05f));
        // Every triangle faces outwards.
        var v = mesh.vertices;
        var n = mesh.normals;
        var t = mesh.triangles;
        var inwards = 0;
        for (var i = 0; i < t.Length; i += 3)
            if (Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), n[t[i]]) < 0)
                inwards++;
        Assert.That(inwards, Is.Zero);
    }

    [Test]
    public void Motions_MoveTheirBones_ThroughTheAnimator()
    {
        // Walk: each thigh swings forwards and back, the other way from its arm.
        // The knee in front of or behind the hips (the model faces +Z).
        Sample("Walk", MannequinMotions.WalkLength * 0.25f);
        var leftKneeA = Bone("LeftLowerLeg").position.z - Bone("LeftUpperLeg").position.z;
        var leftHandA = Bone("LeftHand").position.z - Bone("LeftUpperArm").position.z;
        Sample("Walk", MannequinMotions.WalkLength * 0.75f);
        var leftKneeB = Bone("LeftLowerLeg").position.z - Bone("LeftUpperLeg").position.z;
        var leftHandB = Bone("LeftHand").position.z - Bone("LeftUpperArm").position.z;
        Debug.Log($"[Mannequin check] walk: left knee z {leftKneeA:0.00} -> {leftKneeB:0.00}, left hand z {leftHandA:0.00} -> {leftHandB:0.00}");
        Assert.That(leftKneeA, Is.GreaterThan(0.1f), "left leg forward at a quarter");
        Assert.That(leftKneeB, Is.LessThan(-0.1f), "and back at three quarters");
        Assert.That(Mathf.Sign(leftHandA), Is.Not.EqualTo(Mathf.Sign(leftKneeA)), "the arm swings against the leg");

        // Wave: the right hand above the head; the left stays down.
        Sample("Wave", 1.2f);
        Assert.That(Bone("RightHand").position.y, Is.GreaterThan(Bone("Head").position.y + 0.1f));
        Assert.That(Bone("LeftHand").position.y, Is.LessThan(Bone("Hips").position.y + 0.1f));

        // Bow: the head comes forward and down.
        Sample("Bow", 0f);
        var headUp = Bone("Head").position;
        Sample("Bow", 1.0f);
        var headBowed = Bone("Head").position;
        Debug.Log($"[Mannequin check] bow: head {headUp} -> {headBowed}");
        Assert.That(headBowed.z - headUp.z, Is.GreaterThan(0.2f));
        Assert.That(headUp.y - headBowed.y, Is.GreaterThan(0.08f));

        // Jump: the body leaves the floor and lands again.
        Sample("Jump", 0f);
        var standing = Bone("Hips").position.y;
        Sample("Jump", 0.3f);
        var crouched = Bone("Hips").position.y;
        Sample("Jump", 0.74f);
        var apex = Bone("Hips").position.y;
        var soleAtApex = MannequinBuilder.SoleHeight(m_Bones);
        Sample("Jump", 1.5f);
        var landed = Bone("Hips").position.y;
        Debug.Log($"[Mannequin check] jump hips: stand {standing:0.00}, crouch {crouched:0.00}, apex {apex:0.00} (soles {soleAtApex:0.00}), landed {landed:0.00}");
        Assert.That(crouched, Is.LessThan(standing - 0.1f));
        Assert.That(soleAtApex, Is.GreaterThan(0.2f), "feet off the floor at the top");
        Assert.That(landed, Is.EqualTo(standing).Within(0.03f));
    }

    [Test]
    public void Loops_MatchAtTheEnds_AndWalkKeepsTheFeetDown()
    {
        foreach (var (name, length, loop, _) in MannequinBuilder.Motions)
        {
            if (!loop)
                continue;
            Sample(name, 0f);
            var start = m_Bones.Select(b => b.rotation).ToArray();
            Sample(name, length - 1e-4f);
            var end = m_Bones.Select(b => b.rotation).ToArray();
            var worst = start.Select((q, i) => Quaternion.Angle(q, end[i])).Max();
            Assert.That(worst, Is.LessThan(1.5f), $"{name} loops without a jump ({worst:0.00} degrees)");
        }
        var lowest = float.MaxValue;
        var highest = float.MinValue;
        for (var f = 0; f < 22; f++)
        {
            Sample("Walk", f * MannequinMotions.WalkLength / 22f);
            var sole = MannequinBuilder.SoleHeight(m_Bones);
            lowest = Mathf.Min(lowest, sole);
            highest = Mathf.Max(highest, sole);
        }
        Debug.Log($"[Mannequin check] walk: lowest sole {lowest:0.000} .. {highest:0.000} m");
        Assert.That(lowest, Is.InRange(-0.02f, 0.02f), "one foot is always on the floor");
        Assert.That(highest, Is.InRange(-0.02f, 0.03f), "and never floats or sinks far");
    }
}
