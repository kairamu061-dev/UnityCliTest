var c = UnityEngine.Object.FindAnyObjectByType<UiFxLayeringController>();
var rt = c.FxTexture;
var prev = UnityEngine.RenderTexture.active;
UnityEngine.RenderTexture.active = rt;
var tex = new UnityEngine.Texture2D(rt.width, rt.height, UnityEngine.TextureFormat.RGBA32, false);
tex.ReadPixels(new UnityEngine.Rect(0, 0, rt.width, rt.height), 0, 0);
tex.Apply();
UnityEngine.RenderTexture.active = prev;
var px = tex.GetPixels32();
int lit = 0, alpha = 0; foreach (var p in px) { if (p.r + p.g + p.b > 60) lit++; if (p.a > 20) alpha++; }
var fxCam = c.ScreenFx.transform.position;
var cams = UnityEngine.Object.FindObjectsByType<UnityEngine.Camera>(UnityEngine.FindObjectsSortMode.None);
var info = ""; foreach (var cam in cams) info += cam.name + "(target=" + (cam.targetTexture ? cam.targetTexture.name : "screen") + ",mask=" + cam.cullingMask + ",enabled=" + cam.isActiveAndEnabled + ") ";
UnityEngine.Object.Destroy(tex);
return "lit=" + lit + " alpha=" + alpha + " of " + px.Length + " fxPos=" + fxCam + " layer=" + c.ScreenFx.gameObject.layer + " " + info;
