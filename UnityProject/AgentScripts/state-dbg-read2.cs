var o = DebugStatsOverlay.Instance;
if (!o) return "no overlay";
var s = o.Stats;
return string.Format("scene={0} fps={1:0} frame={2:0.0}/{3:0.0}ms cpu={4:0.00} gpu={5:0.00} draw={6} setpass={7} tris={8} mem={9:0}MB gc={10:0.0}KB visible={11} dontDestroy={12} sort={13}",
  UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, s.Fps, s.FrameMsAverage, s.FrameMsMax, s.CpuMainThreadMs, s.GpuMs, s.DrawCalls, s.SetPassCalls, s.Triangles, s.UsedMemoryBytes / 1048576f, s.GcAllocatedInFrameBytes / 1024f, o.Visible, o.gameObject.scene.name, o.GetComponent<UnityEngine.UIElements.PanelRenderer>().sortingOrder);
