using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.UIElements.TestFramework;

/// <summary>Modal open and close, background blur, and the favorite sparkle burst, stepped through panel time.</summary>
public class UiEffectsScreenTest : RuntimeUITestFixture
{
    const string CaptureFolder = "Temp/UIStates";

    Camera m_Camera;
    UiEffectsScreenController m_Screen;

    [UnityTest]
    public IEnumerator ModalAndSparkles()
    {
        m_Camera = new GameObject("Background").AddComponent<Camera>();
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = new Color(0.06f, 0.06f, 0.06f);
        var go = new GameObject("UiEffectsUI");
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        m_Screen = go.AddComponent<UiEffectsScreenController>();
#if UNITY_EDITOR
        panel.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
        panel.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UiEffects/UiEffectsScreen.uxml");
        m_Screen.RowTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UnitList/UnitRow.uxml");
#endif
        go.SetActive(true);
        yield return null;
        SetPanelRenderer(panel);
        simulate.timePerSimulatedFrameMs = 0;
        m_Screen.SetUnits(UnitRoster.CreateSample(150, 7));
        Step(16);
        Step(16);
        for (var i = 0; i < 3; i++)
            yield return null;

        var layer = rootVisualElement.Q("modal-layer");
        var card = rootVisualElement.Q("modal-card");
        var content = rootVisualElement.Q("effects-content");
        Assert.That(layer.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));

        // Double-clicking a row opens the modal (ListView.itemsChosen).
        var firstRow = rootVisualElement.Q<ListView>("effects-list").Q(className: "unit-row");
        simulate.DoubleClick(firstRow);
        Step(16);
        Assert.That(m_Screen.IsModalOpen, Is.True, "double click should open the modal");
        Assert.That(m_Screen.CurrentUnit, Is.EqualTo(m_Screen.List.Items[0]));

        var opacity = new List<float>();
        var scale = new List<float>();
        var blur = new List<float>();
        long now = 0;
        foreach (var t in new long[] { 40, 100, 160, 260, 500 })
        {
            Step(t - now);
            now = t;
            opacity.Add(card.resolvedStyle.opacity);
            scale.Add(card.resolvedStyle.scale.value.x);
            blur.Add(BlurRadius(content));
        }
        Debug.Log($"[UI check] open: opacity {Format(opacity)} | scale {Format(scale)} | blur {Format(blur)}");
        Assert.That(opacity.First(), Is.LessThan(0.9f));
        Assert.That(opacity.Last(), Is.EqualTo(1f).Within(0.01f));
        Assert.That(scale.Max(), Is.GreaterThan(1f), "ease-out-back should overshoot");
        Assert.That(scale.Last(), Is.EqualTo(1f).Within(0.01f));
        Assert.That(blur.First(), Is.LessThan(blur.Last()), "the list behind should blur in gradually");
        Assert.That(blur.Last(), Is.EqualTo(8f).Within(0.1f));
        Assert.That(rootVisualElement.Q<Label>("modal-hp").text, Is.EqualTo(m_Screen.CurrentUnit.Hp.ToString("N0")));

        // Favorite: sparkles burst from the button, spread out, then all expire.
        var sparkles = m_Screen.Sparkles;
        simulate.Click(rootVisualElement.Q<Button>("favorite-button"));
        Step(16);
        Assert.That(m_Screen.IsFavorite(m_Screen.CurrentUnit.Id), Is.True);
        Assert.That(sparkles.ParticleCount, Is.EqualTo(UiEffectsScreenController.SparkleCount));
        var spreadEarly = sparkles.Bounds.width;
        Step(200);
        var spreadLater = sparkles.Bounds.width;
        Debug.Log($"[UI check] sparkles {sparkles.ParticleCount} spread {spreadEarly:0} -> {spreadLater:0}");
        Assert.That(spreadLater, Is.GreaterThan(spreadEarly + 50f), "sparkles should fly apart");
        Step(1500);
        Assert.That(sparkles.ParticleCount, Is.EqualTo(0), "every sparkle should expire");

        // Close: the card fades out, the blur clears, and the layer is hidden after the fade.
        simulate.Click(rootVisualElement.Q<Button>("close-button"));
        Step(16);
        Step(120);
        Assert.That(card.resolvedStyle.opacity, Is.LessThan(1f));
        Step(UiEffectsScreenController.ModalCloseMs);
        Step(16);
        Assert.That(layer.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        Assert.That(BlurRadius(content), Is.EqualTo(0f).Within(0.1f));

        // Cancel (Escape / gamepad B) also closes it.
        m_Screen.OpenModal(m_Screen.List.Items[1]);
        Step(400);
        using (var cancel = NavigationCancelEvent.GetPooled())
        {
            cancel.target = rootVisualElement.Q<Button>("favorite-button");
            rootVisualElement.Q<Button>("favorite-button").SendEvent(cancel);
        }
        Step(16);
        Assert.That(m_Screen.IsModalOpen, Is.False, "cancel should close the modal");

        // Filmstrips for review.
        var ssr = m_Screen.List.Items.First(u => u.Rarity == 4);
        yield return Filmstrip("modal", () => m_Screen.OpenModal(ssr), 0, 60, 80, 120, 400);
        yield return Filmstrip("sparkle", () => { m_Screen.OpenModal(ssr); Step(500); m_Screen.ToggleFavorite(); }, 0, 60, 120, 200, 400);

        Object.Destroy(go);
        Object.Destroy(m_Camera.gameObject);
    }

    // USS transitions only interpolate when time advances through timePerSimulatedFrameMs.
    void Step(long ms)
    {
        simulate.timePerSimulatedFrameMs = ms;
        simulate.FrameUpdate();
        simulate.timePerSimulatedFrameMs = 0;
    }

    static float BlurRadius(VisualElement element)
    {
        var filter = element.resolvedStyle.filter?.FirstOrDefault(f => f.type == FilterFunctionType.Blur);
        return filter.HasValue && filter.Value.parameterCount > 0 ? filter.Value.GetParameter(0).floatValue : 0f;
    }

    IEnumerator Filmstrip(string name, System.Action start, params long[] steps)
    {
        m_Screen.ResetState();
        Step(400);
        start();
        for (var i = 0; i < steps.Length; i++)
        {
            Step(steps[i]);
            yield return new WaitForEndOfFrame();
            UiCaptureUtility.Save(CaptureFolder, $"{name}-{i}");
        }
    }

    static string Format(IEnumerable<float> values) => string.Join(",", values.Select(v => v.ToString("0.00")));
}
