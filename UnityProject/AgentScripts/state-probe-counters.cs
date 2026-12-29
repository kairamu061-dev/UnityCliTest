var list = new System.Collections.Generic.List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(list);
var want = new[] { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count", "Vertices Count", "Main Thread", "Total Used Memory", "System Used Memory", "GC Allocated In Frame", "GC Reserved Memory", "Render Thread", "CPU Main Thread Frame Time", "GPU Frame Time" };
var o = new System.Collections.Generic.List<string>();
foreach (var h in list) { var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h); if (System.Array.IndexOf(want, d.Name) >= 0) o.Add(d.Name + "[" + d.Category.Name + "," + d.UnitType + "]"); }
o.Add("frameTimingStats=" + UnityEditor.PlayerSettings.enableFrameTimingStats);
o.Add("inputSystem=" + (System.Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem") != null));
return string.Join(" ; ", o);
