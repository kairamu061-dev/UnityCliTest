using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// Plays the real UiAnimation scene. The Animator runs on game time, so this test samples real frames
/// instead of the UI Test Framework's simulated panel time.
/// </summary>
public class UiAnimationFeaturesTest
{
    const string CaptureFolder = "Temp/UIStates";

    UiAnimationScreenController m_Screen;

    [UnityTest]
    public IEnumerator AnimatorUiClipsAndFilter()
    {
        yield return SceneManager.LoadSceneAsync("UiAnimation");
        yield return new WaitForSeconds(0.3f);
        m_Screen = Object.FindAnyObjectByType<UiAnimationScreenController>();
        Assert.That(m_Screen, Is.Not.Null);
        Assert.That(m_Screen.Root, Is.Not.Null, "the Panel Renderer should have delivered its root");
        var icon = m_Screen.Root.Q("reward-icon");
        var spin = m_Screen.Root.Q("badge-spin");
        var pulse = m_Screen.Root.Q("badge-pulse");
        var floating = m_Screen.Root.Q("badge-float");
        var filterTarget = m_Screen.Root.Q("filter-target");

        // 1. Animator, Idle state: the AnimationClip bobs the icon up and down.
        var idle = new List<float>();
        var spinAngles = new List<float>();
        var pulseScales = new List<float>();
        var floatY = new List<float>();
        var phases = new List<float>();
        for (var i = 0; i < 14; i++)
        {
            yield return new WaitForSeconds(0.1f);
            idle.Add(icon.resolvedStyle.translate.y);
            spinAngles.Add(spin.resolvedStyle.rotate.angle.value);
            pulseScales.Add(pulse.resolvedStyle.scale.value.x);
            floatY.Add(floating.resolvedStyle.translate.y);
            phases.Add(m_Screen.FilterPhase);
        }
        Debug.Log($"[UI check] idle icon y {Range(idle):0.0} px | spin distinct {spinAngles.Distinct().Count()} | pulse {Range(pulseScales):0.00} | float {Range(floatY):0.0} px");
        Assert.That(Range(idle), Is.GreaterThan(8f), "the Idle clip should move the icon");
        Assert.That(m_Screen.RewardAnimator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);

        // 2. UIAnimationClips from USS keep running on their own.
        Assert.That(spinAngles.Distinct().Count(), Is.GreaterThan(5), "BadgeSpin should rotate");
        Assert.That(Range(pulseScales), Is.GreaterThan(0.05f), "BadgePulse should scale");
        Assert.That(Range(floatY), Is.GreaterThan(5f), "BadgeFloat should move");

        // 3. Custom filter: the wave filter is on the element and its phase advances.
        var filter = filterTarget.resolvedStyle.filter.FirstOrDefault();
        Assert.That(filter.type, Is.EqualTo(FilterFunctionType.Custom));
        Assert.That(filter.customDefinition, Is.EqualTo(m_Screen.WaveFilter));
        Assert.That(phases.Distinct().Count(), Is.GreaterThan(5), "the filter phase should animate");
        yield return Capture("animation-idle");

        // 4. Animator trigger: Claim pops the icon, then the state machine returns to Idle.
        m_Screen.Claim();
        var claimScale = new List<float>();
        var sawClaim = false;
        for (var i = 0; i < 8; i++)
        {
            yield return new WaitForSeconds(0.05f);
            claimScale.Add(icon.resolvedStyle.scale.value.x);
            sawClaim |= m_Screen.RewardAnimator.GetCurrentAnimatorStateInfo(0).IsName("Claim");
            if (i == 2)
                yield return Capture("animation-claim");
        }
        Debug.Log($"[UI check] claim icon scale max {claimScale.Max():0.00}");
        Assert.That(sawClaim, Is.True, "the Claim trigger should enter the Claim state");
        Assert.That(claimScale.Max(), Is.GreaterThan(1.15f), "the Claim clip should pop the icon");
        yield return new WaitForSeconds(1.2f);
        Assert.That(m_Screen.RewardAnimator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True, "Claim should return to Idle");

        // 5. animation-play-state: paused freezes the UIAnimationClips.
        m_Screen.SetUiClipsPaused(true);
        yield return null;
        yield return null;
        var frozen = spin.resolvedStyle.rotate.angle.value;
        yield return new WaitForSeconds(0.4f);
        Assert.That(spin.resolvedStyle.rotate.angle.value, Is.EqualTo(frozen).Within(0.5f), "paused clips should not move");
        m_Screen.SetUiClipsPaused(false);
        yield return new WaitForSeconds(0.3f);
        Assert.That(spin.resolvedStyle.rotate.angle.value, Is.Not.EqualTo(frozen).Within(0.5f), "resumed clips should move again");

        // 6. Turning the filter off removes it.
        m_Screen.SetFilterEnabled(false);
        yield return null;
        Assert.That(filterTarget.resolvedStyle.filter.Count(), Is.EqualTo(0));
        yield return Capture("animation-no-filter");

        // 7. Timeline: three tracks start at different times; the Animator is on the UI's parent GameObject.
        var director = m_Screen.SequenceDirector;
        var banner = m_Screen.Root.Q("tl-banner");
        var star3 = m_Screen.Root.Q("tl-star-3");
        var caption = m_Screen.Root.Q("tl-caption");
        m_Screen.PlaySequence();
        var samples = new List<(double t, float banner, float star3, float caption)>();
        while (director.state == UnityEngine.Playables.PlayState.Playing && samples.Count < 80)
        {
            yield return new WaitForSeconds(0.05f);
            samples.Add((director.time, banner.resolvedStyle.opacity, star3.resolvedStyle.scale.value.x, caption.resolvedStyle.opacity));
            if (samples.Count == 30)
                yield return Capture("animation-timeline");
        }
        float At(double from, double to, System.Func<(double t, float banner, float star3, float caption), float> pick) =>
            samples.Where(s => s.t >= from && s.t <= to).Select(pick).DefaultIfEmpty(-1f).Max();
        Debug.Log($"[UI check] timeline: banner@0.5-1.0 {At(0.5, 1.0, s => s.banner):0.00}, star3 before 0.8 {At(0, 0.8, s => s.star3):0.00}, star3@1.0-1.6 {At(1.0, 1.6, s => s.star3):0.00}, caption before 1.25 {At(0, 1.25, s => s.caption):0.00}, caption@1.6-2.2 {At(1.6, 2.2, s => s.caption):0.00}");
        Assert.That(At(0.5, 1.0, s => s.banner), Is.GreaterThan(0.9f), "the Banner track should show the banner");
        Assert.That(At(0, 0.8, s => s.star3), Is.LessThan(0.05f), "the third star starts after the Stars track's offset");
        Assert.That(At(1.0, 1.6, s => s.star3), Is.GreaterThan(0.9f), "the Stars track should pop the stars");
        Assert.That(At(0, 1.25, s => s.caption), Is.LessThan(0.05f), "the Caption track starts at 1.3 s");
        Assert.That(At(1.6, 2.2, s => s.caption), Is.GreaterThan(0.9f), "the Caption track should show the caption");
        Assert.That(m_Screen.RewardAnimator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True, "the reward box's own Animator keeps running");
    }

    static float Range(List<float> values) => values.Max() - values.Min();

    static IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save(CaptureFolder, name);
    }
}
