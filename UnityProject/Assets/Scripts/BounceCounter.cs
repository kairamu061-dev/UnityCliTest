using UnityEngine;

public class BounceCounter : MonoBehaviour
{
    public int bounceCount;

    void OnCollisionEnter(Collision collision)
    {
        bounceCount++;
        Debug.Log($"{name} hit {collision.gameObject.name} (count: {bounceCount})");
    }
}
