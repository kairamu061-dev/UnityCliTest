using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>The debug overlay appears on its own, survives scene loads, shows live numbers and never takes clicks.</summary>
public class DebugStatsOverlayTest
{
    [UnityTest]
    public IEnumerator OverlayShowsStatsAcrossScenes()
    {
        yield return SceneManager.LoadSceneAsync("Launcher");
        yield return new WaitForSeconds(0.6f);
        var overlay = DebugStatsOverlay.Instance;
        Assert.That(overlay, Is.Not.Null, "the overlay should create itself in the Editor");
        Assert.That(overlay.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));
        Assert.That(overlay.Visible, Is.False, "off by default (F3 shows it)");
        Assert.That(overlay.Root.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        overlay.SetVisible(true);
        yield return new WaitForSeconds(0.6f);

        var stats = overlay.Stats;
        Debug.Log($"[UI check] overlay: fps {stats.Fps:0}, frame {stats.FrameMsAverage:0.0} ms, cpu {stats.CpuMainThreadMs:0.00} ms, gpu {stats.GpuMs:0.00} ms, draw {stats.DrawCalls}, setpass {stats.SetPassCalls}, tris {stats.Triangles}, mem {stats.UsedMemoryBytes / 1048576} MB");
        Assert.That(stats.Fps, Is.GreaterThan(1f));
        Assert.That(stats.FrameMsAverage, Is.GreaterThan(0f));
        Assert.That(stats.CpuMainThreadMs, Is.GreaterThan(0f));
        Assert.That(stats.DrawCalls, Is.GreaterThan(0));
        Assert.That(stats.SetPassCalls, Is.GreaterThan(0));
        Assert.That(stats.Triangles, Is.GreaterThan(0));
        Assert.That(stats.UsedMemoryBytes, Is.GreaterThan(0));
        Assert.That(overlay.Root.Q<Label>("dbg-fps").text, Is.EqualTo($"{stats.Fps:0}"));
        Assert.That(overlay.Root.Q<Label>("dbg-scene").text, Is.EqualTo("Launcher"));

        // Every element ignores the pointer, so the UI under it stays clickable.
        overlay.Root.Query<VisualElement>().ForEach(e => Assert.That(e.pickingMode, Is.EqualTo(PickingMode.Ignore), e.name));

        // The same overlay survives a scene load and follows the new scene.
        yield return SceneManager.LoadSceneAsync("UnitList");
        yield return new WaitForSeconds(0.6f);
        Assert.That(DebugStatsOverlay.Instance, Is.SameAs(overlay));
        Assert.That(Object.FindObjectsByType<DebugStatsOverlay>().Length, Is.EqualTo(1));
        Assert.That(overlay.Root.Q<Label>("dbg-scene").text, Is.EqualTo("UnitList"));
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "debug-overlay-unitlist");

        // SRP Batcher (Editor only): URP Lit cubes go through it, so its numbers should rise.
        var before = overlay.Stats;
        var cubes = new System.Collections.Generic.List<GameObject>();
        var cam = new GameObject("SRP Batcher Camera").AddComponent<Camera>();
        cam.transform.position = new Vector3(0, 0, -12);
        cam.depth = 50;
        for (var i = 0; i < 40; i++)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(i % 8 - 3.5f, i / 8 - 2f, 0);
            cube.transform.localScale = Vector3.one * 0.6f;
            cubes.Add(cube);
        }
        yield return new WaitForSeconds(1.2f);
        var after = overlay.Stats;
        var srpLabel = overlay.Root.Q<Label>("dbg-srpbatcher").text;
        Debug.Log($"[UI check] SRP Batcher draws {before.SrpBatcherDrawCalls} -> {after.SrpBatcherDrawCalls}, objects {before.SrpBatcherInstances} -> {after.SrpBatcherInstances}, setpass {before.SetPassCalls} -> {after.SetPassCalls}; label '{srpLabel}'");
        Assert.That(after.SrpBatcherDrawCalls, Is.GreaterThanOrEqualTo(before.SrpBatcherDrawCalls + 40), "40 Lit cubes should be drawn through the SRP Batcher");
        // The SRP Batcher keeps one draw per object but skips the per-object setup: SetPass barely moves.
        Assert.That(after.SetPassCalls - before.SetPassCalls, Is.LessThan(10), "40 cubes with one material should not add 40 SetPass calls");
        Assert.That(srpLabel, Does.EndWith("obj"));
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "debug-overlay-srpbatcher");
        foreach (var cube in cubes)
            Object.Destroy(cube);
        Object.Destroy(cam.gameObject);

        // Hiding it (F3) removes it from layout.
        overlay.SetVisible(false);
        yield return null;
        Assert.That(overlay.Root.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
    }
}
