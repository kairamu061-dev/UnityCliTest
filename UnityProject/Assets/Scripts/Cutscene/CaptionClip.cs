using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>A line of dialogue (or a place card, or the end title), faded in and out at its ends.</summary>
[Serializable]
public sealed class CaptionClip : PlayableAsset, ITimelineClipAsset
{
    public string speaker;
    [TextArea] public string text;
    public CaptionStyle style;

    public ClipCaps clipCaps => ClipCaps.None;
    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
}
