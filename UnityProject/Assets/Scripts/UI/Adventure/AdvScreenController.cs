using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// An adventure-game screen that plays an <see cref="AdvScenario"/>: a background, the place and time at the top left,
/// a character picture in the middle that moves (<see cref="AdvCharacterView"/>), and the text window at the bottom.
/// A tap finishes the line being typed, or goes to the next line. A tap never cuts a character's motion short: the
/// next line's motion starts from wherever the last one is. Taps wait only while the screen is dark (暗転).
/// ログ shows the lines so far, オート moves on by itself, 非表示 hides the window, and 演出テスト has a button for
/// every motion and effect.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class AdvScreenController : MonoBehaviour
{
    public const float CharactersPerSecond = 32f;
    public const long CrossfadeMs = 600;
    /// <summary>Each half of a 暗転: to black, then back.</summary>
    public const long FadeBlackMs = 350;
    public const long FlashMs = 380;
    public const long ShakeMs = 420;
    public const long AutoDelayMs = 1100;
    public const long AutoDelayPerCharacterMs = 25;

    [SerializeField] AdvScenario scenario;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    readonly List<IVisualElementScheduledItem> m_Motions = new List<IVisualElementScheduledItem>();
    readonly List<(Button button, Action action)> m_Wired = new List<(Button, Action)>();
    readonly List<(string speaker, string text)> m_Log = new List<(string, string)>();

    VisualElement m_Stage;
    VisualElement m_BgBack;
    VisualElement m_BgFront;
    VisualElement m_Flash;
    VisualElement m_Black;
    VisualElement m_Info;
    Label m_InfoChapter;
    Label m_InfoPlace;
    Label m_InfoTime;
    VisualElement m_NamePlate;
    Label m_Name;
    Label m_Text;
    Label m_Next;
    VisualElement m_Demo;
    VisualElement m_LogPanel;
    ScrollView m_LogList;
    VisualElement m_End;
    Button m_AutoButton;
    UiTypewriter m_Typewriter;
    IVisualElementScheduledItem m_NextBlink;
    IVisualElementScheduledItem m_AutoNext;
    IVisualElementScheduledItem m_BackgroundFade;

    public AdvScenario Scenario => scenario;
    public VisualElement Root { get; private set; }
    public AdvCharacterView View { get; private set; }
    public int LineIndex { get; private set; } = -1;
    public AdvLine CurrentLine => scenario != null && LineIndex >= 0 && LineIndex < scenario.lines.Count ? scenario.lines[LineIndex] : null;
    /// <summary>True while the screen goes dark and back for a 暗転: taps wait.</summary>
    public bool IsTransitioning { get; private set; }
    public bool IsTyping => m_Typewriter != null && m_Typewriter.IsTyping;
    /// <summary>The text window's contents, with its rich text tags.</summary>
    public string ShownText => m_Text?.text;
    public string CurrentBackground { get; private set; } = "";
    public string Place => m_InfoPlace?.text;
    public string Time => m_InfoTime?.text;
    public bool IsAuto { get; private set; }
    public bool IsUiHidden { get; private set; }
    public bool IsLogOpen => m_LogPanel != null && m_LogPanel.ClassListContains("adv-log--open");
    public bool IsFinished => m_End != null && m_End.ClassListContains("adv-end--open");
    public IReadOnlyList<(string speaker, string text)> Log => m_Log;
    public VisualElement Stage => m_Stage;

    /// <summary>For tests and tools: the scenario to play instead of the serialized one, before the UI is built.</summary>
    public void SetScenario(AdvScenario value) => scenario = value;

    void Awake()
    {
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDestroy()
    {
        if (m_PanelRenderer)
            m_PanelRenderer.UnregisterUIReloadCallback(OnUIReload);
        Detach();
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion || scenario == null)
            return;
        m_UIVersion = version;
        Detach();
        Root = root;
        m_Stage = root.Q("adv-stage");
        m_BgBack = root.Q("bg-back");
        m_BgFront = root.Q("bg-front");
        m_Flash = root.Q("adv-flash");
        m_Black = root.Q("adv-black");
        m_Info = root.Q("adv-info");
        m_InfoChapter = root.Q<Label>("info-chapter");
        m_InfoPlace = root.Q<Label>("info-place");
        m_InfoTime = root.Q<Label>("info-time");
        m_NamePlate = root.Q("adv-name-plate");
        m_Name = root.Q<Label>("adv-name");
        m_Text = root.Q<Label>("adv-text");
        m_Next = root.Q<Label>("adv-next");
        m_Demo = root.Q("adv-demo");
        m_LogPanel = root.Q("adv-log");
        m_LogList = root.Q<ScrollView>("adv-log-list");
        m_End = root.Q("adv-end");
        m_AutoButton = root.Q<Button>("adv-auto");

        View = new AdvCharacterView(m_Stage, root);
        m_Typewriter = new UiTypewriter(m_Text, CharactersPerSecond);
        m_Typewriter.Completed += OnTextCompleted;
        m_Stage.RegisterCallback<ClickEvent>(OnStageClicked);
        m_LogPanel.RegisterCallback<ClickEvent>(_ => SetLogOpen(false));
        m_NextBlink = m_Next.schedule.Execute(() => m_Next.ToggleInClassList("adv-window__next--dim")).Every(450);

        Wire("adv-log-button", () => SetLogOpen(true));
        Wire("adv-auto", () => SetAuto(!IsAuto));
        Wire("adv-hide", () => SetUiHidden(true));
        Wire("adv-demo-toggle", () => m_Demo.ToggleInClassList("adv-demo--open"));
        Wire("adv-restart", Restart);
        // Opened from the story map as a stage: at the end, マップに戻る clears it there.
        Wire("adv-finish", SceneNavigator.Finish);
        m_End.EnableInClassList("adv-end--from-map", SceneNavigator.HasReturn);
        BuildDemo();
        Restart();
    }

    void Detach()
    {
        foreach (var motion in m_Motions)
            motion.Pause();
        m_Motions.Clear();
        m_AutoNext?.Pause();
        m_BackgroundFade?.Pause();
        m_NextBlink?.Pause();
        m_Typewriter?.Stop();
        View?.Dispose();
        View = null;
        m_Stage?.UnregisterCallback<ClickEvent>(OnStageClicked);
        foreach (var (button, action) in m_Wired)
            button.clicked -= action;
        m_Wired.Clear();
    }

    // ---- Playing the scenario ----

    /// <summary>From the first line, with nothing on stage.</summary>
    public void Restart()
    {
        foreach (var motion in m_Motions)
            motion.Pause();
        m_Motions.Clear();
        m_AutoNext?.Pause();
        m_BackgroundFade?.Pause();
        IsTransitioning = false;
        m_Black.style.opacity = 0f;
        m_Flash.style.opacity = 0f;
        m_Stage.style.translate = StyleKeyword.Null;
        View.Clear();
        CurrentBackground = "";
        m_BgBack.style.backgroundImage = StyleKeyword.Null;
        m_BgFront.style.backgroundImage = StyleKeyword.Null;
        m_InfoChapter.text = scenario.chapter;
        m_InfoPlace.text = "";
        m_InfoTime.text = "";
        m_Log.Clear();
        m_LogList.Clear();
        m_End.RemoveFromClassList("adv-end--open");
        SetUiHidden(false);
        ShowLine(0);
    }

    /// <summary>The tap: finish the text, or go to the next line. Never touches the character's motion.</summary>
    public void Tap()
    {
        if (IsLogOpen)
        {
            SetLogOpen(false);
            return;
        }
        if (IsUiHidden)
        {
            SetUiHidden(false);
            return;
        }
        if (IsFinished || IsTransitioning)
            return;
        if (IsTyping)
        {
            m_Typewriter.Finish();
            return;
        }
        Next();
    }

    void OnStageClicked(ClickEvent evt) => Tap();

    void Next()
    {
        m_AutoNext?.Pause();
        if (LineIndex + 1 < scenario.lines.Count)
            ShowLine(LineIndex + 1);
        else
            m_End.AddToClassList("adv-end--open");
    }

    void ShowLine(int index)
    {
        LineIndex = index;
        var line = scenario.lines[index];
        var changesBackground = !string.IsNullOrEmpty(line.background) && line.background != CurrentBackground;
        if (changesBackground && line.transition == AdvTransition.FadeBlack && CurrentBackground != "")
        {
            // 暗転: to black, change everything while dark, then back; the text starts as the light comes back.
            IsTransitioning = true;
            m_Typewriter.Stop();
            m_Text.text = "";
            m_Next.style.visibility = Visibility.Hidden;
            Tween(FadeBlackMs, t => m_Black.style.opacity = t, () =>
            {
                SetBackground(line.background, AdvTransition.Cut);
                ApplyStage(line);
                IsTransitioning = false;
                StartText(line);
                Tween(FadeBlackMs, t => m_Black.style.opacity = 1f - t);
            });
            return;
        }
        if (changesBackground)
            SetBackground(line.background, CurrentBackground == "" ? AdvTransition.Cut : line.transition);
        ApplyStage(line);
        StartText(line);
    }

    // Everything on the line except the text: place and time, the character, the effect.
    void ApplyStage(AdvLine line)
    {
        var infoChanged = false;
        if (!string.IsNullOrEmpty(line.place) && line.place != m_InfoPlace.text)
        {
            m_InfoPlace.text = line.place;
            infoChanged = true;
        }
        if (!string.IsNullOrEmpty(line.time) && line.time != m_InfoTime.text)
        {
            m_InfoTime.text = line.time;
            infoChanged = true;
        }
        if (infoChanged)
            Track(UiMotion.PlayFrom(m_Info, "adv-info--enter"));

        switch (line.character)
        {
            case AdvCharacterChange.Enter:
                var who = scenario.Character(string.IsNullOrEmpty(line.who) ? line.speaker : line.who);
                if (who != null && who.expressions.Count > 0)
                    View.Enter(who, line.expression, line.position == AdvStagePosition.Keep ? AdvStagePosition.Center : line.position);
                break;
            case AdvCharacterChange.Exit:
                View.Exit();
                break;
        }
        if (line.character != AdvCharacterChange.Enter)
        {
            View.SetExpression(line.expression);
            View.MoveTo(line.position);
        }
        View.Play(line.action);
        // Someone else talking dims the picture; the character's own lines and narration don't.
        View.SetDimmed(View.IsOnStage && !string.IsNullOrEmpty(line.speaker) && View.Character != null && line.speaker != View.Character.name);
        PlayEffect(line.effect);
    }

    void StartText(AdvLine line)
    {
        var narration = string.IsNullOrEmpty(line.speaker);
        m_NamePlate.style.visibility = narration ? Visibility.Hidden : Visibility.Visible;
        m_Name.text = line.speaker;
        var character = narration ? null : scenario.Character(line.speaker);
        m_NamePlate.style.backgroundColor = character != null ? character.color : new Color(0.96f, 0.81f, 0.42f);
        m_Text.EnableInClassList("adv-window__text--narration", narration);
        m_Next.style.visibility = Visibility.Hidden;
        m_Log.Add((line.speaker, line.text));
        AddLogEntry(line.speaker, line.text, character);
        m_Typewriter.Start(UiRichText.Format(line.text));
    }

    void OnTextCompleted()
    {
        m_Next.style.visibility = Visibility.Visible;
        if (!IsAuto || CurrentLine == null)
            return;
        m_AutoNext?.Pause();
        var delay = AutoDelayMs + AutoDelayPerCharacterMs * CurrentLine.text.Length;
        m_AutoNext = m_Stage.schedule.Execute(() =>
        {
            if (IsAuto && !IsTyping && !IsTransitioning && !IsLogOpen && !IsUiHidden)
                Next();
        }).StartingIn(delay);
    }

    // ---- Background and effects ----

    /// <summary>Changes the background; a cross-fade lays the new one over the old and fades it in.</summary>
    public void SetBackground(string id, AdvTransition transition)
    {
        var sprite = scenario.Background(id);
        if (sprite == null)
            return;
        CurrentBackground = id;
        m_BackgroundFade?.Pause();
        if (transition == AdvTransition.Crossfade && m_BgFront.style.backgroundImage.value.sprite != null)
        {
            m_BgBack.style.backgroundImage = m_BgFront.style.backgroundImage;
            m_BgFront.style.backgroundImage = new StyleBackground(sprite);
            m_BgFront.style.opacity = 0f;
            m_BackgroundFade = Tween(CrossfadeMs, t => m_BgFront.style.opacity = t);
            return;
        }
        m_BgFront.style.backgroundImage = new StyleBackground(sprite);
        m_BgFront.style.opacity = 1f;
    }

    public void PlayEffect(AdvEffect effect)
    {
        switch (effect)
        {
            case AdvEffect.Flash:
                Tween(FlashMs, t => m_Flash.style.opacity = 0.85f * (1f - t) * (1f - t));
                break;
            case AdvEffect.ScreenShake:
                Tween(ShakeMs, t =>
                {
                    var strength = 16f * (1f - t);
                    var phase = t * ShakeMs * 0.07f;
                    m_Stage.style.translate = new Translate(Mathf.Sin(phase * 2.3f) * strength, Mathf.Cos(phase * 3.1f) * strength * 0.6f);
                }, () => m_Stage.style.translate = StyleKeyword.Null);
                break;
        }
    }

    /// <summary>A dark flash with no change of scene (for the 演出テスト panel).</summary>
    public void PlayBlackout()
    {
        Tween(FadeBlackMs, t => m_Black.style.opacity = t, () => Tween(FadeBlackMs, t => m_Black.style.opacity = 1f - t));
    }

    // ---- Buttons ----

    public void SetAuto(bool on)
    {
        IsAuto = on;
        m_AutoButton.EnableInClassList("is-on", on);
        if (on && !IsTyping)
            OnTextCompleted();
        if (!on)
            m_AutoNext?.Pause();
    }

    public void SetUiHidden(bool hidden)
    {
        IsUiHidden = hidden;
        Root.Q("screen").EnableInClassList("adv--ui-hidden", hidden);
    }

    public void SetLogOpen(bool open)
    {
        m_LogPanel.EnableInClassList("adv-log--open", open);
        if (open)
            m_LogList.schedule.Execute(() => m_LogList.scrollOffset = new Vector2(0f, float.MaxValue));
    }

    void AddLogEntry(string speaker, string text, AdvCharacter character)
    {
        var entry = new VisualElement();
        entry.AddToClassList("adv-log__entry");
        if (!string.IsNullOrEmpty(speaker))
        {
            var name = new Label(speaker);
            name.AddToClassList("adv-log__speaker");
            name.style.color = character != null ? character.color : Color.white;
            entry.Add(name);
        }
        var body = new Label(UiRichText.Format(text));
        body.AddToClassList("adv-log__text");
        entry.Add(body);
        m_LogList.Add(entry);
    }

    // Every motion and effect on a button, to look at each one on demand.
    void BuildDemo()
    {
        m_Demo.Clear();
        AdvCharacter cast = null;
        foreach (var c in scenario.characters)
            if (c.expressions.Count > 0)
            {
                cast = c;
                break;
            }

        void EnsureOnStage()
        {
            if (!View.IsOnStage && cast != null)
                View.Enter(cast, View.ExpressionId, AdvStagePosition.Keep);
        }

        VisualElement Section(string heading)
        {
            var label = new Label(heading);
            label.AddToClassList("adv-demo__heading");
            m_Demo.Add(label);
            var row = new VisualElement();
            row.AddToClassList("adv-demo__row");
            m_Demo.Add(row);
            return row;
        }

        void Add(VisualElement row, string name, string text, Action action)
        {
            var button = new Button { name = name, text = text };
            button.AddToClassList("adv-demo__button");
            row.Add(button);
            Wire(button, action);
        }

        var actions = Section("動き");
        foreach (AdvAction action in Enum.GetValues(typeof(AdvAction)))
        {
            if (action == AdvAction.None)
                continue;
            var a = action;
            Add(actions, "demo-action-" + a, ActionLabel(a), () =>
            {
                EnsureOnStage();
                View.Play(a);
            });
        }
        if (cast != null)
        {
            var faces = Section("表情");
            foreach (var expression in cast.expressions)
            {
                var id = expression.id;
                Add(faces, "demo-expression-" + id, id, () =>
                {
                    EnsureOnStage();
                    View.SetExpression(id);
                });
            }
        }
        var stage = Section("登場・位置");
        Add(stage, "demo-enter", "登場", () =>
        {
            if (cast != null)
                View.Enter(cast, View.ExpressionId, AdvStagePosition.Keep);
        });
        Add(stage, "demo-exit", "退場", () => View.Exit());
        foreach (var position in new[] { AdvStagePosition.Left, AdvStagePosition.Center, AdvStagePosition.Right })
        {
            var p = position;
            Add(stage, "demo-position-" + p, p == AdvStagePosition.Left ? "左" : p == AdvStagePosition.Right ? "右" : "中央", () =>
            {
                EnsureOnStage();
                View.MoveTo(p);
            });
        }
        Add(stage, "demo-dim", "暗くする", () => View.SetDimmed(!View.IsDimmed));
        var effects = Section("画面効果");
        Add(effects, "demo-flash", "フラッシュ", () => PlayEffect(AdvEffect.Flash));
        Add(effects, "demo-shake", "画面の揺れ", () => PlayEffect(AdvEffect.ScreenShake));
        Add(effects, "demo-blackout", "暗転", PlayBlackout);
        var backgrounds = Section("背景（クロスフェード）");
        foreach (var bg in scenario.backgrounds)
        {
            var id = bg.id;
            Add(backgrounds, "demo-bg-" + id, id, () => SetBackground(id, AdvTransition.Crossfade));
        }
    }

    public static string ActionLabel(AdvAction action) => action switch
    {
        AdvAction.Jump => "ジャンプ",
        AdvAction.Hop => "はしゃぐ",
        AdvAction.Nod => "うなずく",
        AdvAction.ShakeHead => "首を振る",
        AdvAction.Surprise => "びっくり",
        AdvAction.Tremble => "ぷるぷる",
        AdvAction.LeanIn => "近づく",
        AdvAction.Droop => "しょんぼり",
        AdvAction.Spin => "くるっと回る",
        _ => action.ToString(),
    };

    // ---- Helpers ----

    void Wire(string buttonName, Action action)
    {
        var button = Root.Q<Button>(buttonName);
        if (button != null)
            Wire(button, action);
    }

    void Wire(Button button, Action action)
    {
        button.clicked += action;
        m_Wired.Add((button, action));
    }

    // Runs `step` with 0 → 1 over `durationMs` on panel time, then `done`.
    IVisualElementScheduledItem Tween(long durationMs, Action<float> step, Action done = null)
    {
        long elapsed = 0;
        IVisualElementScheduledItem item = null;
        step(0f);
        item = m_Stage.schedule.Execute(timer =>
        {
            elapsed += timer.deltaTime;
            var t = Mathf.Clamp01(elapsed / (float)durationMs);
            step(t);
            if (t < 1f)
                return;
            item.Pause();
            done?.Invoke();
        }).Every(16);
        Track(item);
        return item;
    }

    void Track(IVisualElementScheduledItem item)
    {
        if (m_Motions.Count > 100)
            m_Motions.RemoveAll(m => !m.isActive);
        m_Motions.Add(item);
    }
}
