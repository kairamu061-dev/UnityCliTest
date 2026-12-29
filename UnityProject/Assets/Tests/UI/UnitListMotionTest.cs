using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.UIElements.TestFramework;

/// <summary>Steps panel time through the unit list's motion and checks that values actually change.</summary>
public class UnitListMotionTest : RuntimeUITestFixture
{
    const string CaptureFolder = "Temp/UIStates";

    Camera m_Camera;
    UnitListScreenController m_Screen;

    [UnityTest]
    public IEnumerator Motion()
    {
        // The debug overlay would cover the top-left of the captures.
        DebugStatsOverlay.Instance?.SetVisible(false);
        m_Camera = new GameObject("Background").AddComponent<Camera>();
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = new Color(0.06f, 0.06f, 0.06f);
        var go = new GameObject("UnitListUI");
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        m_Screen = go.AddComponent<UnitListScreenController>();
#if UNITY_EDITOR
        panel.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
        panel.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UnitList/UnitListScreen.uxml");
        m_Screen.CardTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UnitList/UnitCard.uxml");
#endif
        go.SetActive(true);
        yield return null;
        SetPanelRenderer(panel);

        // Take full control of panel time.
        simulate.timePerSimulatedFrameMs = 0;
        m_Screen.SetUnits(UnitRoster.CreateSample(150, 7));
        simulate.FrameUpdate();
        simulate.FrameUpdate();
        for (var i = 0; i < 3; i++)
            yield return null;

        var header = rootVisualElement.Q("screen-header");
        var body = rootVisualElement.Q("screen-body");

        // 1. Screen entrance: header and body fade in while rising.
        var headerOpacity = Sample(header, e => e.resolvedStyle.opacity, 0, 60, 120, 240, 600);
        Debug.Log("[UI check] entrance header opacity " + Format(headerOpacity));
        AssertRises(headerOpacity, "header opacity");
        Assert.That(headerOpacity.Last(), Is.EqualTo(1f).Within(0.01f));
        Assert.That(body.resolvedStyle.translate.y, Is.EqualTo(0f).Within(0.5f));

        // 2. Row stagger: the first row finishes before the last visible row starts.
        yield return Filmstrip("rows", () => m_Screen.SetSort(UnitSortKey.Level), 0, 60, 140, 260, 600);
        m_Screen.SetSort(UnitSortKey.Power);
        Step(16);
        Step(16);
        var rows = VisibleRows();
        Assert.That(rows.Count, Is.GreaterThan(5));
        Step(150);
        var first = rows.First().resolvedStyle.opacity;
        var last = rows.Last().resolvedStyle.opacity;
        Debug.Log($"[UI check] stagger at 150 ms: first row {first:0.00}, last row {last:0.00}");
        Assert.That(first, Is.GreaterThan(last + 0.2f), "rows should not all fade in together");
        Step(1200);
        Step(400); // rows released in the previous frame need time to finish their fade
        Assert.That(rows.All(r => r.resolvedStyle.opacity > 0.99f), Is.True, "every row ends fully visible");

        // 3. Selection: detail slides in, icon pops with overshoot, stats count up to the exact value.
        var ssr = m_Screen.List.Items.First(u => u.Rarity == 4);
        var content = rootVisualElement.Q("detail-content");
        var icon = rootVisualElement.Q("detail-icon");
        var hp = rootVisualElement.Q<Label>("stat-hp");
        m_Screen.SelectUnit(ssr.Id);
        Step(16);
        var contentX = new List<float>();
        var iconScale = new List<float>();
        var hpValues = new List<int>();
        foreach (var ms in new[] { 40, 80, 120, 200, 320, 600 })
        {
            Step(ms - (contentX.Count == 0 ? 0 : new[] { 40, 80, 120, 200, 320, 600 }[contentX.Count - 1]));
            contentX.Add(content.resolvedStyle.translate.x);
            iconScale.Add(icon.resolvedStyle.scale.value.x);
            hpValues.Add(int.Parse(hp.text, System.Globalization.NumberStyles.AllowThousands));
        }
        Debug.Log("[UI check] detail translate.x " + Format(contentX) + " | icon scale " + Format(iconScale) + " | hp " + string.Join(",", hpValues));
        Assert.That(contentX.First(), Is.GreaterThan(contentX.Last() + 1f), "detail should slide in from the right");
        Assert.That(iconScale.Max(), Is.GreaterThan(1.0f), "ease-out-back should overshoot past 1");
        Assert.That(iconScale.Last(), Is.EqualTo(1f).Within(0.01f));
        Assert.That(hpValues.First(), Is.LessThan(ssr.Hp), "hp should start below its final value");
        Assert.That(hp.text, Is.EqualTo(ssr.Hp.ToString("N0")), "count-up ends on the exact value");

        // 4. Rarity: the SSR aura spins; a lower rarity hides it.
        var aura = rootVisualElement.Q<RarityAura>("detail-aura");
        Assert.That(aura.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        var angleBefore = aura.Angle;
        Step(250);
        Assert.That(aura.Angle, Is.Not.EqualTo(angleBefore).Within(0.1f), "aura should rotate");
        var common = m_Screen.List.Items.First(u => u.Rarity <= 2);
        m_Screen.SelectUnit(common.Id);
        Step(16);
        Assert.That(aura.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        Assert.That(aura.IsSpinning, Is.False);

        // 5. Shine sweeps across SSR badges on its interval.
        m_Screen.ResetState();
        Step(16);
        var shine = rootVisualElement.Query(className: "rarity-shine").ToList().First(s => s.parent.ClassListContains("rarity--4"));
        var leftBefore = shine.resolvedStyle.left;
        Step(UnitListScreenController.ShineIntervalMs);
        Step(300);
        var leftDuring = shine.resolvedStyle.left;
        Debug.Log($"[UI check] shine left {leftBefore:0.0} -> {leftDuring:0.0}");
        Assert.That(leftDuring, Is.GreaterThan(leftBefore + 1f), "shine should move across the badge");

        yield return Filmstrip("select", () => m_Screen.SelectUnit(ssr.Id), 0, 80, 160, 320, 640);
        yield return Filmstrip("shine", () => { }, 0, UnitListScreenController.ShineIntervalMs + 150, 200, 200, 300);

        DebugStatsOverlay.Instance?.SetVisible(false); // back to the default (off)

        Object.Destroy(go);
        Object.Destroy(m_Camera.gameObject);
    }

    // USS transitions only interpolate when time advances through timePerSimulatedFrameMs;
    // PanelSimulator.IncrementCurrentTime makes them jump to the end.
    void Step(long ms)
    {
        simulate.timePerSimulatedFrameMs = ms;
        simulate.FrameUpdate();
        simulate.timePerSimulatedFrameMs = 0;
    }

    List<VisualElement> VisibleRows() =>
        m_Screen.List.ListView.Query(className: "unit-card").ToList()
            .Where(r => r.worldBound.yMax <= m_Screen.List.ListView.worldBound.yMax)
            .OrderBy(r => r.worldBound.y).ToList();

    List<float> Sample(VisualElement element, System.Func<VisualElement, float> read, params long[] atMs)
    {
        var values = new List<float>();
        long now = 0;
        foreach (var t in atMs)
        {
            Step(t - now);
            now = t;
            values.Add(read(element));
        }
        return values;
    }

    /// <summary>Captures the screen at each time offset (cumulative steps) after running <paramref name="start"/>.</summary>
    IEnumerator Filmstrip(string name, System.Action start, params long[] steps)
    {
        m_Screen.ResetState();
        Step(16);
        start();
        for (var i = 0; i < steps.Length; i++)
        {
            Step(steps[i]);
            yield return new WaitForEndOfFrame();
            UiCaptureUtility.Save(CaptureFolder, $"{name}-{i}");
        }
    }

    static void AssertRises(List<float> values, string what)
    {
        for (var i = 1; i < values.Count; i++)
            Assert.That(values[i], Is.GreaterThanOrEqualTo(values[i - 1] - 0.001f), $"{what} should not go down");
        Assert.That(values.Last(), Is.GreaterThan(values.First() + 0.2f), $"{what} should change over time");
    }

    static string Format(IEnumerable<float> values) => string.Join(",", values.Select(v => v.ToString("0.00")));
}
