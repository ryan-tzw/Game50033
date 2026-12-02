using System.Collections;
using UnityEngine;

namespace Game50033
{
    public sealed class Boss3ArenaDoorway : MonoBehaviour
    {
        [SerializeField] private Transform panel;
        [SerializeField, Min(0f)] private float animationDuration = 0.6f;
        [SerializeField] private Vector3 openPosition;
        [SerializeField] private Vector3 closedPosition;
        [SerializeField] private bool startsOpen;

        private Coroutine _animation;

        private void Awake() => SetPose(startsOpen);

        public void Open() => Move(open: true);
        public void Close() => Move(open: false);

        private void Move(bool open)
        {
            if (!panel) return;
            if (_animation != null)
            {
                StopCoroutine(_animation);
                _animation = null;
            }

            var destination = open ? openPosition : closedPosition;
            if (!Application.isPlaying || !isActiveAndEnabled || animationDuration <= 0f
                || panel.localPosition == destination)
            {
                SetPose(open);
                return;
            }
            _animation = StartCoroutine(Animate(open, destination));
        }

        private IEnumerator Animate(bool open, Vector3 destination)
        {
            var from = panel.localPosition;
            panel.gameObject.SetActive(true);
            var elapsed = 0f;
            while (elapsed < animationDuration)
            {
                panel.localPosition = Vector3.Lerp(from, destination,
                    Mathf.SmoothStep(0f, 1f, elapsed / animationDuration));
                yield return null;
                elapsed += Time.deltaTime;
            }
            SetPose(open);
            _animation = null;
        }

        private void SetPose(bool open)
        {
            if (!panel) return;
            panel.localPosition = open ? openPosition : closedPosition;
            panel.gameObject.SetActive(!open);
        }

        private void OnDisable()
        {
            if (_animation != null) StopCoroutine(_animation);
            _animation = null;
        }
    }
}
