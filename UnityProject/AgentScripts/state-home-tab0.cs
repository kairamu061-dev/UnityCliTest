var c = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
c.SelectTab((HomeTab)0);
return "tab=" + c.CurrentTab;
