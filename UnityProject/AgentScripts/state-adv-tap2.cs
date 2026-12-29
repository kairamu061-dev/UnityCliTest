var c = UnityEngine.Object.FindAnyObjectByType<AdvScreenController>();
c.Tap(); c.Tap();
return "line=" + c.LineIndex + " onStage=" + c.View.IsOnStage + " place=" + c.Place;
