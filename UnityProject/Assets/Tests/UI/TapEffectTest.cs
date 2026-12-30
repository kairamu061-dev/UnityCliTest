using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// The tap effect creates itself, sits above the game UI and under the debug overlay, plays and hides a ripple,
/// reuses its pool under fast taps, follows a real Input System mouse press, never takes a click, and can be
/// turned off.
/// </summary>
public class TapEffectTest
{
    Mouse m_Mouse;

    [TearDown]
    public void TearDown()
    {
        TapEffectOverlay.Enabled = true;
        if (m_Mouse != null)
            InputSystem.RemoveDevice(m_Mouse);
        m_Mouse = null;
    }

    [UnityTest]
    public IEnumerator TapEffect_PlaysWhereYouTap()
    {
        yield return SceneManager.LoadSceneAsync("Launcher");
        yield return new WaitForSeconds(0.3f);
        var overlay = TapEffectOverlay.Instance;
        Assert.That(overlay, Is.Not.Null, "the tap effect should create itself");
        Assert.That(overlay.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));
        var renderer = overlay.GetComponent<PanelRenderer>();
        Assert.That(renderer.panelSettings.sortingOrder, Is.GreaterThan(0f), "above the game's panels");
        if (DebugStatsOverlay.Instance != null)
            Assert.That(renderer.panelSettings.sortingOrder, Is.LessThan(DebugStatsOverlay.Instance.GetComponent<PanelRenderer>().panelSettings.sortingOrder), "under the debug overlay");
        Assert.That(overlay.Ripples.Count, Is.EqualTo(TapEffectOverlay.PoolSize));
        Assert.That(overlay.Ripples.All(r => !r.IsPlaying && r.resolvedStyle.display == DisplayStyle.None), Is.True, "nothing shows before a tap");

        // 1. Everything in it ignores the pointer: a pick anywhere goes through to the game UI.
        overlay.Root.Query<VisualElement>().ForEach(e => Assert.That(e.pickingMode, Is.EqualTo(PickingMode.Ignore), e.name));
        var size = overlay.Root.worldBound.size;
        var middle = size * 0.5f;
        var ripple = overlay.Spawn(middle);
        yield return null;
        Assert.That(overlay.Root.panel.Pick(middle), Is.Null, "a playing ripple doesn't take the tap");

        // 2. A ripple plays at the point, then hides itself.
        Assert.That(ripple.IsPlaying, Is.True);
        Assert.That(ripple.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        Assert.That(Vector2.Distance(ripple.Center, middle), Is.LessThan(1f));
        yield return new WaitForSeconds(0.15f);
        Assert.That(ripple.Progress, Is.InRange(0.05f, 0.95f), "it plays on panel time");
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "tap-effect-mid");
        yield return new WaitForSeconds(TapRipple.DurationMs / 1000f + 0.2f);
        Assert.That(ripple.IsPlaying, Is.False);
        Assert.That(ripple.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));

        // 3. Fast taps: more taps than ripples reuse the oldest, the pool doesn't grow.
        for (var i = 0; i < TapEffectOverlay.PoolSize + 3; i++)
            overlay.Spawn(new Vector2(size.x * (0.1f + 0.06f * i), size.y * 0.3f));
        yield return null;
        Assert.That(overlay.Ripples.Count, Is.EqualTo(TapEffectOverlay.PoolSize));
        Assert.That(overlay.Ripples.All(r => r.IsPlaying), Is.True);
        yield return new WaitForSeconds(TapRipple.DurationMs / 1000f + 0.2f);

        // 4. A real press from an Input System mouse plays one where the pointer is.
        m_Mouse = InputSystem.AddDevice<Mouse>("TapEffectTestMouse");
        m_Mouse.MakeCurrent();
        var screen = new Vector2(Screen.width * 0.25f, Screen.height * 0.6f);
        var expected = RuntimePanelUtils.ScreenToPanel(overlay.Root.panel, new Vector2(screen.x, Screen.height - screen.y));
        yield return Press(screen);
        var played = overlay.Ripples.Where(r => r.IsPlaying).ToList();
        Assert.That(played.Count, Is.EqualTo(1), "one press, one ripple");
        Debug.Log($"[UI check] tap effect: screen {screen} -> panel {expected}, ripple at {played[0].Center}, panel {size}");
        Assert.That(Vector2.Distance(played[0].Center, expected), Is.LessThan(2f));
        yield return new WaitForSeconds(TapRipple.DurationMs / 1000f + 0.2f);

        // 4b. A flick: held down and moved fast, a trail follows the pointer; it fades soon after the release.
        var trail = overlay.Trail(TapEffectOverlay.MouseKey);
        var flickFrom = new Vector2(Screen.width * 0.2f, Screen.height * 0.4f);
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = flickFrom }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
        yield return null;
        for (var i = 1; i <= 6; i++)
        {
            var at = flickFrom + new Vector2(Screen.width * 0.08f * i, Screen.height * 0.03f * i);
            InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return null;
        }
        var flickPanel = RuntimePanelUtils.ScreenToPanel(overlay.Root.panel, new Vector2(Screen.width * 0.48f, 0)).x - RuntimePanelUtils.ScreenToPanel(overlay.Root.panel, Vector2.zero).x;
        Debug.Log($"[UI check] flick: {trail.PointCount} points, trail {trail.Length:0} units for a {flickPanel:0}-unit flick");
        Assert.That(trail.IsVisible, Is.True, "a trail while the pointer is held and moving");
        Assert.That(trail.Length, Is.GreaterThan(flickPanel * 0.5f), "it reaches back along the flick");
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "tap-effect-flick");
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = flickFrom + new Vector2(Screen.width * 0.48f, Screen.height * 0.18f) });
        yield return new WaitForSeconds(TapTrail.LifeMs / 1000f + 0.15f);
        Assert.That(trail.PointCount, Is.EqualTo(0), "the trail fades after the release");
        // Held still, nothing new is laid: no trail.
        yield return Press(screen);
        Assert.That(trail.IsVisible, Is.False, "a tap without movement leaves no trail");
        yield return new WaitForSeconds(TapRipple.DurationMs / 1000f + 0.2f);

        // 5. Turned off, a press shows nothing.
        TapEffectOverlay.Enabled = false;
        yield return Press(screen);
        Assert.That(overlay.Ripples.Any(r => r.IsPlaying), Is.False);
        TapEffectOverlay.Enabled = true;

        // 6. The same overlay survives a scene load.
        yield return SceneManager.LoadSceneAsync("UnitList");
        yield return null;
        Assert.That(TapEffectOverlay.Instance, Is.SameAs(overlay));
        Assert.That(Object.FindObjectsByType<TapEffectOverlay>().Length, Is.EqualTo(1));
        yield return Press(screen);
        Assert.That(overlay.Ripples.Count(r => r.IsPlaying), Is.EqualTo(1), "it works in the next scene too");
    }

    IEnumerator Press(Vector2 screen)
    {
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = screen }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(m_Mouse, new MouseState { position = screen });
        yield return null;
    }
}
