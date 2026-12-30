var c = UnityEngine.Object.FindAnyObjectByType<MannequinStageController>();
c.SetColor(2);
c.Play("Wave");
var t = typeof(MannequinStageController).GetProperty("Yaw");
t.SetValue(c, 140f);
return "wave, black, yaw " + c.Yaw;
