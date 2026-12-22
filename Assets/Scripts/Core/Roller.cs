using UnityEngine;

/// A barrel thrown by the robot: knocks the hero down unless they roll out of the way. Jolt moves it, or a Rigidbody in the plain version.
public class Roller : MonoBehaviour
{
    float life = 5; JoltProp prop; Rigidbody rb;
    public void Throw(Vector3 v, Vector3 spin) { if (TryGetComponent(out prop)) prop.Launch(v, spin); else { rb = GetComponent<Rigidbody>(); rb.maxAngularVelocity = 30; rb.linearVelocity = v; rb.angularVelocity = spin; } }
    void Update()
    {
        var h = Game.I.hero; life -= Time.deltaTime; float speed = prop ? JoltWorld.I.Velocity(prop).magnitude : rb.linearVelocity.magnitude; bool hit = speed > 2 && Vector3.Distance(transform.position, h.transform.position + Vector3.up * .6f) < 1.05f && !h.Rolling;
        if (!hit && life > 0 && !(life < 4.5f && speed < .8f)) return; if (hit) h.Stumble(); Show.I.Crash(transform.position, hit); Destroy(gameObject);
    }
}
