var c = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
c.SelectTab((HomeTab)1);
return "tab=" + c.CurrentTab;
