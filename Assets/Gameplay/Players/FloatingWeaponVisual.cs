namespace Game50033
{
    using UnityEngine;

    public abstract class FloatingWeaponVisual : MonoBehaviour
    {
        // Lock controls without hiding the instrument
        internal static bool CanShowCarriedWeapon(Player player) => player != null && player.isActiveAndEnabled
            && (player.HasActiveInput || player.ControlsLocked);

        // motion stays instrument-specific; cancellation is the shared presentation contract.
        public abstract void Cancel();
    }
}
