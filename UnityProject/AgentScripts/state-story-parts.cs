var c = UnityEngine.Object.FindAnyObjectByType<StoryMapScreenController>();
c.SelectMap(c.Maps.Count - 1);
return "maps=" + c.Maps.Count + " shown=" + c.Map.name + " nodes=" + c.NodeCount;
