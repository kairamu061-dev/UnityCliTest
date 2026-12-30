using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>One shot: the camera moves from one framing to another over the clip. The next shot is a cut.</summary>
[Serializable]
public sealed class CameraShotClip : PlayableAsset, ITimelineClipAsset
{
    public Vector3 fromPosition, toPosition;
    public Vector3 fromLookAt, toLookAt;
    public float fromFov = 30f, toFov = 30f;
    public bool ease = true;

    public ClipCaps clipCaps => ClipCaps.None;
    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);

    public void Apply(Camera camera, float t)
    {
        var u = ease ? CutsceneTime.Ease(t) : t;
        camera.transform.position = Vector3.Lerp(fromPosition, toPosition, u);
        camera.transform.LookAt(Vector3.Lerp(fromLookAt, toLookAt, u));
        camera.fieldOfView = Mathf.Lerp(fromFov, toFov, u);
    }
}
