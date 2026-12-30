using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>An actor moves and turns over the clip. Linear (constant speed) suits walking; eased suits turning on the spot.</summary>
[Serializable]
public sealed class ActorMoveClip : PlayableAsset, ITimelineClipAsset
{
    public Vector3 from, to;
    public float fromYaw, toYaw;
    public bool linear;

    public ClipCaps clipCaps => ClipCaps.None;
    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);

    public void Apply(Transform actor, float t)
    {
        var u = linear ? t : CutsceneTime.Ease(t);
        actor.position = Vector3.Lerp(from, to, u);
        actor.rotation = Quaternion.Euler(0, Mathf.LerpAngle(fromYaw, toYaw, CutsceneTime.Ease(t)), 0);
    }

    public float Speed(double duration) => duration > 0 ? (float)(Vector3.Distance(from, to) / duration) : 0f;
}
