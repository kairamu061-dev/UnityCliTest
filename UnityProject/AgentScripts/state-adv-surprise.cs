var c = UnityEngine.Object.FindAnyObjectByType<AdvScreenController>();
// Up to line 7 (びっくり + フラッシュ), then capture shortly after it starts.
for (var i = 0; i < 40 && c.LineIndex < 6; i++) c.Tap();
c.Tap();
return "line=" + c.LineIndex + " action=" + c.View.CurrentAction + " expr=" + c.View.ExpressionId;
