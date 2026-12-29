var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if (s.isDirty) return "dirty: " + s.path;
UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Launcher.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
return "opened launcher";
