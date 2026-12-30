using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Timeline;
using UnityEngine.UIElements;

/// <summary>
/// The Timeline cutscene: every track is bound, it starts on black and plays by itself, the camera cuts between
/// shots and moves smoothly within one, the walking mannequin's planted foot doesn't slide, the motions and captions
/// come at their times, and スキップ / もう一度見る work.
/// </summary>
public class CutsceneTest
{
    [UnityTest]
    public IEnumerator Cutscene_PlaysItsShotsLinesAndMotions()
    {
        yield return SceneManager.LoadSceneAsync("Cutscene");
        var screen = Object.FindAnyObjectByType<CutsceneScreen>();
        Assert.That(screen, Is.Not.Null);
        var director = screen.Director;
        var timeline = (TimelineAsset)director.playableAsset;
        foreach (var output in timeline.outputs)
            Assert.That(director.GetGenericBinding(output.sourceObject), Is.Not.Null, output.streamName + " is bound");
        Assert.That(screen.Fade, Is.EqualTo(1f).Within(0.01f), "starts on black");
        yield return new WaitForSeconds(1.0f);
        Assert.That(director.state, Is.EqualTo(PlayState.Playing));
        Assert.That(director.time, Is.GreaterThan(0.2));
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "cutscene-start");

        // From here, frames are evaluated at chosen times.
        director.Pause();
        var camera = Camera.main;
        var sora = GameObject.Find("Sora").GetComponentInChildren<Animator>();
        var kuro = GameObject.Find("Kuro").GetComponentInChildren<Animator>();
        void At(double t) { director.time = t; director.Evaluate(); }
        TrackAsset Track(string name) => timeline.GetOutputTracks().First(t => t.name == name);

        // 1. Shots: a cut between two shots, a smooth move within one.
        var shots = Track("Camera").GetClips().OrderBy(c => c.start).ToList();
        Assert.That(shots.Count, Is.GreaterThanOrEqualTo(4));
        for (var i = 1; i < shots.Count; i++)
        {
            At(shots[i].start - 0.02);
            var before = camera.transform.position;
            At(shots[i].start + 0.02);
            var after = camera.transform.position;
            At(shots[i].start + 0.06);
            var within = Vector3.Distance(after, camera.transform.position);
            Assert.That(Vector3.Distance(before, after), Is.GreaterThan(0.5f), $"a cut into {shots[i].displayName}");
            Assert.That(within, Is.LessThan(0.05f), $"no jump inside {shots[i].displayName}");
        }

        // 2. Walking in: the planted foot stays put while the body moves at the walk's speed.
        var walkIn = Track("Sora Move").GetClips().OrderBy(c => c.start).First();
        var slides = new System.Collections.Generic.List<float>();
        var left = sora.GetBoneTransform(HumanBodyBones.LeftFoot);
        var right = sora.GetBoneTransform(HumanBodyBones.RightFoot);
        const double step = 1.0 / 60.0;
        for (var t = walkIn.start + 0.4; t < walkIn.end - 0.3; t += step)
        {
            At(t);
            var planted = left.position.y < right.position.y ? left : right;
            var p0 = planted.position;
            At(t + step);
            // Only while that foot is down (the ankle at its standing height), not as it lifts or lands.
            if (p0.y < 0.1f && planted.position.y < 0.1f)
                slides.Add(Vector3.Distance(p0, planted.position) / (float)step);
        }
        var speed = ((ActorMoveClip)walkIn.asset).Speed(walkIn.duration);
        slides.Sort();
        var typical = slides[slides.Count / 2];
        var high = slides[(int)(slides.Count * 0.9f)];
        Debug.Log($"[UI check] cutscene walk: body {speed:0.00} m/s, planted foot slides {typical:0.00} m/s (median), {high:0.00} m/s (90%), {slides.Count} frames down");
        Assert.That(slides.Count, Is.GreaterThan(20));
        Assert.That(typical, Is.LessThan(speed * 0.15f), "the planted foot stays put");
        Assert.That(high, Is.LessThan(speed * 0.35f));

        // 3. Motions at their times: Sora waves, both bow.
        var soraMotion = Track("Sora Motion").GetClips().ToList();
        var wave = soraMotion.First(c => c.displayName == "Wave");
        At(wave.start + 1.2);
        Assert.That(sora.GetBoneTransform(HumanBodyBones.RightHand).position.y, Is.GreaterThan(sora.GetBoneTransform(HumanBodyBones.Head).position.y), "Sora waves");
        At(wave.start - 0.5);
        var soraHead = sora.GetBoneTransform(HumanBodyBones.Head).position.y;
        var kuroHead = kuro.GetBoneTransform(HumanBodyBones.Head).position.y;
        var bow = soraMotion.First(c => c.displayName == "Bow");
        At(bow.start + 1.0);
        Assert.That(sora.GetBoneTransform(HumanBodyBones.Head).position.y, Is.LessThan(soraHead - 0.08f), "Sora bows");
        Assert.That(kuro.GetBoneTransform(HumanBodyBones.Head).position.y, Is.LessThan(kuroHead - 0.08f), "Kuro bows");
        // They face each other for it.
        var facing = Vector3.Dot(sora.transform.forward, kuro.transform.forward);
        Assert.That(facing, Is.LessThan(-0.9f));

        // 4. Every caption shows its line in the middle of its clip, and none between them.
        foreach (var c in Track("Captions").GetClips())
        {
            At(c.start + c.duration / 2);
            var caption = (CaptionClip)c.asset;
            Assert.That(screen.CaptionText, Is.EqualTo(caption.text));
            Assert.That(screen.CaptionAlpha, Is.EqualTo(1f).Within(0.01f));
            Assert.That(screen.CaptionSpeaker, Is.EqualTo(caption.speaker));
        }
        var firstLine = Track("Captions").GetClips().OrderBy(c => c.start).ElementAt(1);
        At(firstLine.start - 0.05);
        Assert.That(screen.CaptionText, Is.Null.Or.EqualTo(""), "nothing between lines");
        At(shots[2].start + 1.0);
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "cutscene-shot3");

        // 5. スキップ: to the end title on black, with もう一度見る; that plays it from the start.
        director.Play();
        var skip = screen.Root.Q<Button>("cs-skip");
        using (var e = NavigationSubmitEvent.GetPooled()) { e.target = skip; skip.SendEvent(e); }
        yield return null;
        Assert.That(screen.IsFinished, Is.True);
        Assert.That(screen.CaptionText, Is.EqualTo("おしまい"));
        Assert.That(screen.Fade, Is.EqualTo(1f).Within(0.01f));
        var replay = screen.Root.Q<Button>("cs-replay");
        Assert.That(screen.Root.Q("cs-end-buttons").ClassListContains("is-shown"), Is.True);
        Assert.That(screen.Root.Q<Button>("cs-finish").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "no map to go back to from the home screen");
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save("Temp/UIStates", "cutscene-end");
        using (var e = NavigationSubmitEvent.GetPooled()) { e.target = replay; replay.SendEvent(e); }
        yield return new WaitForSeconds(0.3f);
        Assert.That(screen.IsFinished, Is.False);
        Assert.That(director.state, Is.EqualTo(PlayState.Playing));
        Assert.That(director.time, Is.InRange(0.1, 1.0));
        Assert.That(screen.Root.Q("cs-end-buttons").ClassListContains("is-shown"), Is.False);
    }
}
