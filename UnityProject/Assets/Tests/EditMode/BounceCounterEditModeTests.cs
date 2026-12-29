using NUnit.Framework;
using UnityEngine;

public class BounceCounterEditModeTests
{
    [Test]
    public void BounceCount_StartsAtZero()
    {
        var go = new GameObject("TestBall");
        var counter = go.AddComponent<BounceCounter>();

        Assert.AreEqual(0, counter.bounceCount);

        Object.DestroyImmediate(go);
    }
}
