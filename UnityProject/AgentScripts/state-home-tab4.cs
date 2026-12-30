var c = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
c.SelectTab((HomeTab)4);
return "tab=" + c.CurrentTab;
