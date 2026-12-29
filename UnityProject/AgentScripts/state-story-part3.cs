var c = UnityEngine.Object.FindAnyObjectByType<StoryMapScreenController>();
c.SelectMap(2);
var opened = c.OpenStage(0);
return "map=" + c.Map.name + " nodes=" + c.NodeCount + " readerOpen=" + c.Reader.IsOpen + " opened=" + opened;
