using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Small motion helpers on top of USS transitions and the UI Toolkit scheduler.
/// Everything runs on panel time, so UI tests can step through it.
/// </summary>
public static class UiMotion
{
    /// <summary>
    /// Shows <paramref name="element"/> in the state <paramref name="hiddenClass"/> describes, then removes the class
    /// so the element's USS transition plays back to its normal style.
    /// </summary>
    public static IVisualElementScheduledItem PlayFrom(VisualElement element, string hiddenClass, long delayMs = 0)
    {
        element.AddToClassList(hiddenClass);
        // The outer callback runs in the next UI update, after the hidden style has been resolved once;
        // removing the class any earlier would skip the transition (it would have no start state).
        IVisualElementScheduledItem inner = null;
        var outer = element.schedule.Execute(() =>
        {
            inner = element.schedule.Execute(() => element.RemoveFromClassList(hiddenClass)).StartingIn(Math.Max(0, delayMs));
        });
        return new Chain(outer, () => inner, element, hiddenClass);
    }

    /// <summary>Counts a label's number from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static IVisualElementScheduledItem CountUp(Label label, int from, int to, long durationMs, string format = "N0")
    {
        label.text = from.ToString(format);
        long elapsed = 0;
        var done = false;
        return label.schedule.Execute(timer =>
        {
            elapsed += timer.deltaTime;
            var t = durationMs <= 0 ? 1f : Mathf.Clamp01(elapsed / (float)durationMs);
            var eased = 1f - Mathf.Pow(1f - t, 3f);
            label.text = Mathf.RoundToInt(Mathf.Lerp(from, to, eased)).ToString(format);
            done = t >= 1f;
        }).Every(16).Until(() => done);
    }

    /// <summary>Wraps the two scheduled steps of <see cref="PlayFrom"/> so callers can cancel both.</summary>
    sealed class Chain : IVisualElementScheduledItem
    {
        readonly IVisualElementScheduledItem m_Outer;
        readonly Func<IVisualElementScheduledItem> m_Inner;
        readonly VisualElement m_Element;
        readonly string m_HiddenClass;

        public Chain(IVisualElementScheduledItem outer, Func<IVisualElementScheduledItem> inner, VisualElement element, string hiddenClass)
        {
            m_Outer = outer;
            m_Inner = inner;
            m_Element = element;
            m_HiddenClass = hiddenClass;
        }

        public VisualElement element => m_Element;
        public bool isActive => m_Outer.isActive || (m_Inner()?.isActive ?? false);

        /// <summary>Cancels the motion and leaves the element in its normal style.</summary>
        public void Pause()
        {
            m_Outer.Pause();
            m_Inner()?.Pause();
            m_Element.RemoveFromClassList(m_HiddenClass);
        }

        public void Resume() => m_Outer.Resume();
        public void ExecuteLater(long delayMs) => m_Outer.ExecuteLater(delayMs);
        public IVisualElementScheduledItem StartingIn(long delayMs) => m_Outer.StartingIn(delayMs);
        public IVisualElementScheduledItem Every(long intervalMs) => m_Outer.Every(intervalMs);
        public IVisualElementScheduledItem Until(Func<bool> stopCondition) => m_Outer.Until(stopCondition);
        public IVisualElementScheduledItem ForDuration(long durationMs) => m_Outer.ForDuration(durationMs);
    }
}
