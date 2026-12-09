namespace Game50033
{
    using UnityEngine;

    // an attack object that can meet a parry shield. The parrying player finds it, checks whether its movement
    // crossed the shield (ParryShield), and then tells it once; the object decides what being parried means for it.
    // Damage from the front is blocked by the parry regardless; this only controls the object itself.
    public interface IParryable
    {
        // false while the object cannot be stopped (not launched yet, already ending, or a stationary hazard).
        bool CanBeParried { get; }
        Vector3 ParryPosition { get; }
        // the object's own radius, so a wide attack meets the shield at its edge rather than its centre.
        float ParryRadius { get; }
        // called once per parrying player. End the attack at point, or carry on without harming the parrier.
        void OnParried(Player parrier, Vector3 point);
    }
}
