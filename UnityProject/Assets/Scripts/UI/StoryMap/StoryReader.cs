using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The story window over the map: one line at a time, typed out on panel time. A tap finishes the line
/// being typed, or moves to the next one; after the last line (or スキップ) the window closes and reports back.
/// </summary>
public sealed class StoryReader
{
    public const float CharactersPerSecond = 40f;
    public const string HiddenClass = "story-reader--hidden";

    readonly VisualElement m_Root;
    readonly Label m_Chapter;
    readonly VisualElement m_SpeakerPlate;
    readonly Label m_Speaker;
    readonly VisualElement m_Portrait;
    readonly Label m_PortraitLabel;
    readonly Label m_Text;
    readonly Label m_Next;
    readonly Label m_Page;
    readonly Button m_Skip;
    readonly Action<IVisualElementScheduledItem> m_Track;

    StoryChapter m_ChapterData;
    Action m_OnFinished;
    IVisualElementScheduledItem m_Typing;
    IVisualElementScheduledItem m_Blink;
    float m_Shown;

    public StoryReader(VisualElement root, Action<IVisualElementScheduledItem> track)
    {
        m_Track = track;
        m_Root = root.Q("story-reader");
        m_Chapter = root.Q<Label>("reader-chapter");
        m_SpeakerPlate = root.Q("reader-speaker-plate");
        m_Speaker = root.Q<Label>("reader-speaker");
        m_Portrait = root.Q("reader-portrait");
        m_PortraitLabel = root.Q<Label>("reader-portrait-label");
        m_Text = root.Q<Label>("reader-text");
        m_Next = root.Q<Label>("reader-next");
        m_Page = root.Q<Label>("reader-page");
        m_Skip = root.Q<Button>("reader-skip");
        m_Skip.clicked += Skip;
        // A tap anywhere advances, except on スキップ, which has its own action.
        m_Root.RegisterCallback<ClickEvent>(evt =>
        {
            if (evt.target is VisualElement target && (target == m_Skip || m_Skip.Contains(target)))
                return;
            Advance();
        });
        m_Root.style.display = DisplayStyle.None;
    }

    public bool IsOpen => m_Root.style.display == DisplayStyle.Flex;
    public int LineIndex { get; private set; } = -1;
    public bool IsTyping => m_Typing != null && m_Typing.isActive;
    public string ShownText => m_Text.text;
    public StoryLine CurrentLine => m_ChapterData != null && LineIndex >= 0 ? m_ChapterData.Lines[LineIndex] : null;

    public void Open(int chapterIndex, StoryChapter chapter, Action onFinished)
    {
        m_ChapterData = chapter;
        m_OnFinished = onFinished;
        m_Chapter.text = $"第{chapterIndex + 1}話　{chapter.Title}";
        m_Root.style.display = DisplayStyle.Flex;
        m_Track?.Invoke(UiMotion.PlayFrom(m_Root, HiddenClass));
        m_Blink?.Pause();
        m_Blink = m_Next.schedule.Execute(() => m_Next.ToggleInClassList("story-reader__next--dim")).Every(450);
        ShowLine(0);
    }

    /// <summary>The tap: finish the line being typed, or go to the next line, or close after the last.</summary>
    public void Advance()
    {
        if (!IsOpen)
            return;
        if (IsTyping)
        {
            FinishTyping();
            return;
        }
        if (LineIndex + 1 < m_ChapterData.Lines.Count)
            ShowLine(LineIndex + 1);
        else
            Finish();
    }

    public void Skip()
    {
        if (IsOpen)
            Finish();
    }

    /// <summary>Closes without reporting (the screen is resetting or going away).</summary>
    public void Cancel()
    {
        StopTimers();
        m_OnFinished = null;
        m_Root.style.display = DisplayStyle.None;
        LineIndex = -1;
    }

    void ShowLine(int index)
    {
        LineIndex = index;
        var line = m_ChapterData.Lines[index];
        var narration = string.IsNullOrEmpty(line.Speaker);
        m_SpeakerPlate.style.visibility = narration ? Visibility.Hidden : Visibility.Visible;
        m_Speaker.text = line.Speaker;
        m_Portrait.style.display = narration ? DisplayStyle.None : DisplayStyle.Flex;
        m_PortraitLabel.text = narration ? "" : line.Speaker.Substring(0, 1);
        foreach (var speaker in new[] { "rio", "mina", "other" })
            m_Portrait.EnableInClassList("story-portrait--" + speaker, SpeakerKey(line.Speaker) == speaker);
        m_Text.EnableInClassList("story-reader__text--narration", narration);
        m_Page.text = $"{index + 1} / {m_ChapterData.Lines.Count}";
        m_Next.style.visibility = Visibility.Hidden;
        m_Text.text = "";
        m_Shown = 0f;
        m_Typing?.Pause();
        m_Typing = m_Text.schedule.Execute(timer =>
        {
            m_Shown += timer.deltaTime / 1000f * CharactersPerSecond;
            var count = Mathf.Min(line.Text.Length, Mathf.FloorToInt(m_Shown));
            m_Text.text = line.Text.Substring(0, count);
            if (count >= line.Text.Length)
                FinishTyping();
        }).Every(16);
    }

    void FinishTyping()
    {
        m_Typing?.Pause();
        m_Typing = null;
        m_Text.text = m_ChapterData.Lines[LineIndex].Text;
        m_Next.style.visibility = Visibility.Visible;
    }

    void Finish()
    {
        var onFinished = m_OnFinished;
        Cancel();
        onFinished?.Invoke();
    }

    void StopTimers()
    {
        m_Typing?.Pause();
        m_Typing = null;
        m_Blink?.Pause();
        m_Blink = null;
    }

    static string SpeakerKey(string speaker) => speaker switch
    {
        "リオ" => "rio",
        "ミナ" => "mina",
        _ => "other",
    };
}
