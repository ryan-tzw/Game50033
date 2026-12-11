namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    [DisallowMultipleComponent]
    public sealed class MafiaApproachScorch : MonoBehaviour
    {
        [SerializeField] private MafiaFireTuning tuning;
        [SerializeField, Min(1f)] private float radiusMultiplier = 1.8f;

        private readonly List<MafiaFireBoundary> _patches = new();

        private void OnEnable()
        {
            if (!tuning || !tuning.boundaryMaterial) return;

            foreach (var fire in GetComponentsInChildren<VolumetricFireVolume>())
            {
                if (!fire.isActiveAndEnabled) continue;
                var patch = new MafiaFireBoundary(tuning, fire.transform, fire.transform.position, default,
                    MafiaFireBoundary.ScorchPatchKind, fire.Radius * radiusMultiplier);
                patch.PresentScorchPatch();
                _patches.Add(patch);
            }
        }

        private void OnDisable()
        {
            foreach (var patch in _patches) patch.Remove();
            _patches.Clear();
        }
    }
}
