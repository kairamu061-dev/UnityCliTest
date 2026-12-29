using UnityEngine.SceneManagement;

/// <summary>Moves between the launcher and the verification scenes.</summary>
public static class SceneNavigator
{
    public const string LauncherSceneName = "Launcher";

    public static void Open(string sceneName) => SceneManager.LoadScene(sceneName);

    public static void BackToLauncher() => Open(LauncherSceneName);
}
