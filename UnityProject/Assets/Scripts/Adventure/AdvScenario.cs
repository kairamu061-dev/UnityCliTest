using System;
using System.Collections.Generic;
using UnityEngine;

public enum AdvCharacterChange
{
    [InspectorName("そのまま")] Keep,
    [InspectorName("登場")] Enter,
    [InspectorName("退場")] Exit,
}

public enum AdvStagePosition
{
    [InspectorName("そのまま")] Keep,
    [InspectorName("中央")] Center,
    [InspectorName("左")] Left,
    [InspectorName("右")] Right,
}

/// <summary>A one-shot motion of the character. It starts from the pose the character is in and ends at rest.</summary>
public enum AdvAction
{
    [InspectorName("なし")] None,
    [InspectorName("ジャンプ")] Jump,
    [InspectorName("はしゃぐ（2 回跳ねる）")] Hop,
    [InspectorName("うなずく")] Nod,
    [InspectorName("首を振る")] ShakeHead,
    [InspectorName("びっくり")] Surprise,
    [InspectorName("ぷるぷる（怒り）")] Tremble,
    [InspectorName("近づく")] LeanIn,
    [InspectorName("しょんぼり")] Droop,
    [InspectorName("くるっと回る")] Spin,
}

public enum AdvEffect
{
    [InspectorName("なし")] None,
    [InspectorName("フラッシュ")] Flash,
    [InspectorName("画面の揺れ")] ScreenShake,
}

public enum AdvTransition
{
    [InspectorName("クロスフェード")] Crossfade,
    [InspectorName("暗転")] FadeBlack,
    [InspectorName("すぐ切り替え")] Cut,
}

[Serializable]
public sealed class AdvExpression
{
    [Tooltip("行で表情を指定するときの名前（normal、smile など）")]
    public string id = "normal";
    public Sprite image;
}

[Serializable]
public sealed class AdvCharacter
{
    public string name = "";
    public Color color = Color.white;
    [Tooltip("立ち絵。最初のものが既定の表情。声だけの人物なら空でよい")]
    public List<AdvExpression> expressions = new List<AdvExpression>();

    public Sprite Expression(string id)
    {
        foreach (var e in expressions)
            if (e.id == id)
                return e.image;
        return null;
    }

    public string DefaultExpression => expressions.Count > 0 ? expressions[0].id : "";
}

[Serializable]
public sealed class AdvBackground
{
    public string id = "";
    public Sprite image;
}

/// <summary>One line of the scenario. Every empty field means "keep what is on screen".</summary>
[Serializable]
public sealed class AdvLine
{
    [Tooltip("話す人（空ならナレーション）")]
    public string speaker = "";
    [TextArea(2, 4)] public string text = "";

    [Header("背景・情報（空ならそのまま）")]
    public string background = "";
    public AdvTransition transition = AdvTransition.Crossfade;
    public string place = "";
    public string time = "";

    [Header("キャラクター")]
    public AdvCharacterChange character = AdvCharacterChange.Keep;
    [Tooltip("登場させる人物（空なら話す人）")]
    public string who = "";
    public AdvStagePosition position = AdvStagePosition.Keep;
    [Tooltip("表情（空ならそのまま）")]
    public string expression = "";
    public AdvAction action = AdvAction.None;

    [Header("画面効果")]
    public AdvEffect effect = AdvEffect.None;
}

/// <summary>
/// An adventure scene as data: the cast with their pictures, the backgrounds, and the lines in order.
/// The adventure screen plays it; <see cref="AdvScenarioValidator"/> checks it (the EditMode tests run it on every scenario).
/// </summary>
[CreateAssetMenu(menuName = "Game/Adventure Scenario", fileName = "AdvScenario")]
public sealed class AdvScenario : ScriptableObject
{
    public string chapter = "";
    public List<AdvCharacter> characters = new List<AdvCharacter>();
    public List<AdvBackground> backgrounds = new List<AdvBackground>();
    public List<AdvLine> lines = new List<AdvLine>();

    public AdvCharacter Character(string name)
    {
        foreach (var c in characters)
            if (c.name == name)
                return c;
        return null;
    }

    public Sprite Background(string id)
    {
        foreach (var b in backgrounds)
            if (b.id == id)
                return b.image;
        return null;
    }
}

/// <summary>Finds mistakes in a scenario: names, expressions and backgrounds that don't exist, and so on.</summary>
public static class AdvScenarioValidator
{
    /// <summary>【】 and &lt;color&gt; that are opened and not closed (or the other way round) would colour the rest of the line.</summary>
    public static void CheckMarkup(string text, string at, List<string> issues)
    {
        if (Count(text, "【") != Count(text, "】"))
            issues.Add($"{at}: 【 と 】 の数が合っていません");
        if (Count(text, "<color") != Count(text, "</color>"))
            issues.Add($"{at}: <color> と </color> の数が合っていません");
    }

    static int Count(string text, string part)
    {
        var count = 0;
        for (var i = text.IndexOf(part, System.StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, System.StringComparison.Ordinal))
            count++;
        return count;
    }

    public static List<string> Validate(AdvScenario scenario)
    {
        var issues = new List<string>();
        if (scenario.lines.Count == 0)
        {
            issues.Add("行がありません");
            return issues;
        }
        if (string.IsNullOrEmpty(scenario.lines[0].background))
            issues.Add("1 行目で背景を決めてください");
        foreach (var c in scenario.characters)
            foreach (var e in c.expressions)
                if (e.image == null)
                    issues.Add($"{c.name} の表情「{e.id}」に画像がありません");
        foreach (var b in scenario.backgrounds)
            if (b.image == null)
                issues.Add($"背景「{b.id}」に画像がありません");

        AdvCharacter onStage = null;
        for (var i = 0; i < scenario.lines.Count; i++)
        {
            var line = scenario.lines[i];
            var at = $"{i + 1} 行目";
            if (string.IsNullOrWhiteSpace(line.text))
                issues.Add($"{at}: 文章がありません");
            else
                CheckMarkup(line.text, at, issues);
            if (!string.IsNullOrEmpty(line.speaker) && scenario.Character(line.speaker) == null)
                issues.Add($"{at}: 話す人「{line.speaker}」が登場人物にいません");
            if (!string.IsNullOrEmpty(line.background) && scenario.Background(line.background) == null)
                issues.Add($"{at}: 背景「{line.background}」がありません");
            if (line.character == AdvCharacterChange.Enter)
            {
                var name = string.IsNullOrEmpty(line.who) ? line.speaker : line.who;
                onStage = scenario.Character(name);
                if (onStage == null || onStage.expressions.Count == 0)
                {
                    issues.Add($"{at}: 登場させる「{name}」の立ち絵がありません");
                    onStage = null;
                }
            }
            var needsCharacter = !string.IsNullOrEmpty(line.expression) || line.action != AdvAction.None || line.position != AdvStagePosition.Keep;
            if (needsCharacter && onStage == null)
                issues.Add($"{at}: 表情・動き・位置の指定がありますが、キャラクターが登場していません");
            if (!string.IsNullOrEmpty(line.expression) && onStage != null && onStage.Expression(line.expression) == null)
                issues.Add($"{at}: {onStage.name} に表情「{line.expression}」がありません");
            if (line.character == AdvCharacterChange.Exit)
                onStage = null;
        }
        return issues;
    }
}
