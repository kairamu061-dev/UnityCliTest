using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.UIElements.TestFramework;
using Object = UnityEngine.Object;

/// <summary>
/// The adventure screen with simulated taps and stepped panel time: the scenario from start to end, every character
/// motion (each leaves rest and comes back to it exactly, with the idle breathing going on underneath), taps that
/// never cut a motion short, the background changes, the info panel, ログ, オート, 非表示 and the end.
/// </summary>
public class AdventureTest : RuntimeUITestFixture
{
    const string CaptureFolder = "Temp/UIStates";

    Camera m_Camera;
    AdvScreenController m_Screen;

    [UnityTest]
    public IEnumerator PlayTheScenario()
    {
        m_Camera = new GameObject("Background").AddComponent<Camera>();
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = Color.black;
        var go = new GameObject("AdventureUI");
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        m_Screen = go.AddComponent<AdvScreenController>();
#if UNITY_EDITOR
        panel.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
        panel.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Adventure/AdvScreen.uxml");
        m_Screen.SetScenario(UnityEditor.AssetDatabase.LoadAssetAtPath<AdvScenario>("Assets/Data/Adventure/Episode1.asset"));
#endif
        go.SetActive(true);
        yield return null;
        SetPanelRenderer(panel);
        simulate.timePerSimulatedFrameMs = 0;
        Step(16);
        // The first line started before the simulated panel time took over (its first tick would see a big jump):
        // start again on simulated time.
        m_Screen.Restart();
        Step(16);
        var view = m_Screen.View;
        var scenario = m_Screen.Scenario;

        // 1. The first line: the classroom, the place and time at the top left, narration typing out, nobody on stage.
        Assert.That(m_Screen.LineIndex, Is.EqualTo(0));
        Assert.That(m_Screen.CurrentBackground, Is.EqualTo("classroom"));
        Assert.That(m_Screen.Place, Is.EqualTo("教室"));
        Assert.That(m_Screen.Time, Does.Contain("16:30"));
        Assert.That(m_Screen.IsTyping, Is.True);
        Assert.That(view.IsOnStage, Is.False);
        Assert.That(Q("adv-name-plate").resolvedStyle.visibility, Is.EqualTo(Visibility.Hidden), "no name for narration");
        Step(600);
        yield return Capture("adv-first");

        // 2. A tap finishes the text; the next tap brings ミナ in: she rises a little as she fades in.
        Tap();
        Assert.That(m_Screen.IsTyping, Is.False);
        Assert.That(m_Screen.ShownText, Is.EqualTo(scenario.lines[0].text));
        Assert.That(m_Screen.LineIndex, Is.EqualTo(0), "the first tap only finished the text");
        Tap();
        Assert.That(m_Screen.LineIndex, Is.EqualTo(1));
        Assert.That(view.IsOnStage, Is.True);
        Step(AdvCharacterView.EnterMs / 2);
        var halfway = view.Presence;
        var risen = view.Slot.resolvedStyle.translate.y;
        yield return Capture("adv-enter-mid");
        Step(AdvCharacterView.EnterMs);
        Debug.Log($"[UI check] enter: presence {halfway:0.00} -> {view.Presence:0.00}, rise {risen:0.0} px -> {view.Slot.resolvedStyle.translate.y:0.0}");
        Assert.That(halfway, Is.InRange(0.1f, 0.9f));
        Assert.That(risen, Is.GreaterThan(1f), "starts a little low");
        Assert.That(view.Presence, Is.EqualTo(1f));
        Assert.That(view.Slot.resolvedStyle.opacity, Is.EqualTo(1f));
        Assert.That(view.Slot.resolvedStyle.translate.y, Is.EqualTo(0f).Within(0.01f));
        Assert.That(Q<Label>("adv-name").text, Is.EqualTo("ミナ"));

        // The picture is sized by the screen's height and stands on the bottom edge; the face is above the window.
        var stage = m_Screen.Stage.worldBound;
        var picture = view.Slot.worldBound; // the slot: the layers inside it breathe and move
        var window = Q("adv-window").worldBound;
        Debug.Log($"[UI check] stage {stage} picture {picture} window {window} info {Q("adv-info").worldBound}");
        Assert.That(picture.height, Is.EqualTo(stage.height * AdvCharacterView.HeightShare).Within(2f));
        Assert.That(picture.yMax, Is.EqualTo(stage.yMax).Within(2f));
        Assert.That(picture.y + picture.height * 0.45f, Is.LessThan(window.y), "the face (top 45% of the picture) stays above the window");

        // 3. Someone else talking dims her; her own line brings her back, with a new expression and a nod.
        NextLine();
        Assert.That(m_Screen.LineIndex, Is.EqualTo(2));
        Assert.That(Q<Label>("adv-name").text, Is.EqualTo("リオ"));
        Step(AdvCharacterView.TintMs + 50);
        Assert.That(view.IsDimmed, Is.True);
        Assert.That(view.Image.resolvedStyle.unityBackgroundImageTintColor.r, Is.LessThan(0.8f));
        yield return Capture("adv-dimmed");
        NextLine();
        Assert.That(m_Screen.LineIndex, Is.EqualTo(3));
        Assert.That(view.ExpressionId, Is.EqualTo("smile"));
        Assert.That(view.CurrentAction, Is.EqualTo(AdvAction.Nod));
        Step(AdvCharacterView.TintMs + 50);
        Assert.That(view.IsDimmed, Is.False);

        // 4. A tap during a motion finishes the text but never jumps the pose, and the motion carries on.
        NextLine(); // はしゃぐ
        Assert.That(m_Screen.LineIndex, Is.EqualTo(4));
        Assert.That(view.CurrentAction, Is.EqualTo(AdvAction.Hop));
        Step(200);
        var before = view.ActionPose;
        Assert.That(m_Screen.IsTyping, Is.True);
        Tap(); // finishes the text
        var after = view.ActionPose;
        Assert.That(m_Screen.IsTyping, Is.False);
        Assert.That(PoseDistance(before, after), Is.LessThan(0.02f), $"the tap moved the pose: {before} -> {after}");
        Assert.That(view.CurrentAction, Is.EqualTo(AdvAction.Hop), "still playing");
        Tap(); // the next line (no motion of its own)
        Assert.That(m_Screen.LineIndex, Is.EqualTo(5));
        Assert.That(view.CurrentAction, Is.EqualTo(AdvAction.Hop), "the next line doesn't stop it either");
        Step((long)AdvCharacterView.Duration(AdvAction.Hop));
        Assert.That(view.ActionPose.IsRest, Is.True);

        // A new motion in the middle of one eases out of the current pose instead of snapping.
        view.Play(AdvAction.Jump);
        Step(260);
        var midJump = view.ActionPose;
        view.Play(AdvAction.Surprise);
        Step(16);
        Debug.Log($"[UI check] blend: mid-jump {midJump} -> first surprise frame {view.ActionPose}");
        Assert.That(PoseDistance(midJump, view.ActionPose), Is.LessThan(0.02f), "eases from where the jump was");
        Step((long)AdvCharacterView.Duration(AdvAction.Surprise));
        Assert.That(view.ActionPose.IsRest, Is.True);

        // 5. Every motion, from the 演出テスト panel: it leaves rest, comes back to it exactly, and the idle breathing
        // goes on underneath the whole time.
        simulate.Click(Q<Button>("adv-demo-toggle"));
        Step(16);
        foreach (AdvAction action in Enum.GetValues(typeof(AdvAction)))
        {
            if (action == AdvAction.None)
                continue;
            simulate.Click(Q<Button>("demo-action-" + action));
            Step(16);
            Assert.That(view.CurrentAction, Is.EqualTo(action), $"{action} starts from its button");
            var duration = AdvCharacterView.Duration(action);
            var maxDistance = 0f;
            var idleFirst = view.IdlePose;
            var samples = new List<string>();
            for (var t = 0f; t < duration; t += duration / 8f)
            {
                Step((long)(duration / 8f));
                maxDistance = Mathf.Max(maxDistance, PoseDistance(view.ActionPose, AdvPose.Rest));
                samples.Add(view.ActionPose.ToString());
                if (action == AdvAction.Jump || action == AdvAction.Spin || action == AdvAction.LeanIn)
                {
                    if (samples.Count == 2 || samples.Count == 4 || samples.Count == 6)
                        yield return Capture($"adv-{action.ToString().ToLowerInvariant()}-{samples.Count / 2}");
                }
            }
            Step(50);
            Debug.Log($"[UI check] {action}: largest move {maxDistance:0.000}; " + string.Join(" | ", samples.GetRange(0, 4)));
            Assert.That(maxDistance, Is.GreaterThan(0.004f), $"{action} moves");
            Assert.That(view.ActionPose.IsRest, Is.True, $"{action} ends exactly at rest");
            var layer = view.ActionLayer.resolvedStyle;
            Assert.That(layer.translate.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(layer.translate.y, Is.EqualTo(0f).Within(0.001f));
            Assert.That(layer.scale.value.x, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(layer.rotate.angle.value, Is.EqualTo(0f).Within(0.001f));
            Assert.That(PoseDistance(idleFirst, view.IdlePose), Is.GreaterThan(0f), "the idle breathing kept going");
        }

        // Expressions cross-fade; positions glide.
        simulate.Click(Q<Button>("demo-expression-angry"));
        Step(AdvCharacterView.ExpressionMs / 2);
        Assert.That(view.Image.resolvedStyle.opacity, Is.InRange(0.2f, 0.8f), "the new face fades in over the old");
        Step(AdvCharacterView.ExpressionMs);
        Assert.That(view.Image.resolvedStyle.opacity, Is.EqualTo(1f));
        simulate.Click(Q<Button>("demo-position-Left"));
        Step(AdvCharacterView.MoveMs / 2);
        Assert.That(view.X, Is.InRange(0.31f, 0.49f), "on the way");
        Step(AdvCharacterView.MoveMs);
        Assert.That(view.X, Is.EqualTo(AdvCharacterView.PositionX(AdvStagePosition.Left)));
        yield return Capture("adv-left-angry");
        simulate.Click(Q<Button>("demo-position-Center"));
        simulate.Click(Q<Button>("demo-expression-normal"));
        Step(AdvCharacterView.MoveMs + 50);
        simulate.Click(Q<Button>("adv-demo-toggle"));
        Step(16);

        // 5b. Rich text: 【流星群】 is typed in the emphasis colour, and no half tag ever shows while typing.
        AdvanceTo(6);
        var sawColour = false;
        for (var i = 0; i < 80 && m_Screen.IsTyping; i++)
        {
            Step(32);
            var shownNow = m_Screen.ShownText;
            Assert.That(System.Text.RegularExpressions.Regex.IsMatch(shownNow, "<[^ >]+$"), Is.False, $"half a tag: {shownNow}");
            sawColour |= shownNow.Contains("<color=" + UiRichText.EmphasisColor + ">【");
        }
        Assert.That(sawColour, Is.True, "the emphasis is coloured while it is being typed");
        Assert.That(m_Screen.ShownText, Does.Contain("<color=" + UiRichText.EmphasisColor + ">【流星群】</color>"));
        Assert.That(Q<Label>("adv-text").enableRichText, Is.True);
        yield return Capture("adv-emphasis");

        // 6. 暗転 to the night street: taps wait while it is dark; the place, the time and the background change.
        AdvanceTo(14);
        NextLine();
        Assert.That(m_Screen.LineIndex, Is.EqualTo(15));
        Assert.That(m_Screen.IsTransitioning, Is.True);
        Step(AdvScreenController.FadeBlackMs / 2);
        Tap();
        Assert.That(m_Screen.LineIndex, Is.EqualTo(15), "a tap while it is dark does nothing");
        Assert.That(Q("adv-black").resolvedStyle.opacity, Is.InRange(0.2f, 0.9f));
        yield return Capture("adv-blackout");
        Step(AdvScreenController.FadeBlackMs);
        Assert.That(m_Screen.IsTransitioning, Is.False);
        Assert.That(m_Screen.CurrentBackground, Is.EqualTo("street_night"));
        Assert.That(m_Screen.Place, Is.EqualTo("学校前の通り"));
        Step(AdvScreenController.FadeBlackMs + 50);
        Assert.That(Q("adv-black").resolvedStyle.opacity, Is.EqualTo(0f));
        NextLine(); // ミナ comes in on the right with a jump
        Assert.That(m_Screen.LineIndex, Is.EqualTo(16));
        Step(AdvCharacterView.EnterMs + 50);
        Assert.That(view.X, Is.EqualTo(AdvCharacterView.PositionX(AdvStagePosition.Right)));
        Step(600);
        yield return Capture("adv-night-right");

        // 7. ログ lists every line so far; a tap closes it without moving on.
        simulate.Click(Q<Button>("adv-log-button"));
        Step(16);
        Assert.That(m_Screen.IsLogOpen, Is.True);
        Assert.That(m_Screen.Log.Count, Is.EqualTo(m_Screen.LineIndex + 1));
        Assert.That(Q("adv-log-list").Q(className: "unity-scroll-view__content-container").childCount, Is.EqualTo(m_Screen.LineIndex + 1));
        yield return Capture("adv-log");
        var line = m_Screen.LineIndex;
        simulate.Click(Q("adv-log").worldBound.center);
        Step(16);
        Assert.That(m_Screen.IsLogOpen, Is.False);
        Assert.That(m_Screen.LineIndex, Is.EqualTo(line));

        // 8. 非表示 hides the window; the next tap shows it again and doesn't move on.
        simulate.Click(Q<Button>("adv-hide"));
        Step(16); // the USS transition starts on the next update
        Step(400);
        Assert.That(Q("adv-window").resolvedStyle.opacity, Is.EqualTo(0f));
        yield return Capture("adv-ui-hidden");
        Tap();
        Step(400);
        Assert.That(m_Screen.IsUiHidden, Is.False);
        Assert.That(Q("adv-window").resolvedStyle.opacity, Is.EqualTo(1f));
        Assert.That(m_Screen.LineIndex, Is.EqualTo(line));

        // 9. オート moves on by itself once a line is shown and read.
        if (m_Screen.IsTyping)
            Tap();
        simulate.Click(Q<Button>("adv-auto"));
        Step(16);
        Assert.That(m_Screen.IsAuto, Is.True);
        var autoFrom = m_Screen.LineIndex;
        Step(AdvScreenController.AutoDelayMs + AdvScreenController.AutoDelayPerCharacterMs * scenario.lines[autoFrom].text.Length + 50);
        Assert.That(m_Screen.LineIndex, Is.EqualTo(autoFrom + 1), "オート went to the next line");
        simulate.Click(Q<Button>("adv-auto"));
        Step(16);
        Assert.That(m_Screen.IsAuto, Is.False);

        // 10. The rooftop, then the end; もう一度 starts over.
        AdvanceTo(22);
        Step(AdvCharacterView.EnterMs + 200);
        Assert.That(m_Screen.CurrentBackground, Is.EqualTo("rooftop"));
        yield return Capture("adv-rooftop");
        AdvanceTo(scenario.lines.Count - 1);
        NextLine();
        Assert.That(m_Screen.IsFinished, Is.True);
        yield return Capture("adv-end");
        simulate.Click(Q<Button>("adv-restart"));
        Step(16);
        Assert.That(m_Screen.IsFinished, Is.False);
        Assert.That(m_Screen.LineIndex, Is.EqualTo(0));
        Assert.That(view.IsOnStage, Is.False);
        Assert.That(m_Screen.CurrentBackground, Is.EqualTo("classroom"));

        Object.Destroy(go);
        Object.Destroy(m_Camera.gameObject);
    }

    VisualElement Q(string name) => rootVisualElement.Q(name);
    T Q<T>(string name) where T : VisualElement => rootVisualElement.Q<T>(name);

    // A real click on the middle of the stage (the character doesn't take clicks, so it reaches the stage).
    void Tap()
    {
        simulate.Click(m_Screen.Stage.worldBound.center + new Vector2(-200f, 0f));
        Step(16);
    }

    // Finishes the text if it is still typing, then goes to the next line.
    void NextLine()
    {
        if (m_Screen.IsTyping)
            Tap();
        Tap();
    }

    // Taps through to line `index`, letting each 暗転 finish.
    void AdvanceTo(int index)
    {
        for (var guard = 0; guard < 200 && m_Screen.LineIndex < index; guard++)
        {
            Tap();
            while (m_Screen.IsTransitioning)
                Step(50);
        }
        Assert.That(m_Screen.LineIndex, Is.EqualTo(index));
    }

    static float PoseDistance(AdvPose a, AdvPose b) =>
        (a.Offset - b.Offset).magnitude + Mathf.Abs(a.Rotate - b.Rotate) / 90f + (a.Scale - b.Scale).magnitude;

    // USS transitions only interpolate when time advances through timePerSimulatedFrameMs.
    void Step(long ms)
    {
        simulate.timePerSimulatedFrameMs = ms;
        simulate.FrameUpdate();
        simulate.timePerSimulatedFrameMs = 0;
    }

    IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save(CaptureFolder, name);
    }
}
