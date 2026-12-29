var asm = typeof(UnityEngine.UIElements.ListView).Assembly;
var names = new System.Collections.Generic.List<string>();
foreach (var t in asm.GetTypes()) if (t.IsPublic && (t.Name.Contains("Grid") || t.Name.Contains("Collection")|| t.Name.Contains("Tile"))) names.Add(t.FullName);
return string.Join(", ", names);
