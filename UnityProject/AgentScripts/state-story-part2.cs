var c = UnityEngine.Object.FindAnyObjectByType<StoryMapScreenController>();
c.SelectMap(1);
var opened = c.OpenStage(0);
c.Reader.Skip();
return "map=" + c.Map.name + " nodes=" + c.NodeCount + " opened=" + opened + " busy=" + c.IsBusy;
