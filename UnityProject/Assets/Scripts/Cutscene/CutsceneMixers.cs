using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

// The mixers of the cutscene tracks (camera shots, actors moving and turning, captions, a fade; each track and clip
// is in its own file, as Unity finds a ScriptableObject's script by file name). Each mixer reads the director's time and its
// track's clips itself, so a track holds its last clip's end state between clips (a shot lasts until the next cut, an actor
// stays where it stopped), and any time can be evaluated directly (tests, scrubbing in the Timeline window).

static class CutsceneTime
{
    public static double Of(Playable playable) =>
        playable.GetGraph().GetResolver() is PlayableDirector director ? director.time : playable.GetTime();

    /// <summary>The clip that started last at or before <paramref name="time"/> (the first one before it starts).</summary>
    public static (TimelineClip clip, float t) Current(IReadOnlyList<TimelineClip> clips, double time)
    {
        if (clips.Count == 0)
            return (null, 0f);
        var current = clips[0];
        foreach (var c in clips)
            if (c.start <= time + 1e-6 && c.start >= current.start)
                current = c;
        var t = current.duration > 0 ? (float)((time - current.start) / current.duration) : 1f;
        return (current, Mathf.Clamp01(t));
    }

    public static float Ease(float t) => t * t * (3f - 2f * t);
}

// ---- Camera shots ----

public sealed class CameraShotMixer : PlayableBehaviour
{
    public List<TimelineClip> Clips;

    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        if (!(playerData is Camera camera) || Clips == null)
            return;
        var (clip, t) = CutsceneTime.Current(Clips, CutsceneTime.Of(playable));
        if (clip?.asset is CameraShotClip shot)
            shot.Apply(camera, t);
    }
}

// ---- Actors moving ----

public sealed class ActorMoveMixer : PlayableBehaviour
{
    public List<TimelineClip> Clips;

    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        if (!(playerData is Transform actor) || Clips == null)
            return;
        var (clip, t) = CutsceneTime.Current(Clips, CutsceneTime.Of(playable));
        if (clip?.asset is ActorMoveClip move)
            move.Apply(actor, t);
    }
}

// ---- Captions and the fade ----

/// <summary>The cutscene's screen: what the caption and fade tracks drive.</summary>
public interface ICutsceneScreen
{
    void SetCaption(string speaker, string text, CaptionStyle style, float alpha);
    void SetFade(float black);
}

public enum CaptionStyle { Line, Place, Title }

public sealed class CaptionMixer : PlayableBehaviour
{
    public List<TimelineClip> Clips;

    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        if (!(playerData is ICutsceneScreen screen) || Clips == null)
            return;
        var time = CutsceneTime.Of(playable);
        foreach (var c in Clips)
        {
            if (!(c.asset is CaptionClip caption) || time < c.start)
                continue;
            // The end title stays up after its clip (the cutscene ends on it); the rest fade out at their end.
            var title = caption.style == CaptionStyle.Title;
            if (time >= c.end && !title)
                continue;
            var alpha = Mathf.Min(1f, (float)(title ? time - c.start : Math.Min(time - c.start, c.end - time)) / CaptionTrack.FadeSeconds);
            screen.SetCaption(caption.speaker, caption.text, caption.style, alpha);
            return;
        }
        screen.SetCaption(null, null, CaptionStyle.Line, 0f);
    }
}

public sealed class FadeMixer : PlayableBehaviour
{
    public List<TimelineClip> Clips;

    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        if (!(playerData is ICutsceneScreen screen) || Clips == null)
            return;
        var (clip, t) = CutsceneTime.Current(Clips, CutsceneTime.Of(playable));
        if (clip?.asset is FadeClip fade)
            screen.SetFade(Mathf.Lerp(fade.from, fade.to, t));
    }
}
