using System.IO;
using UnityEngine;

/// <summary>Saves the current Game view, scaled to at most 1024 px wide, under Temp/.</summary>
public static class UiCaptureUtility
{
    public static void Save(string folder, string name)
    {
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        var width = Mathf.Min(1024, shot.width);
        var height = shot.height * width / shot.width;
        var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(shot, target);
        RenderTexture.active = target;
        var small = new Texture2D(width, height, TextureFormat.RGB24, false);
        small.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(target);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes($"{folder}/{name}.png", small.EncodeToPNG());
        Object.Destroy(shot);
        Object.Destroy(small);
    }
}
