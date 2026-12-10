namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// A puppet for cutscenes: the player sprite and animator with no gameplay components. A Timeline
    /// Animation track moves the root and animates <see cref="playing"/> and <see cref="facing"/>; this
    /// component turns that into walk/idle animation, facing, instrument jamming, music notes and a hop
    /// when the actor speaks.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CutsceneActor : MonoBehaviour
    {
        [Tooltip("Animated by the Timeline. While true the instrument bobs and music notes rise.")]
        public bool playing;

        [Tooltip("Animated by the Timeline. Positive faces right, negative faces left. Walking overrides it.")]
        public float facing = 1f;

        [Tooltip("While true the actor keeps hopping for joy (the ending's celebration and cheering parents).")]
        public bool cheering;

        [SerializeField] private CutsceneTuning tuning;
        [Tooltip("Siblings: the tint comes from the character.")]
        [SerializeField] private CharacterDefinition character;
        [Tooltip("Used when no character is set (the parents).")]
        [SerializeField] private Color tint = Color.white;

        [Header("Parts")]
        [Tooltip("Moved for hops and nods; parent of the body and hands.")]
        [SerializeField] private Transform visual;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Animator bodyAnimator;
        [Tooltip("Holds the instrument sprites; mirrored with the facing.")]
        [SerializeField] private Transform hands;

        [Header("Accessories")]
        [Tooltip("Untinted overlay drawn over the body (e.g. Dad's moustache). Shown only when frames are set.")]
        [SerializeField] private SpriteRenderer accessory;
        [Tooltip("One overlay per body frame, in the body sheet's order (AnimationSheet_0, _1, ...). Empty frames show nothing.")]
        [SerializeField] private Sprite[] accessoryFrames = System.Array.Empty<Sprite>();

        [Header("Music notes")]
        [SerializeField] private Sprite noteSprite;
        [SerializeField] private Material noteMaterial;
        [Tooltip("Offsets this actor's jam so the siblings don't bob in lockstep.")]
        [SerializeField, Range(0f, 1f)] private float jamPhase;

        private static readonly int MovingId = Animator.StringToHash("Moving");
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PlayerTintId = Shader.PropertyToID("_PlayerTint");

        private struct Note
        {
            public SpriteRenderer renderer;
            public float bornAt;
            public Vector3 start;
            public float drift;
        }

        private readonly List<Note> _notes = new();
        private readonly Stack<SpriteRenderer> _freeNotes = new();
        private Vector3 _lastPosition;
        private Vector3 _visualRest;
        private Vector3 _handsRest;
        private Vector3 _handsScale = Vector3.one;
        private float _speakStartedAt = float.NegativeInfinity;
        private float _nextNoteAt;
        private float _faceSign = 1f;

        public CutsceneTuning.ActorSettings Settings => tuning != null ? tuning.actors : null;

        private void Awake()
        {
            if (visual != null) _visualRest = visual.localPosition;
            if (hands != null)
            {
                _handsRest = hands.localPosition;
                _handsScale = new Vector3(Mathf.Abs(hands.localScale.x), hands.localScale.y, hands.localScale.z);
            }
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _faceSign = facing < 0f ? -1f : 1f;
            ApplyTint();
        }

        private void OnValidate() => ApplyTint();

        /// <summary>Hop to show who is talking.</summary>
        public void Speak() => _speakStartedAt = Time.time;

        private void LateUpdate()
        {
            var settings = Settings;
            if (settings == null) return;

            var dt = Time.deltaTime;
            var position = transform.position;
            var delta = position - _lastPosition;
            delta.y = 0f;
            _lastPosition = position;
            var speed = dt > 0f ? delta.magnitude / dt : 0f;
            var moving = speed > settings.idleSpeed;

            if (bodyAnimator != null && bodyAnimator.runtimeAnimatorController != null)
            {
                bodyAnimator.SetBool(MovingId, moving);
                bodyAnimator.SetFloat(SpeedId, speed / settings.runSpeed);
            }

            // walking faces the way it goes; standing still uses the authored facing.
            if (moving && Mathf.Abs(delta.x) > 0.0001f) _faceSign = Mathf.Sign(delta.x);
            else if (!moving && Mathf.Abs(facing) > 0.01f) _faceSign = Mathf.Sign(facing);
            if (body != null) body.flipX = _faceSign < 0f;
            UpdateAccessory();

            var jamWave = Mathf.Sin((Time.time * settings.jamBobRate + jamPhase) * Mathf.PI * 2f);

            if (visual != null)
            {
                var hop = 0f;
                var bounceSeconds = tuning.dialogue.speakerBounceSeconds;
                var t = (Time.time - _speakStartedAt) / bounceSeconds;
                if (t >= 0f && t < 1f) hop = tuning.dialogue.speakerBounceHeight * Mathf.Sin(t * Mathf.PI);
                var nod = playing ? settings.jamBobHeight * 0.5f * Mathf.Abs(jamWave) : 0f;
                // cheering: repeated hops, offset per actor by the jam phase so they don't jump in lockstep.
                var cheer = cheering
                    ? settings.cheerHopHeight * Mathf.Abs(Mathf.Sin((Time.time * settings.cheerHopRate + jamPhase) * Mathf.PI))
                    : 0f;
                visual.localPosition = _visualRest + Vector3.up * (Mathf.Max(hop, cheer) + nod);
            }

            if (hands != null)
            {
                hands.localScale = new Vector3(_handsScale.x * _faceSign, _handsScale.y, _handsScale.z);
                hands.localPosition = playing ? _handsRest + Vector3.up * (settings.jamBobHeight * jamWave) : _handsRest;
                hands.localRotation = playing ? Quaternion.Euler(0f, 0f, settings.jamTilt * jamWave * _faceSign) : Quaternion.identity;
            }

            UpdateNotes(settings);
        }

        // the accessory follows the body's animation frame by frame number, so it walks and idles with it.
        private void UpdateAccessory()
        {
            if (accessory == null) return;
            var frame = body != null && body.sprite != null ? FrameIndex(body.sprite) : -1;
            var overlay = frame >= 0 && frame < accessoryFrames.Length ? accessoryFrames[frame] : null;
            accessory.sprite = overlay;
            accessory.enabled = overlay != null;
            accessory.flipX = body.flipX;
        }

        private readonly Dictionary<Sprite, int> _frameIndices = new();

        private int FrameIndex(Sprite sprite)
        {
            if (_frameIndices.TryGetValue(sprite, out var index)) return index;
            var name = sprite.name;
            var underscore = name.LastIndexOf('_');
            index = underscore >= 0 && int.TryParse(name.Substring(underscore + 1), out var parsed) ? parsed : -1;
            _frameIndices[sprite] = index;
            return index;
        }

        private void UpdateNotes(CutsceneTuning.ActorSettings settings)
        {
            if (playing && noteSprite != null && Time.time >= _nextNoteAt)
            {
                _nextNoteAt = Time.time + settings.noteInterval * Random.Range(0.8f, 1.2f);
                SpawnNote(settings);
            }

            for (var i = _notes.Count - 1; i >= 0; i--)
            {
                var note = _notes[i];
                var age = (Time.time - note.bornAt) / settings.noteLifetime;
                if (age >= 1f || note.renderer == null)
                {
                    if (note.renderer != null)
                    {
                        note.renderer.gameObject.SetActive(false);
                        _freeNotes.Push(note.renderer);
                    }

                    _notes.RemoveAt(i);
                    continue;
                }

                note.renderer.transform.position = note.start
                    + Vector3.up * (settings.noteRise * age)
                    + Vector3.right * (note.drift * Mathf.Sin(age * Mathf.PI * 2f));
                var color = note.renderer.color;
                color.a = 1f - age * age;
                note.renderer.color = color;
            }
        }

        private void SpawnNote(CutsceneTuning.ActorSettings settings)
        {
            var renderer = _freeNotes.Count > 0 ? _freeNotes.Pop() : CreateNoteRenderer();
            renderer.gameObject.SetActive(true);
            renderer.transform.localScale = Vector3.one * settings.noteScale;
            renderer.color = character != null ? character.Tint : tint;
            var origin = hands != null ? hands.position : transform.position + Vector3.up;
            _notes.Add(new Note
            {
                renderer = renderer,
                bornAt = Time.time,
                start = origin + Vector3.up * 0.3f,
                drift = Random.Range(-0.12f, 0.12f)
            });
        }

        private SpriteRenderer CreateNoteRenderer()
        {
            var go = new GameObject("Note");
            go.transform.SetParent(transform, false);
            // the sprite layer keeps the pixel-art renderer from outlining the note's quad as world geometry.
            go.layer = body != null ? body.gameObject.layer : gameObject.layer;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = noteSprite;
            if (noteMaterial != null) renderer.sharedMaterial = noteMaterial;
            return renderer;
        }

        private void ApplyTint()
        {
            if (body == null) return;
            var block = new MaterialPropertyBlock();
            body.GetPropertyBlock(block);
            block.SetColor(PlayerTintId, character != null ? character.Tint : tint);
            body.SetPropertyBlock(block);
        }
    }
}
