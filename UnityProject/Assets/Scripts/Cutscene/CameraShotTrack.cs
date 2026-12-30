using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[TrackColor(0.35f, 0.6f, 0.95f)]
[TrackClipType(typeof(CameraShotClip))]
[TrackBindingType(typeof(Camera))]
public sealed class CameraShotTrack : TrackAsset
{
    public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
    {
        var mixer = ScriptPlayable<CameraShotMixer>.Create(graph, inputCount);
        mixer.GetBehaviour().Clips = GetClips().ToList();
        return mixer;
    }
}
