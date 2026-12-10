namespace Game50033
{
    using System;
    using UnityEngine;

    /// <summary>Presentation settings shared by every cutscene: dialogue, skipping, fades, actors and speaker styles.</summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Cutscene", fileName = "CutsceneTuning")]
    public sealed class CutsceneTuning : ScriptableObject
    {
        [Serializable]
        public sealed class DialogueSettings
        {
            [Tooltip("How fast a line types out. Pressing during typing shows the whole line.")]
            [Min(1f)] public float charactersPerSecond = 45f;
            [Tooltip("How high the speaking actor hops when their line starts, in world units.")]
            [Min(0f)] public float speakerBounceHeight = 0.18f;
            [Min(0.01f)] public float speakerBounceSeconds = 0.25f;
        }

        [Serializable]
        internal sealed class DialoguePresentation
        {
            [Min(1f)] public float continuationNoteSize = 24f;
            [Min(0f)] public float continuationNoteAmplitude = 3f;
            [Min(0f)] public float continuationNoteFrequency = 0.85f;
            [Range(0f, 1f)] public float speakerAccentInfluence = 0.45f;
        }

        [Serializable]
        public sealed class SkipSettings
        {
            [Tooltip("Seconds any player must hold the advance button to skip the whole cutscene.")]
            [Min(0.1f)] public float holdSeconds = 1f;
        }

        [Serializable]
        public sealed class FadeSettings
        {
            [Min(0f)] public float fadeInSeconds = 0.8f;
            [Min(0f)] public float fadeOutSeconds = 0.8f;
        }

        [Serializable]
        public sealed class ActorSettings
        {
            [Tooltip("Horizontal speed treated as a full run by the player animator.")]
            [Min(0.1f)] public float runSpeed = 5f;
            [Tooltip("Below this horizontal speed an actor plays idle.")]
            [Min(0f)] public float idleSpeed = 0.1f;
            [Tooltip("While playing: how far the instrument bobs, in world units.")]
            [Min(0f)] public float jamBobHeight = 0.07f;
            [Tooltip("While playing: bobs per second.")]
            [Min(0f)] public float jamBobRate = 2.2f;
            [Tooltip("While playing: how far the instrument rocks, in degrees.")]
            [Min(0f)] public float jamTilt = 10f;
            [Tooltip("While playing: seconds between music notes.")]
            [Min(0.05f)] public float noteInterval = 0.55f;
            [Min(0f)] public float noteRise = 0.9f;
            [Min(0.05f)] public float noteLifetime = 1.2f;
            [Min(0f)] public float noteScale = 0.25f;
            [Tooltip("While cheering: hop height in world units.")]
            [Min(0f)] public float cheerHopHeight = 0.25f;
            [Tooltip("While cheering: hops per second.")]
            [Min(0f)] public float cheerHopRate = 2.2f;
        }

        [Serializable]
        public sealed class SpeakerStyle
        {
            public CutsceneSpeaker speaker;
            [Tooltip("Siblings: name and colour come from the character.")]
            public CharacterDefinition character;
            [Tooltip("Used when no character is set.")]
            public string displayName;
            [Tooltip("Used when no character is set.")]
            public Color color = Color.white;

            [Header("Voice")]
            [Tooltip("Short blip played while this speaker's text types out (gibberish talking).")]
            public AudioClip voice;
            [Tooltip("Each blip picks a random pitch in this range.")]
            public Vector2 voicePitch = new(0.95f, 1.1f);
            [Tooltip("Letters typed between blips.")]
            [Min(1)] public int charactersPerBlip = 2;
            [Range(0f, 1f)] public float voiceVolume = 0.8f;

            public string Name => character != null ? character.DisplayName : displayName;
            public Color Color => character != null ? character.Tint : color;
        }

        public DialogueSettings dialogue = new();
        [SerializeField] internal DialoguePresentation presentation = new();
        public SkipSettings skip = new();
        public FadeSettings fades = new();
        public ActorSettings actors = new();
        public SpeakerStyle[] speakers = Array.Empty<SpeakerStyle>();

        internal int PresentationRevision { get; private set; }

        private void OnValidate() => PresentationRevision++;

        public SpeakerStyle GetSpeaker(CutsceneSpeaker speaker)
        {
            foreach (var style in speakers)
                if (style != null && style.speaker == speaker) return style;
            return null;
        }
    }
}
