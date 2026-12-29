using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Runs AdvScenarioValidator over every adventure scenario in the project, and checks that the validator catches each
/// kind of mistake. Also checks the motions themselves: each one starts and ends at rest.
/// </summary>
public class AdvScenarioTests
{
    static IEnumerable<TestCaseData> Scenarios() =>
        AssetDatabase.FindAssets("t:" + nameof(AdvScenario))
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(path => new TestCaseData(AssetDatabase.LoadAssetAtPath<AdvScenario>(path)).SetName("Scenario " + System.IO.Path.GetFileNameWithoutExtension(path)));

    [TestCaseSource(nameof(Scenarios))]
    public void Scenario_HasNoIssues(AdvScenario scenario)
    {
        var issues = AdvScenarioValidator.Validate(scenario);
        Assert.That(issues, Is.Empty, string.Join("\n", issues));
    }

    [Test]
    public void Validator_CatchesEachKindOfMistake()
    {
        var s = ScriptableObject.CreateInstance<AdvScenario>();
        var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
        var mina = new AdvCharacter { name = "ミナ" };
        mina.expressions.Add(new AdvExpression { id = "normal", image = sprite });
        s.characters.Add(mina);
        s.backgrounds.Add(new AdvBackground { id = "room", image = sprite });
        s.lines.Add(new AdvLine { text = "背景がない" });
        s.lines.Add(new AdvLine { speaker = "だれか", text = "知らない人" });
        s.lines.Add(new AdvLine { text = "ない背景", background = "sea" });
        s.lines.Add(new AdvLine { speaker = "ミナ", text = "登場前のジャンプ", action = AdvAction.Jump });
        s.lines.Add(new AdvLine { speaker = "ミナ", text = "登場", character = AdvCharacterChange.Enter });
        s.lines.Add(new AdvLine { speaker = "ミナ", text = "ない表情", expression = "angry" });
        s.lines.Add(new AdvLine { speaker = "ミナ", text = "" });

        var issues = AdvScenarioValidator.Validate(s);
        Debug.Log("[UI check] adventure validator: " + string.Join(" / ", issues));
        Assert.That(issues, Has.Some.Contains("1 行目で背景"));
        Assert.That(issues, Has.Some.Contains("「だれか」が登場人物にいません"));
        Assert.That(issues, Has.Some.Contains("背景「sea」がありません"));
        Assert.That(issues, Has.Some.Contains("4 行目: 表情・動き・位置の指定がありますが"));
        Assert.That(issues, Has.Some.Contains("表情「angry」がありません"));
        Assert.That(issues, Has.Some.Contains("7 行目: 文章がありません"));
        Assert.That(issues, Has.None.Contains("5 行目"), "a valid entrance is not a mistake");
        Object.DestroyImmediate(s);
    }

    [Test]
    public void EveryAction_StartsAndEndsAtRest()
    {
        foreach (AdvAction action in System.Enum.GetValues(typeof(AdvAction)))
        {
            if (action == AdvAction.None)
                continue;
            var duration = AdvCharacterView.Duration(action);
            Assert.That(duration, Is.GreaterThan(0f), action.ToString());
            Assert.That(Distance(AdvCharacterView.Pose(action, 0f)), Is.LessThan(0.01f), $"{action} starts near rest");
            Assert.That(AdvCharacterView.Pose(action, duration).IsRest, Is.True, $"{action} ends at rest");
            var moved = 0f;
            for (var t = 0f; t < duration; t += 10f)
                moved = Mathf.Max(moved, Distance(AdvCharacterView.Pose(action, t)));
            Assert.That(moved, Is.GreaterThan(0.004f), $"{action} moves");
        }
    }

    static float Distance(AdvPose p) => p.Offset.magnitude + Mathf.Abs(p.Rotate) / 90f + (p.Scale - Vector2.one).magnitude;
}
