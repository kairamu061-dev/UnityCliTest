// Jumps to half a second before the moment (the capture comes about then) and keeps playing.
var s = UnityEngine.Object.FindAnyObjectByType<CutsceneScreen>();
s.Director.time = 21.0 - 0.5; s.Director.Evaluate();
return "t=" + s.Director.time + " caption=" + s.CaptionText + " fade=" + s.Fade.ToString("0.00");
