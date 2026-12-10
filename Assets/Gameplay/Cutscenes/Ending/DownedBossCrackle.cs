namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// The defeated DJ lying on the stage during the ending: rests on the first frame, then every so often
    /// plays the spark frames once and settles again. Presentation only; it sits inactive in the Boss 3 scene
    /// until the ending's Started event switches it on. Frames and timing are in Ending Cutscene Tuning.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class DownedBossCrackle : MonoBehaviour
    {
        [SerializeField] private EndingCutsceneTuning tuning;

        private SpriteRenderer _renderer;
        private int _frame;
        private float _nextFrameAt;

        private void OnEnable()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _frame = 0;
            ShowFrame();
        }

        private void Update()
        {
            var frames = Frames;
            if (frames.Length < 2 || Time.time < _nextFrameAt) return;
            _frame = (_frame + 1) % frames.Length;
            ShowFrame();
        }

        private Sprite[] Frames => tuning != null && tuning.downedBoss.frames != null
            ? tuning.downedBoss.frames : System.Array.Empty<Sprite>();

        private void ShowFrame()
        {
            var frames = Frames;
            if (frames.Length == 0) return;
            if (frames[_frame] != null) _renderer.sprite = frames[_frame];

            var settings = tuning.downedBoss;
            var rest = settings.restSeconds;
            _nextFrameAt = Time.time + (_frame == 0
                ? Random.Range(Mathf.Min(rest.x, rest.y), Mathf.Max(rest.x, rest.y))
                : settings.sparkFrameSeconds);
        }
    }
}
