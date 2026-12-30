using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[TrackColor(0.9f, 0.9f, 0.9f)]
[TrackClipType(typeof(CaptionClip))]
[TrackBindingType(typeof(MonoBehaviour))]
public sealed class CaptionTrack : TrackAsset
{
    public const float FadeSeconds = 0.2f;

    public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
    {
        var mixer = ScriptPlayable<CaptionMixer>.Create(graph, inputCount);
        mixer.GetBehaviour().Clips = GetClips().ToList();
        return mixer;
    }
}
