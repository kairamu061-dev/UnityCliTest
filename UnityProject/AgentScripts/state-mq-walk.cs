var c = UnityEngine.Object.FindAnyObjectByType<MannequinStageController>();
if (c == null) return "no mannequin screen";
c.Play("Walk");
return "walk, yaw " + c.Yaw;
