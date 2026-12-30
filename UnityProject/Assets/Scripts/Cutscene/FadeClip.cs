using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>The screen goes to or from black over the clip, and stays there after it.</summary>
[Serializable]
public sealed class FadeClip : PlayableAsset, ITimelineClipAsset
{
    [Range(0, 1)] public float from = 1f, to;

    public ClipCaps clipCaps => ClipCaps.None;
    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
}
