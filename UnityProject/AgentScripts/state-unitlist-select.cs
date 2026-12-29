var c = UnityEngine.Object.FindAnyObjectByType<UnitListScreenController>();
var unit = System.Linq.Enumerable.First(c.List.Items, u => u.Rarity == 4);
c.SelectUnit(unit.Id);
return "scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " selected " + unit.Name;
