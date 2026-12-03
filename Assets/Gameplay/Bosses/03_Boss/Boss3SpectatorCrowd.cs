using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Game50033
{
    [DisallowMultipleComponent]
    internal sealed class Boss3SpectatorCrowd : MonoBehaviour
    {
        private struct Playback
        {
            internal SpriteRenderer Renderer;
            internal Sprite[] Frames;
            internal float Cursor;
            internal float Speed;
        }

        [SerializeField] private Boss3SpectatorCrowdTuning tuning;

        private Playback[] _playback;

        private void Awake()
        {
            if (!tuning || tuning.loops == null)
            {
                enabled = false;
                return;
            }

            // A duplicated group carries its assigned sprite, which identifies its animation loop.
            var loopsBySprite = new Dictionary<Sprite, Sprite[]>();
            foreach (var loop in tuning.loops)
            {
                if (loop.frames == null) continue;
                foreach (var frame in loop.frames)
                    if (frame) loopsBySprite.TryAdd(frame, loop.frames);
            }

            // Crowd animation should leave the encounter's random sequence untouched.
            var random = new Random();
            var renderers = GetComponentsInChildren<SpriteRenderer>(includeInactive: true);
            _playback = new Playback[renderers.Length];
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (!renderer.sprite || !loopsBySprite.TryGetValue(renderer.sprite, out var frames)) continue;
                renderer.flipX = random.Next(2) == 0;
                _playback[i] = new Playback
                {
                    Renderer = renderer,
                    Frames = frames,
                    Cursor = (float)random.NextDouble() * frames.Length,
                    Speed = Mathf.Max(0f, 1f + ((float)random.NextDouble() * 2f - 1f) * tuning.speedVariation)
                };
            }

            Present(0f);
        }

        private void LateUpdate() => Present(Time.deltaTime * tuning.framesPerSecond);

        private void Present(float advance)
        {
            for (var i = 0; i < _playback.Length; i++)
            {
                ref var group = ref _playback[i];
                if (!group.Renderer) continue;
                group.Cursor = Mathf.Repeat(group.Cursor + advance * group.Speed, group.Frames.Length);
                var frame = group.Frames[(int)group.Cursor];
                if (group.Renderer.sprite != frame) group.Renderer.sprite = frame;
            }
        }
    }
}
