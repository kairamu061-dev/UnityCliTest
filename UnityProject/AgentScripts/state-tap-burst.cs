// Six taps across the screen, 70 ms apart, so one capture shows the ripple at different moments.
var overlay = TapEffectOverlay.Instance;
if (overlay == null) return "no tap effect";
var size = overlay.Root.worldBound.size;
for (var i = 0; i < 6; i++)
{
    var k = i;
    overlay.Root.schedule.Execute(() => overlay.Spawn(new UnityEngine.Vector2(size.x * (0.2f + 0.12f * k), size.y * (k % 2 == 0 ? 0.45f : 0.6f)))).StartingIn(70 * (5 - k));
}
return "spawned 6, panel " + size;
