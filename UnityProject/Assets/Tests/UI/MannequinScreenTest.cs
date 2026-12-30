using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// The mannequin screen in its scene, driven by an Input System mouse: the motion buttons switch the Animator's
/// state (a one-shot goes back to Idle), the colour buttons recolour it, dragging empty space turns it, the wheel
/// zooms, and auto-rotate turns it on its own.
/// </summary>
public class MannequinScreenTest
{
    Mouse m_Mouse;

    [TearDown]
    public void TearDown()
    {
        if (m_Mouse != null)
            InputSystem.RemoveDevice(m_Mouse);
        m_Mouse = null;
    }

    [UnityTest]
    public IEnumerator Mannequin_ButtonsDragAndZoom()
    {
        yield return SceneManager.LoadSceneAsync("Mannequin");
        yield return new WaitForSeconds(0.3f);
        var screen = Object.FindAnyObjectByType<MannequinStageController>();
        Assert.That(screen, Is.Not.Null);
        Assert.That(screen.Root, Is.Not.Null);
        var animator = screen.Mannequin;
        Assert.That(animator.isHuman, Is.True);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True, "starts idle");
        m_Mouse = InputSystem.AddDevice<Mouse>("MannequinTestMouse");
        m_Mouse.MakeCurrent();

        // 1. A motion button: the Animator cross-fades into it and the button lights up.
        yield return Click(screen.Root.Q<Button>("mq-motion-Walk"));
        yield return new WaitForSeconds(MannequinStageController.FadeSeconds + 0.1f);
        Assert.That(screen.CurrentMotion, Is.EqualTo("Walk"));
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk"), Is.True);
        Assert.That(screen.Root.Q<Button>("mq-motion-Walk").ClassListContains("is-selected"), Is.True);
        Assert.That(screen.Root.Q<Button>("mq-motion-Idle").ClassListContains("is-selected"), Is.False);
        yield return new WaitForSeconds(0.5f);
        Assert.That(screen.CurrentMotion, Is.EqualTo("Walk"), "a loop keeps going");

        // 2. A one-shot plays once and goes back to Idle, and so does the highlight.
        yield return Click(screen.Root.Q<Button>("mq-motion-Bow"));
        yield return new WaitForSeconds(0.6f);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Bow"), Is.True);
        yield return new WaitForSeconds(2.4f);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True, "back to Idle");
        Assert.That(screen.CurrentMotion, Is.EqualTo("Idle"));
        Assert.That(screen.Root.Q<Button>("mq-motion-Idle").ClassListContains("is-selected"), Is.True);

        // 3. Colour: its own material changes, not the asset.
        var renderer = animator.GetComponentInChildren<SkinnedMeshRenderer>();
        yield return Click(screen.Root.Q<Button>("mq-color-2"));
        Assert.That(screen.ColorIndex, Is.EqualTo(2));
        Assert.That(Vector4.Distance(renderer.sharedMaterial.GetColor("_BaseColor"), MannequinStageController.Colors[2].color), Is.LessThan(0.01f));
#if UNITY_EDITOR
        var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Data/Mannequin/Mannequin.mat");
        Assert.That(Vector4.Distance(asset.GetColor("_BaseColor"), MannequinStageController.Colors[0].color), Is.LessThan(0.01f), "the asset keeps its colour");
#endif

        // 4. Dragging empty space turns it; buttons don't.
        var yaw = screen.Yaw;
        var from = new Vector2(Screen.width * 0.3f, Screen.height * 0.5f);
        var panelScale = screen.Root.worldBound.width / Screen.width;
        yield return Drag(from, from + new Vector2(Screen.width * 0.15f, 0), hold: true);
        var turned = yaw - screen.Yaw;
        var expected = Screen.width * 0.15f * panelScale * MannequinStageController.DegreesPerPixel;
        Debug.Log($"[UI check] mannequin drag: yaw {yaw:0.0} -> {screen.Yaw:0.0} (turned {turned:0.0}, expected {expected:0.0})");
        Assert.That(turned, Is.EqualTo(expected).Within(expected * 0.1f));
        yield return new WaitForSeconds(0.3f);
        Assert.That(yaw - screen.Yaw, Is.EqualTo(turned).Within(0.5f), "held still before letting go: no spin");
        Assert.That(animator.transform.eulerAngles.y, Is.EqualTo(Mathf.Repeat(screen.Yaw, 360f)).Within(0.5f));
        // A flick keeps it spinning for a moment.
        yaw = screen.Yaw;
        yield return Drag(from, from + new Vector2(Screen.width * 0.1f, 0), hold: false);
        var released = screen.Yaw;
        yield return new WaitForSeconds(0.3f);
        Assert.That(released - screen.Yaw, Is.GreaterThan(2f), "a flick spins on after the release");
        yield return new WaitForSeconds(1.5f);
        var settled = screen.Yaw;
        yield return new WaitForSeconds(0.2f);
        Assert.That(screen.Yaw, Is.EqualTo(settled).Within(0.5f), "and the spin dies away");

        // 5. The wheel zooms, within its limits.
        var distance = screen.Distance;
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = from, scroll = new Vector2(0, -120) });
        yield return null;
        yield return null;
        Debug.Log($"[UI check] mannequin zoom: {distance:0.00} -> {screen.Distance:0.00}");
        Assert.That(screen.Distance, Is.Not.EqualTo(distance).Within(0.01f), "the wheel moves the camera");
        for (var i = 0; i < 40; i++)
            screen.Zoom(-6f);
        Assert.That(screen.Distance, Is.EqualTo(MannequinStageController.MinDistance).Within(0.001f));

        // 6. Auto-rotate turns it; 正面に戻す puts it back.
        yield return Click(screen.Root.Q<Button>("mq-auto-rotate"));
        Assert.That(screen.AutoRotate, Is.True);
        yaw = screen.Yaw;
        yield return new WaitForSeconds(0.5f);
        Assert.That(screen.Yaw - yaw, Is.InRange(MannequinStageController.AutoRotateSpeed * 0.3f, MannequinStageController.AutoRotateSpeed * 0.8f));
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "mannequin-auto");
        yield return Click(screen.Root.Q<Button>("mq-reset-view"));
        Assert.That(screen.AutoRotate, Is.False);
        Assert.That(screen.Yaw, Is.EqualTo(180f));
        Assert.That(screen.Distance, Is.EqualTo(MannequinStageController.DefaultDistance));
    }

    Vector2 ToScreen(Vector2 panel)
    {
        var scale = Screen.width / Object.FindAnyObjectByType<MannequinStageController>().Root.worldBound.width;
        return new Vector2(panel.x * scale, Screen.height - panel.y * scale);
    }

    IEnumerator Click(VisualElement element)
    {
        Assert.That(element, Is.Not.Null);
        var at = ToScreen(element.worldBound.center);
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = at });
        yield return null;
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
        yield return null;
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = at });
        yield return null;
        yield return null;
    }

    IEnumerator Drag(Vector2 from, Vector2 to, bool hold)
    {
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = from });
        yield return null;
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = from }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
        yield return null;
        const int steps = 6;
        for (var i = 1; i <= steps; i++)
        {
            InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = Vector2.Lerp(from, to, i / (float)steps) }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return null;
        }
        if (hold)
            yield return new WaitForSeconds(0.2f);
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = to });
        yield return null;
        yield return null;
    }
}
