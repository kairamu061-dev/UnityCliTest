var c = UnityEngine.Object.FindAnyObjectByType<UiEffectsScreenController>();
return "open=" + c.IsModalOpen + " favorite=" + c.IsFavorite(c.CurrentUnit.Id) + " sparkles=" + c.Sparkles.ParticleCount;
