var c = UnityEngine.Object.FindAnyObjectByType<UiEffectsScreenController>();
var unit = System.Linq.Enumerable.First(c.List.Items, u => u.Rarity == 4);
c.OpenModal(unit);
c.Root.schedule.Execute(() => c.ToggleFavorite()).StartingIn(600);
return "scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " opened " + unit.Name;
