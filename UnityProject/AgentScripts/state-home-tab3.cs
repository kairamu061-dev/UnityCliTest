var c = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
c.SelectTab((HomeTab)3);
return "tab=" + c.CurrentTab;
