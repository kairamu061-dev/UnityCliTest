using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// Plays the UiFxLayering scene and counts particle-colored pixels in the captured Game view
/// to check what draws over what.
/// </summary>
public class UiFxLayeringTest
{
    const string CaptureFolder = "Temp/UIStates";

    [UnityTest]
    public IEnumerator ParticlesBetweenUiAndAroundWorldPanel()
    {
        yield return SceneManager.LoadSceneAsync("UiFxLayering");
        yield return new WaitForSeconds(1.2f);
        var screen = Object.FindAnyObjectByType<UiFxLayeringController>();
        // The debug overlay sits in the top-left corner over the back card: hide it while counting pixels.
        DebugStatsOverlay.Instance?.SetVisible(false);
        Assert.That(screen.Root, Is.Not.Null);

        // ---- Screen space: back card < particle layer < front popup ----
        var stack = screen.Root.Q("layer-stack");
        var back = screen.Root.Q("layer-back");
        var fx = screen.Root.Q("layer-fx");
        var front = screen.Root.Q("layer-front");
        Assert.That(stack.IndexOf(back), Is.LessThan(stack.IndexOf(fx)));
        Assert.That(stack.IndexOf(fx), Is.LessThan(stack.IndexOf(front)));
        Assert.That(fx.resolvedStyle.backgroundImage.renderTexture, Is.EqualTo(screen.FxTexture));
        Assert.That(fx.pickingMode, Is.EqualTo(PickingMode.Ignore), "the particle layer must not block clicks");
        Assert.That(screen.ScreenFx.particleCount, Is.GreaterThan(10));

        screen.Burst();
        yield return new WaitForSeconds(0.25f);
        yield return new WaitForEndOfFrame();
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        UiCaptureUtility.Save(CaptureFolder, "fx-layering");
        var scale = shot.width / screen.Root.layout.width;
        // The empty lower part of the popup (below its text), and the card area the popup doesn't cover.
        var popup = front.worldBound;
        var popupEmpty = Rect.MinMaxRect(popup.xMin + 10, popup.yMax - popup.height * 0.3f, popup.xMax - 10, popup.yMax - 10);
        var card = back.worldBound;
        var cardOpen = Rect.MinMaxRect(card.xMin + 10, card.yMin + card.height * 0.55f, popup.xMin - 10, card.yMax - 10);
        var underPopup = CountWarm(shot, PanelToScreen(popupEmpty, scale, shot.height));
        var onCard = CountWarm(shot, PanelToScreen(cardOpen, scale, shot.height));
        Debug.Log($"[UI check] screen fx warm pixels: on card {onCard}, under popup {underPopup}");
        Assert.That(onCard, Is.GreaterThan(30), "particles should draw over the back card");
        Assert.That(underPopup, Is.EqualTo(0), "the front popup should cover the particles");
        Object.Destroy(shot);

        // ---- World space: only the particles behind the sign are left, so the sign should hide them ----
        screen.WorldFxFront.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        screen.ScreenFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        screen.WorldFxBehind.Emit(300);
        yield return new WaitForSeconds(0.3f);
        yield return new WaitForEndOfFrame();
        shot = ScreenCapture.CaptureScreenshotAsTexture();
        UiCaptureUtility.Save(CaptureFolder, "fx-world-behind-only");
        var signRect = WorldSignScreenRect(Camera.main, GameObject.Find("World Sign"), 0.12f);
        var aroundRect = new Rect(signRect.x, signRect.yMax + 5, signRect.width, Mathf.Min(140, shot.height - signRect.yMax - 6));
        var behindOnSign = CountWarm(shot, signRect);
        var behindAround = CountWarm(shot, Rect.MinMaxRect(0, 0, shot.width, shot.height)) - behindOnSign;
        Debug.Log($"[UI check] world fx behind: inside sign {behindOnSign}, elsewhere {behindAround}, sign rect {signRect}");
        Assert.That(behindAround, Is.GreaterThan(50), "the particles behind the sign should be visible around it");
        Assert.That(behindOnSign, Is.LessThan(behindAround * 0.05f), "the sign should hide most particles behind it");
        Object.Destroy(shot);
        DebugStatsOverlay.Instance?.SetVisible(false); // back to the default (off)
    }

    static RectInt PanelToScreen(Rect panelRect, float scale, int screenHeight)
    {
        // Panel y grows downward; screen pixel y grows upward.
        return new RectInt(
            Mathf.RoundToInt(panelRect.x * scale),
            Mathf.RoundToInt(screenHeight - panelRect.yMax * scale),
            Mathf.RoundToInt(panelRect.width * scale),
            Mathf.RoundToInt(panelRect.height * scale));
    }

    static Rect WorldSignScreenRect(Camera camera, GameObject sign, float inset)
    {
        var panel = sign.GetComponent<PanelRenderer>();
        var size = panel.worldSpaceSize / 100f * sign.transform.localScale.x * 0.5f;
        var center = sign.transform.position;
        var a = camera.WorldToScreenPoint(center + new Vector3(-size.x, -size.y, 0));
        var b = camera.WorldToScreenPoint(center + new Vector3(size.x, size.y, 0));
        var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        return Rect.MinMaxRect(r.xMin + r.width * inset, r.yMin + r.height * inset, r.xMax - r.width * inset, r.yMax - r.height * inset);
    }

    static int CountWarm(Texture2D shot, Rect rect) =>
        CountWarm(shot, new RectInt((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height));

    /// <summary>Counts bright warm (red, orange, pink, gold) pixels, the colors of the screen and back particles.</summary>
    static int CountWarm(Texture2D shot, RectInt rect)
    {
        var count = 0;
        var xMax = Mathf.Min(rect.xMax, shot.width);
        var yMax = Mathf.Min(rect.yMax, shot.height);
        for (var y = Mathf.Max(0, rect.yMin); y < yMax; y++)
        for (var x = Mathf.Max(0, rect.xMin); x < xMax; x++)
        {
            var c = shot.GetPixel(x, y);
            if (c.r > 0.55f && c.r > c.g * 1.3f && c.r > c.b * 1.3f)
                count++;
        }
        return count;
    }
}
