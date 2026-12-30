using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[TrackColor(0.2f, 0.2f, 0.2f)]
[TrackClipType(typeof(FadeClip))]
[TrackBindingType(typeof(MonoBehaviour))]
public sealed class FadeTrack : TrackAsset
{
    public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
    {
        var mixer = ScriptPlayable<FadeMixer>.Create(graph, inputCount);
        mixer.GetBehaviour().Clips = GetClips().ToList();
        return mixer;
    }
}
