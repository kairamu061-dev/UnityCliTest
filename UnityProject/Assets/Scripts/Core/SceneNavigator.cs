using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Moves between the launcher and the verification scenes. A scene can also be opened from another one to come back
/// to (the story map opens an adventure or a cutscene as a stage): that scene's 戻る then returns there, and
/// <see cref="Finish"/> returns saying it was played to the end.
/// </summary>
public static class SceneNavigator
{
    public const string LauncherSceneName = "Launcher";

    /// <summary>For tests: called instead of loading a scene.</summary>
    public static Action<string> LoadOverride;

    /// <summary>The scene to go back to, when this one was opened with <see cref="OpenFrom"/>.</summary>
    public static string ReturnScene { get; private set; }
    public static bool HasReturn => !string.IsNullOrEmpty(ReturnScene);
    /// <summary>Set when the last scene came back with <see cref="Finish"/>, until the caller takes it.</summary>
    public static bool ReturnedFinished { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        LoadOverride = null;
        ReturnScene = null;
        ReturnedFinished = false;
    }

    public static void Open(string sceneName)
    {
        ReturnScene = null;
        ReturnedFinished = false;
        Load(sceneName);
    }

    public static void BackToLauncher() => Open(LauncherSceneName);

    /// <summary>Opens a scene that comes back to <paramref name="returnTo"/>.</summary>
    public static void OpenFrom(string sceneName, string returnTo)
    {
        ReturnScene = returnTo;
        ReturnedFinished = false;
        Load(sceneName);
    }

    /// <summary>戻る: to the scene this one was opened from, else the launcher.</summary>
    public static void Back() => Return(false);

    /// <summary>Played to the end: back to the scene this one was opened from, saying so (else the launcher).</summary>
    public static void Finish() => Return(true);

    /// <summary>Whether the scene that just came back was played to the end; asking clears it.</summary>
    public static bool TakeReturnedFinished()
    {
        var finished = ReturnedFinished;
        ReturnedFinished = false;
        return finished;
    }

    static void Return(bool finished)
    {
        if (!HasReturn)
        {
            BackToLauncher();
            return;
        }
        var scene = ReturnScene;
        ReturnScene = null;
        ReturnedFinished = finished;
        Load(scene);
    }

    static void Load(string sceneName)
    {
        if (LoadOverride != null)
            LoadOverride(sceneName);
        else
            SceneManager.LoadScene(sceneName);
    }
}
