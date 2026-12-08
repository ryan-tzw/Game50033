namespace Game50033
{
    using System;
    using System.Collections;
    using UnityEngine;
    using UnityEngine.Events;

    /// <summary>
    /// Lobby tutorial: a list of steps. Each step plays some dialogue (players locked, camera optionally
    /// focused on something), then can wait for the players to do a task before the next step.
    /// </summary>
    public sealed class LobbyTutorial : MonoBehaviour
    {
        [Serializable]
        public class Step
        {
            [Tooltip("Lines from the dialogue script for this step, in order.")]
            public string[] lineIds = Array.Empty<string>();
            [Tooltip("Optional: what the camera pans and zooms to during this step's dialogue.")]
            public Transform focusPoint;
            [Tooltip("After the dialogue, wait until CompleteTask() is called before the next step.")]
            public bool waitForTask;
            [Tooltip("What finishes this step's task automatically. None = something calls CompleteTask() (e.g. a trigger).")]
            public TutorialGoal goal;
            [Tooltip("How much: damage for Deal Damage, a count for the others.")]
            public float goalAmount = 1f;

            [Tooltip("Before this step's dialogue (e.g. show the thing it talks about).")]
            public UnityEvent onStepStart = new();
            [Tooltip("When the players get control for this step's task (e.g. enable its trigger).")]
            public UnityEvent onTaskStart = new();
            [Tooltip("When this step's task is completed (e.g. disable its trigger, open the next area).")]
            public UnityEvent onTaskComplete = new();
    
        }
        [SerializeField] private GameManager gameManager;
        [SerializeField] private TutorialDialoguePlayer dialogue;
        [SerializeField] private TutorialCombatTracker combat;
        [Header("Triggers")]
        [SerializeField] private TrainingZone[] taskTriggers = Array.Empty<TrainingZone>();
        [SerializeField] private Step[] steps = Array.Empty<Step>();

        [Header("Camera")]
        [Tooltip("Empty = the main camera.")]
        [SerializeField] private Camera targetCamera;
        [Tooltip("The script that normally moves the camera (e.g. CameraFollow); paused while focused.")]
        [SerializeField] private Behaviour cameraFollow;
        [Tooltip("Orthographic size while focused. Smaller = more zoomed in.")]
        [SerializeField, Min(0.01f)] private float zoomedSize = 3f;
        [SerializeField, Min(0f)] private float panTime = 0.8f;
        [SerializeField] private AnimationCurve easing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Afterwards")]
        [Tooltip("Runs after the last step, e.g. GameManager.StartRun.")]
        [SerializeField] private UnityEvent afterTutorial = new();


        private bool _running;
        private bool _dialogueDone;
        private bool _taskDone;
        private bool _waitingForTask;

        public bool IsRunning => _running;

        private void OnEnable()
        {
            if (gameManager != null) gameManager.TutorialAccepted += Begin;
            foreach (var trigger in taskTriggers)
                if (trigger != null) trigger.PlayersEntered += CompleteTask;
            if (combat != null) combat.GoalReached += CompleteTask;
        }

        private void OnDisable()
        {
            if (gameManager != null) gameManager.TutorialAccepted -= Begin;
            foreach (var trigger in taskTriggers)
                if (trigger != null) trigger.PlayersEntered -= CompleteTask;
            if (combat != null) combat.GoalReached -= CompleteTask;
        }

        public void Begin()
        {
            if (_running || dialogue == null) return;
            dialogue.gameObject.SetActive(true);
            StartCoroutine(Run());
        }

        /// <summary>Call from anything the players do (a trigger zone, a target being hit...) to finish the current task.</summary>
        public void CompleteTask()
        {
            if (_waitingForTask) _taskDone = true;
        }

        private IEnumerator Run()
        {
            _running = true;
            var cam = targetCamera != null ? targetCamera : Camera.main;

            foreach (var step in steps)
            {
                step.onStepStart.Invoke();

                // ---- dialogue: players locked, camera optionally on the focus point
                SetPlayersLocked(true);

                var startPosition = cam.transform.position;
                var startSize = cam.orthographicSize;
                var focused = step.focusPoint != null;
                if (focused)
                {
                    if (cameraFollow != null) cameraFollow.enabled = false;
                    var focusPosition = startPosition + FlatOffsetTo(cam, step.focusPoint.position);
                    yield return Move(cam, startPosition, focusPosition, startSize, zoomedSize);
                }

                _dialogueDone = false;
                dialogue.Finished.AddListener(HandleDialogueFinished);
                dialogue.Play(step.lineIds);
                while (!_dialogueDone) yield return null;
                dialogue.Finished.RemoveListener(HandleDialogueFinished);

                if (focused)
                {
                    yield return Move(cam, cam.transform.position, startPosition, cam.orthographicSize, startSize);
                    if (cameraFollow != null) cameraFollow.enabled = true;
                }

                SetPlayersLocked(false);

                // ---- task: players free, wait until CompleteTask() (a trigger, or the combat goal)
                if (!step.waitForTask) continue;
                _taskDone = false;
                _waitingForTask = true;
                step.onTaskStart.Invoke();
                if (combat != null && step.goal != TutorialGoal.None) combat.StartGoal(step.goal, step.goalAmount);
                while (!_taskDone) yield return null;
                _waitingForTask = false;
                if (combat != null) combat.ClearGoal();
                step.onTaskComplete.Invoke();
            }

            _running = false;
            afterTutorial.Invoke();
        }

        private void HandleDialogueFinished() => _dialogueDone = true;

        // how far to slide the camera (flat on the ground) so it looks at the target instead of where it looks now
        private static Vector3 FlatOffsetTo(Camera cam, Vector3 target)
        {
            var ground = new Plane(Vector3.up, target);
            var view = new Ray(cam.transform.position, cam.transform.forward);
            if (!ground.Raycast(view, out var distance)) return Vector3.zero;

            var offset = target - view.GetPoint(distance);
            offset.y = 0f;
            return offset;
        }

        // unscaled, so it still works if time is slowed or paused
        private IEnumerator Move(Camera cam, Vector3 fromPosition, Vector3 toPosition, float fromSize, float toSize)
        {
            for (var t = 0f; t < panTime; t += Time.unscaledDeltaTime)
            {
                var k = easing.Evaluate(t / panTime);
                cam.transform.position = Vector3.LerpUnclamped(fromPosition, toPosition, k);
                if (cam.orthographic) cam.orthographicSize = Mathf.LerpUnclamped(fromSize, toSize, k);
                yield return null;
            }

            cam.transform.position = toPosition;
            if (cam.orthographic) cam.orthographicSize = toSize;
        }

        private void SetPlayersLocked(bool locked)
        {
            if (gameManager == null) return;
            foreach (var player in gameManager.Players)
                if (player != null) player.SetControlsLocked(locked);
        }

    }
}