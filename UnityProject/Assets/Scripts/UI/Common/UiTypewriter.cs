using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Types a text into a label a few characters at a time, on panel time (so UI tests can step it).
/// Rich text tags (&lt;color&gt;, &lt;b&gt; …) are typed as a whole: they take no time and never show half-typed.
/// Shared by the story map's reader and the adventure screen's text window.
/// </summary>
public sealed class UiTypewriter
{
    readonly Label m_Label;
    IVisualElementScheduledItem m_Typing;
    float m_Shown;
    int m_VisibleLength;

    public UiTypewriter(Label label, float charactersPerSecond)
    {
        m_Label = label;
        CharactersPerSecond = charactersPerSecond;
    }

    public float CharactersPerSecond { get; set; }
    public string Text { get; private set; } = "";
    public bool IsTyping => m_Typing != null && m_Typing.isActive;

    /// <summary>Raised when the whole text is shown, typed out or finished early.</summary>
    public event Action Completed;

    public void Start(string text)
    {
        Stop();
        Text = text ?? "";
        m_Label.text = "";
        m_Shown = 0f;
        m_VisibleLength = UiRichText.VisibleLength(Text);
        if (m_VisibleLength == 0)
        {
            Finish();
            return;
        }
        m_Typing = m_Label.schedule.Execute(timer =>
        {
            m_Shown += timer.deltaTime / 1000f * CharactersPerSecond;
            var count = Mathf.Min(m_VisibleLength, Mathf.FloorToInt(m_Shown));
            m_Label.text = UiRichText.Slice(Text, count);
            if (count >= m_VisibleLength)
                Finish();
        }).Every(16);
    }

    /// <summary>Shows the whole text now.</summary>
    public void Finish()
    {
        Stop();
        m_Label.text = Text;
        Completed?.Invoke();
    }

    /// <summary>Stops typing where it is, without completing.</summary>
    public void Stop()
    {
        m_Typing?.Pause();
        m_Typing = null;
    }
}
