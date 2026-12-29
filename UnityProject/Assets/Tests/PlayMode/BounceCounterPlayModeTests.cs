using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class BounceCounterPlayModeTests
{
    [UnityTest]
    public IEnumerator FallingBall_CountsBounceOnGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.transform.position = new Vector3(0f, 3f, 0f);
        ball.AddComponent<Rigidbody>();
        var counter = ball.AddComponent<BounceCounter>();

        float timeout = 3f;
        while (counter.bounceCount == 0 && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        Assert.GreaterOrEqual(counter.bounceCount, 1, "Ball did not hit the ground within 3 seconds");

        Object.Destroy(ball);
        Object.Destroy(ground);
    }
}
