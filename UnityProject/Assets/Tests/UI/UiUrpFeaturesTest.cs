using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// Plays the UiUrp scene and measures the captured Game view: backdrop-filter must change only what is
/// behind each card, and the UI Shader Graph materials must be drawing and animating.
/// </summary>
public class UiUrpFeaturesTest
{
    const string CaptureFolder = "Temp/UIStates";

    [UnityTest]
    public IEnumerator ShaderGraphAndBackdropFilter()
    {
        Assert.That(GraphicsSettings.currentRenderPipeline, Is.Not.Null, "backdrop-filter and UI Shader Graph need URP");
        Assert.That(GraphicsSettings.currentRenderPipeline.GetType().Name, Is.EqualTo("UniversalRenderPipelineAsset"));

        yield return SceneManager.LoadSceneAsync("UiUrp");
        yield return new WaitForSeconds(1f);
        var screen = Object.FindAnyObjectByType<UiUrpScreenController>();
        // The debug overlay sits in the top-left corner over the first card: hide it while measuring pixels.
        DebugStatsOverlay.Instance?.SetVisible(false);
        var root = screen.Root;
        Assert.That(root, Is.Not.Null);

        // UI Shader Graph: each element carries a clone of its Shader Graph material.
        string ShaderOf(string name) => root.Q(name).style.unityMaterial.value.material?.shader.name;
        Assert.That(ShaderOf("urp-bg"), Is.EqualTo("Shader Graphs/Tech Grid"));
        Assert.That(ShaderOf("sg-button"), Is.EqualTo("Shader Graphs/SciFi Button"));
        Assert.That(ShaderOf("sg-progress"), Is.EqualTo("Shader Graphs/Progress Circle"));
        var meter = root.Q("sg-progress").style.unityMaterial.value.material;
        var meterBefore = meter.GetFloat("_MeterValue");
        yield return new WaitForSeconds(0.5f);
        Assert.That(meter.GetFloat("_MeterValue"), Is.Not.EqualTo(meterBefore).Within(0.01f), "the meter value should reach the material");

        // Freeze the strip behind the cards, so only the backdrop filters differ between the two captures.
        screen.MarqueePaused = true;
        yield return new WaitForSeconds(0.2f);
        var withFilters = Capture("urp-backdrop-on");
        yield return withFilters;
        var on = (Texture2D)withFilters.Current;
        screen.SetBackdropEnabled(false);
        yield return null;
        yield return null;
        var withoutFilters = Capture("urp-backdrop-off");
        yield return withoutFilters;
        var off = (Texture2D)withoutFilters.Current;

        var scale = on.width / root.layout.width;
        var blurRect = Inset(root.Q("glass-blur").worldBound, scale, on.height);
        var pixelRect = Inset(root.Q("glass-pixel").worldBound, scale, on.height);
        var blurOn = EdgeEnergy(on, blurRect);
        var blurOff = EdgeEnergy(off, blurRect);
        var flatOn = SameNeighbourRatio(on, pixelRect);
        var flatOff = SameNeighbourRatio(off, pixelRect);
        Debug.Log($"[UI check] backdrop blur edge energy on {blurOn:0.000} / off {blurOff:0.000} | pixelation same-neighbour ratio on {flatOn:0.000} / off {flatOff:0.000}");
        Assert.That(blurOn, Is.LessThan(blurOff * 0.75f), "backdrop-filter: blur should soften what is behind the card");
        Assert.That(flatOn, Is.GreaterThan(flatOff + 0.05f), "the pixelation backdrop filter should make the area blockier");

        // The Tech Grid background animates by itself (the strip is still paused).
        var bgRect = BackgroundStrip(root, scale, on.height);
        yield return new WaitForSeconds(0.6f);
        var later = Capture("urp-background-later");
        yield return later;
        var bgDiff = MeanDifference(off, (Texture2D)later.Current, bgRect);
        Debug.Log($"[UI check] Tech Grid background mean change over 0.6 s: {bgDiff:0.0000}");
        Assert.That(bgDiff, Is.GreaterThan(0.002f), "the Shader Graph background should animate");

        screen.SetBackdropEnabled(true);
        screen.MarqueePaused = false;
        DebugStatsOverlay.Instance?.SetVisible(false); // back to the default (off)
        Object.Destroy(on);
        Object.Destroy(off);
        Object.Destroy((Texture2D)later.Current);
    }

    static IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save(CaptureFolder, name);
        yield return ScreenCapture.CaptureScreenshotAsTexture();
    }

    /// <summary>The card's area in screen pixels, inset so its border and title text stay out.</summary>
    static RectInt Inset(Rect panelRect, float scale, int screenHeight)
    {
        var r = new RectInt(
            Mathf.RoundToInt(panelRect.x * scale),
            Mathf.RoundToInt(screenHeight - panelRect.yMax * scale),
            Mathf.RoundToInt(panelRect.width * scale),
            Mathf.RoundToInt(panelRect.height * scale));
        // Keep the lower 45% of the card, under its text, where only the backdrop shows.
        return new RectInt(r.x + r.width / 10, r.y + r.height / 12, r.width * 8 / 10, r.height * 45 / 100);
    }

    static RectInt BackgroundStrip(VisualElement root, float scale, int screenHeight)
    {
        // Between the glass row and the shader cards: only the Tech Grid background is drawn there.
        var glass = root.Q("glass-row").worldBound;
        var y = glass.yMax + 6;
        return new RectInt(Mathf.RoundToInt(glass.x * scale), Mathf.RoundToInt(screenHeight - (y + 20) * scale),
            Mathf.RoundToInt(glass.width * scale), Mathf.Max(2, Mathf.RoundToInt(14 * scale)));
    }

    static float EdgeEnergy(Texture2D t, RectInt r)
    {
        double sum = 0;
        var n = 0;
        for (var y = r.yMin; y < r.yMax; y++)
        for (var x = r.xMin; x < r.xMax - 1; x++)
        {
            var a = t.GetPixel(x, y);
            var b = t.GetPixel(x + 1, y);
            sum += Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
            n++;
        }
        return n == 0 ? 0 : (float)(sum / n);
    }

    static float SameNeighbourRatio(Texture2D t, RectInt r)
    {
        int same = 0, n = 0;
        for (var y = r.yMin; y < r.yMax; y++)
        for (var x = r.xMin; x < r.xMax - 1; x++)
        {
            var a = t.GetPixel(x, y);
            var b = t.GetPixel(x + 1, y);
            if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.004f)
                same++;
            n++;
        }
        return n == 0 ? 0 : same / (float)n;
    }

    static float MeanDifference(Texture2D a, Texture2D b, RectInt r)
    {
        double sum = 0;
        var n = 0;
        for (var y = r.yMin; y < r.yMax; y++)
        for (var x = r.xMin; x < r.xMax; x++)
        {
            var p = a.GetPixel(x, y);
            var q = b.GetPixel(x, y);
            sum += Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b);
            n++;
        }
        return n == 0 ? 0 : (float)(sum / n);
    }
}
