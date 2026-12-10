namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    [DisallowMultipleComponent]
    internal sealed class SustainDebuff : MonoBehaviour
    {
        private IHittable _target;
        private Behaviour _owner;
        private Player _source;
        private GameManager _flow;
        private Transform _anchor;
        private Vector3 _offset, _direction;
        private ResonanceVisualTuning _visuals;
        private float _expiresAt, _tickAt, _interval, _damage, _strength;
        private SustainField _field;
        private ResonanceHitSource _hitSource;
        private int _sampleFrame = -1, _fieldId;
        private LineRenderer _spark;

        internal void Refresh(IHittable target, Behaviour owner, Transform anchor, Vector3 offset, Player source,
            Vector3 direction, float strength, float damage, float interval, float duration,
            ResonanceVisualTuning visuals, GameManager flow, SustainField field, ResonanceHitSource hitSource)
        {
            if (_target == null)
            {
                _target = target;
                _owner = owner;
                _flow = flow;
                _tickAt = Time.time + Mathf.Max(.01f, interval);
                if (_flow) _flow.EncounterReset += Clear;
            }
            _expiresAt = Mathf.Max(_expiresAt, Time.time + duration);

            // the strongest same-frame application wins; a stable tiebreak avoids update-order dependence.
            int frame = Time.frameCount;
            int fieldId = field.GetInstanceID();
            if (_sampleFrame == frame && (strength < _strength || strength == _strength && fieldId > _fieldId)) return;
            _sampleFrame = frame;
            _fieldId = fieldId;
            _field = field;
            _hitSource = hitSource;
            _strength = strength;
            _source = source;
            _anchor = anchor;
            _offset = offset;
            _direction = direction;
            _visuals = visuals;
            _damage = damage * strength;
            _interval = Mathf.Max(.01f, interval);
        }

        private void LateUpdate()
        {
            if (!_owner || !_owner.isActiveAndEnabled || !_source || (_flow && _flow.IsShowingResults)
                || _owner is BossHealth boss && (boss.IsDead || !boss.AcceptsHits))
            {
                Clear();
                return;
            }

            var now = Time.time;
            var point = _anchor ? _anchor.TransformPoint(_offset) : transform.position;
            // process the scheduled final tick even when a slow frame passes the expiry.
            while (now >= _tickAt && _tickAt <= _expiresAt)
            {
                _tickAt += _interval;
                var landed = _target.TakeHit(new HitInfo(_source.gameObject, _damage, _direction, _damage, ResonanceHitKind.SustainField, _hitSource));
                _visuals?.PlayDamage(point, _direction, landed);
                if (landed > 0f && _field && _sampleFrame == Time.frameCount) _field.PulseTick();
                if (!_owner || !_owner.isActiveAndEnabled || _owner is BossHealth defeated && defeated.IsDead
                    || _flow && _flow.IsShowingResults)
                {
                    Clear();
                    return;
                }
            }
            if (now >= _expiresAt)
            {
                Clear();
                return;
            }
            DrawSparks(point, now);
        }

        private void DrawSparks(Vector3 point, float now)
        {
            if (_visuals == null || _visuals.rendering.material == null) return;
            if (!_spark)
            {
                var effect = new GameObject("Sustain sparks") { layer = _visuals.Layer };
                effect.transform.SetParent(transform, false);
                _spark = effect.AddComponent<LineRenderer>();
                _spark.sharedMaterial = _visuals.rendering.material;
                _spark.shadowCastingMode = ShadowCastingMode.Off;
                _spark.receiveShadows = false;
                _spark.positionCount = 4;
                _spark.widthMultiplier = .032f;
                _spark.sortingOrder = _visuals.rendering.sortingOrder + 3;
            }
            float angle = now * 8f;
            var side = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            var edge = point + side * .32f + Vector3.up * .12f;
            var color = _visuals.sustain.fieldColor;
            color.a *= (.4f + .45f * Mathf.Pow(Mathf.Sin(now * 13f), 2f)) * Mathf.Clamp01((_expiresAt - now) * 5f);
            _spark.startColor = color;
            _spark.endColor = new Color(color.r, color.g, color.b, 0f);
            _spark.SetPosition(0, edge);
            _spark.SetPosition(1, edge + Vector3.up * .09f - side * .07f);
            _spark.SetPosition(2, edge + Vector3.up * .16f + side * .035f);
            _spark.SetPosition(3, edge + Vector3.up * .23f);
        }

        private void Clear()
        {
            if (_spark) _spark.gameObject.SetActive(false);
            enabled = false;
            Destroy(this);
        }

        private void OnDisable()
        {
            if (_flow) _flow.EncounterReset -= Clear;
            if (_spark) Destroy(_spark.gameObject);
        }
    }
}
