var c = UnityEngine.Object.FindAnyObjectByType<StoryMapScreenController>();
var opened = c.OpenStage(0);
c.Reader.Skip();
return "opened=" + opened + " cleared=" + c.Progress.ClearedCount + " busy=" + c.IsBusy + " overlay=" + (DebugStatsOverlay.Instance != null && DebugStatsOverlay.Instance.Visible);
