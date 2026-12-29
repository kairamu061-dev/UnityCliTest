var c = UnityEngine.Object.FindAnyObjectByType<UiUrpScreenController>();
UnityEngine.UIElements.VisualElement Q(string n) => UnityEngine.UIElements.UQueryExtensions.Q(c.Root, n);
var bf = System.Linq.Enumerable.FirstOrDefault(Q("glass-blur").resolvedStyle.backdropFilter);
var pf = System.Linq.Enumerable.FirstOrDefault(Q("glass-pixel").resolvedStyle.backdropFilter);
var m = Q("urp-bg").style.unityMaterial.value.material;
return "rp=" + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.GetType().Name + " blur=" + bf.type + " pixel=" + pf.type + " bgShader=" + (m ? m.shader.name : "null") + " progress=" + c.ProgressValue.ToString("0.00") + " marquee=" + c.MarqueeOffset.ToString("0");
