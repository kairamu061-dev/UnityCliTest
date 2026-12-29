var log = new System.Collections.Generic.List<string>();
var pr = typeof(UnityEngine.UIElements.PanelRenderer);
UnityEngine.AnimationCurve Keys(params float[] tv)
{
    var keys = new UnityEngine.Keyframe[tv.Length / 2];
    for (var i = 0; i < keys.Length; i++) keys[i] = new UnityEngine.Keyframe(tv[i * 2], tv[i * 2 + 1]);
    var c = new UnityEngine.AnimationCurve(keys);
    for (var i = 0; i < keys.Length; i++) { UnityEditor.AnimationUtility.SetKeyLeftTangentMode(c, i, UnityEditor.AnimationUtility.TangentMode.ClampedAuto); UnityEditor.AnimationUtility.SetKeyRightTangentMode(c, i, UnityEditor.AnimationUtility.TangentMode.ClampedAuto); }
    return c;
}
// The Animator sits on the parent "TimelineRig", so curve paths start with the child GameObject's name.
const string ui = "UiAnimationUI";
const string stage = "#screen/#card-timeline/#tl-stage/";
UnityEngine.AnimationClip Clip(string name)
{
    var path = "Assets/UI/UiAnimation/Timeline/" + name + ".anim";
    UnityEditor.AssetDatabase.DeleteAsset(path);
    var clip = new UnityEngine.AnimationClip { frameRate = 60 };
    UnityEditor.AssetDatabase.CreateAsset(clip, path);
    return clip;
}
void Set(UnityEngine.AnimationClip clip, string prop, UnityEngine.AnimationCurve curve) =>
    UnityEditor.AnimationUtility.SetEditorCurve(clip, UnityEditor.EditorCurveBinding.FloatCurve(ui, pr, stage + prop), curve);

var banner = Clip("TlBanner");
Set(banner, "#tl-banner/Opacity", Keys(0, 0, 0.4f, 1, 2.0f, 1, 2.5f, 0));
Set(banner, "#tl-banner/Translate.x.value", Keys(0, -260, 0.45f, 0, 2.0f, 0, 2.5f, 120));
var stars = Clip("TlStars");
for (var i = 1; i <= 3; i++)
{
    var t0 = (i - 1) * 0.18f;
    Set(stars, $"#tl-stars/#tl-star-{i}/Scale.x", Keys(t0, 0, t0 + 0.2f, 1.35f, t0 + 0.35f, 1, 1.6f, 1, 1.9f, 0));
    Set(stars, $"#tl-stars/#tl-star-{i}/Scale.y", Keys(t0, 0, t0 + 0.2f, 1.35f, t0 + 0.35f, 1, 1.6f, 1, 1.9f, 0));
}
var caption = Clip("TlCaption");
Set(caption, "#tl-caption/Opacity", Keys(0, 0, 0.25f, 1, 0.9f, 1, 1.2f, 0));
Set(caption, "#tl-caption/Scale.x", Keys(0, 0.6f, 0.25f, 1.1f, 0.4f, 1, 1.2f, 1));
Set(caption, "#tl-caption/Scale.y", Keys(0, 0.6f, 0.25f, 1.1f, 0.4f, 1, 1.2f, 1));

var tlPath = "Assets/UI/UiAnimation/Timeline/ClearSequence.playable";
UnityEditor.AssetDatabase.DeleteAsset(tlPath);
var timeline = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.Timeline.TimelineAsset>();
UnityEditor.AssetDatabase.CreateAsset(timeline, tlPath);
UnityEngine.Timeline.AnimationTrack Track(string name, UnityEngine.AnimationClip clip, double start)
{
    var track = timeline.CreateTrack<UnityEngine.Timeline.AnimationTrack>(null, name);
    var tc = track.CreateClip(clip);
    tc.start = start;
    tc.displayName = clip.name;
    return track;
}
var tBanner = Track("Banner", banner, 0.0);
var tStars = Track("Stars", stars, 0.5);
var tCaption = Track("Caption", caption, 1.3);
UnityEditor.EditorUtility.SetDirty(timeline);
UnityEditor.AssetDatabase.SaveAssets();
log.Add("timeline duration=" + timeline.duration.ToString("0.00") + " tracks=" + timeline.outputTrackCount);

// Scene: put the UI under a TimelineRig parent that holds the Animator and PlayableDirector.
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Verification/UiAnimation.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
timeline = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>(tlPath);
var uiGo = UnityEngine.GameObject.Find(ui);
var rig = UnityEngine.GameObject.Find("TimelineRig");
if (!rig) rig = new UnityEngine.GameObject("TimelineRig");
uiGo.transform.SetParent(rig.transform, false);
var animator = rig.GetComponent<UnityEngine.Animator>(); if (!animator) animator = rig.AddComponent<UnityEngine.Animator>();
var director = rig.GetComponent<UnityEngine.Playables.PlayableDirector>(); if (!director) director = rig.AddComponent<UnityEngine.Playables.PlayableDirector>();
director.playableAsset = timeline;
director.playOnAwake = false;
director.extrapolationMode = UnityEngine.Playables.DirectorWrapMode.None;
foreach (var output in timeline.outputs) director.SetGenericBinding(output.sourceObject, animator);
var c = uiGo.GetComponent<UiAnimationScreenController>();
var cso = new UnityEditor.SerializedObject(c);
cso.FindProperty("sequenceDirector").objectReferenceValue = director;
cso.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
log.Add("saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene));
return string.Join(" | ", log);
