var list = new System.Collections.Generic.List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(list);
var go = new UnityEngine.GameObject("[CounterProbe]");
UnityEngine.Object.DontDestroyOnLoad(go);
var names = new System.Collections.Generic.List<string>();
foreach (var h in list) { var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h); if (d.Category.Name == "Render" && d.UnitType == Unity.Profiling.ProfilerMarkerDataUnit.Count) names.Add(d.Name); }
var recs = new System.Collections.Generic.List<Unity.Profiling.ProfilerRecorder>();
foreach (var n in names) recs.Add(Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n));
CounterProbeStore.Names = names; CounterProbeStore.Recorders = recs;
return "started " + names.Count;
