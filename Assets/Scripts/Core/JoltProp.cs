using UnityEngine;

/// A loose thing simulated by Jolt: a box, or a cylinder standing along its own Y axis, or a tumbleweed rolled by the wind. Half sizes are in metres.
public class JoltProp : MonoBehaviour
{
    public bool round, thrown, weed; public Vector3 half, centre; [System.NonSerialized] public Jolt.BodyID id; [System.NonSerialized] public Vector3 from, to; [System.NonSerialized] public Quaternion a, b;
    void Start() { if (!thrown && JoltWorld.I) JoltWorld.I.Add(this, Vector3.zero, Vector3.zero, false); }
    public void Launch(Vector3 v, Vector3 spin) { thrown = true; JoltWorld.I.Add(this, v, spin, true); }
    void OnDestroy() { if (JoltWorld.I) JoltWorld.I.Remove(this); }
}
