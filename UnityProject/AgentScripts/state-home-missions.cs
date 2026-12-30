var c = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
c.OpenSheet("missions");
return "sheet=" + c.SheetKind;
