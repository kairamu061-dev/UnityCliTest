using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[TrackColor(0.95f, 0.7f, 0.3f)]
[TrackClipType(typeof(ActorMoveClip))]
[TrackBindingType(typeof(Transform))]
public sealed class ActorMoveTrack : TrackAsset
{
    public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
    {
        var mixer = ScriptPlayable<ActorMoveMixer>.Create(graph, inputCount);
        mixer.GetBehaviour().Clips = GetClips().ToList();
        return mixer;
    }
}
