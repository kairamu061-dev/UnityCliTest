var c = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
c.SelectTab(HomeTab.Home);
c.TalkToCharacter();
return "bubble=" + c.BubbleText;
