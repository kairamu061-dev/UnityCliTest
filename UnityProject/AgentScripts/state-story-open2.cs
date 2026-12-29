var c = UnityEngine.Object.FindAnyObjectByType<StoryMapScreenController>();
var opened = c.OpenStage(1);
return "busy=" + c.IsBusy + " opened2=" + opened + " line0=" + c.Line(0).Progress;
