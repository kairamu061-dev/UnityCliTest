var c = UnityEngine.Object.FindAnyObjectByType<UiFxLayeringController>();
return "screen=" + c.ScreenFx.particleCount + " front=" + c.WorldFxFront.particleCount + " behind=" + c.WorldFxBehind.particleCount + " rt=" + c.FxTexture.width + " bg=" + (UnityEngine.UIElements.UQueryExtensions.Q(c.Root, "layer-fx").resolvedStyle.backgroundImage.renderTexture == c.FxTexture);
