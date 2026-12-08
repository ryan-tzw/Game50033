namespace Game50033
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    public class MafiaBoss : BaseBoss
    {
        [SerializeField] private FinalStrikeTuning finalStrikeTuning;

        [Header("Phase Changes")]
        [SerializeField] private MafiaFireTuning fireTuning;
        [SerializeField] private float fireGroundY;
        [SerializeField] private BoxCollider fireWestWall, fireSouthWall, fireEastWall, fireNorthWall;
        [SerializeField] private List<GameObject> minions = new();

        private MafiaFireHazards _fire;
        private MafiaSpiralProjectiles _spiralProjectiles;
        private static readonly int DeathId = Animator.StringToHash("Base Layer.Mafia_Dead");
        private FinalStrikePresentation _finalStrike;

        internal MafiaFireTuning FireTuning => fireTuning;
        internal float FireGroundY => fireGroundY;
        internal MafiaFireHazards ExistingFire => _fire;
        internal MafiaFireHazards Fire
        {
            get
            {
                if (_fire) return _fire;
                var root = new GameObject("Valentino fire hazards");
                root.transform.position = new Vector3(0f, fireGroundY, 0f);
                _fire = root.AddComponent<MafiaFireHazards>();
                _fire.Initialize(this, fireTuning, GetArenaBounds());
                return _fire;
            }
        }

        internal MafiaSpiralProjectiles GetSpiralProjectiles(MafiaSpiralTuning tuning)
        {
            if (_spiralProjectiles) return _spiralProjectiles;
            var root = new GameObject("Valentino spiral projectile pool");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            _spiralProjectiles = root.AddComponent<MafiaSpiralProjectiles>();
            _spiralProjectiles.Initialize(this, tuning);
            return _spiralProjectiles;
        }

        internal Vector4 GetArenaBounds()
        {
            var half = fireTuning.fallbackArenaHalfSize;
            return new Vector4(
                fireWestWall ? WallInnerEdge(fireWestWall, Vector3.right) : -half.x,
                fireSouthWall ? WallInnerEdge(fireSouthWall, Vector3.forward) : -half.y,
                fireEastWall ? -WallInnerEdge(fireEastWall, Vector3.left) : half.x,
                fireNorthWall ? -WallInnerEdge(fireNorthWall, Vector3.back) : half.y);
        }

        private static float WallInnerEdge(BoxCollider wall, Vector3 inward)
        {
            // Read the authored box even if the entrance still has this wall disabled.
            var basis = wall.transform;
            var half = wall.size * .5f;
            return Vector3.Dot(basis.TransformPoint(wall.center), inward)
                + Mathf.Abs(Vector3.Dot(basis.TransformVector(Vector3.right * half.x), inward))
                + Mathf.Abs(Vector3.Dot(basis.TransformVector(Vector3.up * half.y), inward))
                + Mathf.Abs(Vector3.Dot(basis.TransformVector(Vector3.forward * half.z), inward));
        }

        protected override IEnumerator PreparePhaseTransition()
        {
            if (_spiralProjectiles) _spiralProjectiles.Clear();
            var deadline = Time.time + 4f;
            Movement.FaceTowards(Vector3.zero);
            Movement.MoveTowards(Vector3.zero);
            while (Time.time < deadline && new Vector2(transform.position.x, transform.position.z).sqrMagnitude > 0.04f)
                yield return null;
            Movement.StopMovement();

            if (fireTuning)
            {
                Fire.StartExterior();
                yield return new WaitForSeconds(fireTuning.warningSeconds + fireTuning.damageGrace
                    + fireTuning.spreadSeconds + fireTuning.settleSeconds);
            }
        }

        protected override IEnumerator CreateDeathPresentation()
        {
            if (!finalStrikeTuning || !_attackAnimator || !_attackAnimator.isActiveAndEnabled
                || !_attackAnimator.runtimeAnimatorController
                || !_attackAnimator.HasState(0, DeathId)) return null;

            foreach (var clip in _attackAnimator.runtimeAnimatorController.animationClips)
                if (clip.name == "Mafia_Dead" && clip.length > 0f)
                    return PresentDefeat(clip.length);
            return null;
        }

        protected override void OnDeathStarted()
        {
            foreach (var minion in minions)
                if (minion) minion.SetActive(false);
            if (_spiralProjectiles) _spiralProjectiles.Clear();
            if (_fire) _fire.StopCombat();
            _fire = null;

            if (State != BossState.Dying) return;
            EncounterManager.ClearHostileEffects(gameObject.scene);
            _finalStrike = new FinalStrikePresentation(transform.position, _sr, _attackAnimator, finalStrikeTuning);
        }

        private IEnumerator PresentDefeat(float clipDuration)
        {
            var shot = _finalStrike;
            var animationDuration = clipDuration / Mathf.Max(0.1f, finalStrikeTuning.animationSpeed);
            var holdUntil = animationDuration + finalStrikeTuning.poseHoldDuration;
            var returning = false;
            while (!shot.Interrupted)
            {
                if (!shot.IsPaused)
                {
                    _attackAnimator.Play(DeathId, 0, Mathf.Clamp01(shot.GameplayAge / animationDuration));
                    _attackAnimator.Update(0f);

                    if (!returning && shot.GameplayAge >= holdUntil)
                    {
                        returning = true;
                        shot.ReturnCamera();
                    }
                    shot.UpdateShot(transform.position);
                    if (returning && shot.CameraReturned && shot.TimeRecovered) break;
                }

                do { yield return null; }
                while (shot.IsPaused && !shot.Interrupted);
                if (!shot.Interrupted) shot.Advance();
            }

            RestoreFinalStrike();
        }

        private void RestoreFinalStrike()
        {
            if (_finalStrike == null) return;
            _finalStrike.Restore();
            _finalStrike = null;
        }

        protected override void OnDisable()
        {
            RestoreFinalStrike();
            if (_spiralProjectiles)
            {
                _spiralProjectiles.gameObject.SetActive(false);
                Destroy(_spiralProjectiles.gameObject);
                _spiralProjectiles = null;
            }
            ClearFire();
            base.OnDisable();
        }

        private void ClearFire()
        {
            if (_fire) _fire.Shutdown();
            _fire = null;
        }

        protected override void HandlePhaseChange(int phaseNumber)
        {
            foreach (var minion in minions)
                minion.gameObject.SetActive(true);
            base.HandlePhaseChange(phaseNumber);
        }
    }
}
