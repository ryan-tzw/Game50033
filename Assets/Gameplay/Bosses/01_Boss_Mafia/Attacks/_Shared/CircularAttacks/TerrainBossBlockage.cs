namespace Game50033
{
    using System.Collections.Generic;
    using System.Drawing;
    using Unity.VisualScripting;
    using UnityEngine;
    using UnityEngine.UIElements;
    using UnityEngine.Windows.Speech;

    public class TerrainBossBlockage : CircularBossAttack
    {
        public GameObject molotovAttack;
        public float molotovSpeed = 1.0f;
        private Dictionary<GameObject, Vector3> _points;

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            _points = new Dictionary<GameObject, Vector3>();
        }

        protected override void Update()
        {
            base.Update();
            if (boss.transform.position == Vector3.zero) PlayReleaseSound();
            if (_points.Count > 1)
            {
                foreach (var kv in _points)
                {
                    if (kv.Key != null)
                    {
                        if (kv.Key.transform.position != kv.Value)
                        {
                            // Debug.Log("Moving molotov!");
                            kv.Key.transform.position = Vector3.MoveTowards(kv.Key.transform.position, kv.Value, molotovSpeed * Time.deltaTime);
                        }
                        else
                        {
                            var blockage = Instantiate(lingeringObject, kv.Value, Quaternion.identity);
                            blockage.transform.SetParent(transform);
                            Destroy(kv.Key.gameObject);
                        }
                    }
                }
            }
        }

        protected override void AttackTowardPoint(Vector3 pointOnCircumference)
        {
            GameObject molotov = Instantiate(molotovAttack, Vector3.zero, Quaternion.identity);
            _points.Add(molotov, pointOnCircumference);

        }
    }
}
