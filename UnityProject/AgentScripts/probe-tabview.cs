var sb = new System.Text.StringBuilder();
foreach (var t in new[]{typeof(UnityEngine.UIElements.TabView), typeof(UnityEngine.UIElements.Tab)}) {
  foreach (var f in t.GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static)) sb.Append(t.Name+"."+f.Name+"="+f.GetValue(null)+"; ");
  foreach (var p in t.GetProperties(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.DeclaredOnly)) sb.Append(t.Name+"#"+p.Name+"; ");
  foreach (var e in t.GetEvents()) sb.Append(t.Name+"!"+e.Name+"; ");
}
return sb.ToString();
