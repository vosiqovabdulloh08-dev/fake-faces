using System.Collections.Generic; using System.Linq; using UnityEngine;

/// How a person looks and moves. RealBody drives a skinned model.
public abstract class Body : MonoBehaviour
{
    [System.NonSerialized] public bool limp, grip; [System.NonSerialized] public float twitch;
    public abstract Transform Head { get; } public abstract Transform Hand { get; }
    public abstract void Move(float speed); public abstract void Act(string what); public abstract void Reveal(bool on); public abstract void Glow(bool on); public abstract void Freeze(bool on);
    /// True on the frame a foot lands.
    public abstract bool Step();
}
