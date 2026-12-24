using UnityEngine;

namespace DungeonShooter
{
    // Процедурная анимация робота без скелета: двигает дочернюю модель поверх движения корня.
    // Походка (подпрыгивание в такт шагам, наклон вперёд, переваливание), появление, сплющивание от попадания, отдача.
    public class EnemyAnimator : MonoBehaviour, IPoolable
    {
        public Transform model;

        [Header("Походка")]
        [Tooltip("Высота подпрыгивания на шаге, м")]
        [Range(0f, 0.5f)] public float bobHeight = 0.12f;
        [Tooltip("Шагов на метр пути")]
        [Range(0.2f, 4f)] public float stepsPerMeter = 1.3f;
        [Tooltip("Наклон вперёд на полной скорости, °")]
        [Range(0f, 30f)] public float leanAngle = 12f;
        [Tooltip("Переваливание с боку на бок, °")]
        [Range(0f, 20f)] public float waddleAngle = 7f;
        [Tooltip("Скорость, при которой наклон максимальный, м/с")]
        [Range(0.5f, 10f)] public float fullLeanSpeed = 4f;

        [Header("Реакции")]
        [Range(0f, 1f)] public float spawnDuration = 0.35f;
        [Range(0f, 0.6f)] public float hitSquash = 0.25f;
        [Range(0f, 0.6f)] public float recoilDistance = 0.18f;

        Vector3 basePos, baseScale, lastPos;
        Quaternion baseRot;
        float phase, lean, spawnT, hitT, recoilT;

        void Awake()
        {
            if (model == null && transform.childCount > 0) model = transform.GetChild(0);
            basePos = model.localPosition;
            baseRot = model.localRotation;
            baseScale = model.localScale;
            lastPos = transform.position;
            phase = Random.value * 10f;
        }

        public void OnSpawned()
        {
            spawnT = hitT = recoilT = lean = 0f;
            lastPos = transform.position;
        }

        public void OnDespawned() { }

        public void Hit() => hitT = 1f;
        public void Recoil() => recoilT = 1f;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            var delta = transform.position - lastPos;
            lastPos = transform.position;
            delta.y = 0f;
            float speed = delta.magnitude / dt;

            phase += delta.magnitude * stepsPerMeter * Mathf.PI;
            float moving = Mathf.Clamp01(speed / 0.5f);
            lean = Mathf.Lerp(lean, Mathf.Clamp01(speed / fullLeanSpeed) * leanAngle, 8f * dt);

            float bob = Mathf.Abs(Mathf.Sin(phase)) * bobHeight * moving;
            float roll = Mathf.Sin(phase) * waddleAngle * moving;

            spawnT = Mathf.MoveTowards(spawnT, 1f, dt / Mathf.Max(spawnDuration, 0.01f));
            hitT = Mathf.MoveTowards(hitT, 0f, dt * 8f);
            recoilT = Mathf.MoveTowards(recoilT, 0f, dt * 10f);

            // Появление: «выпрыгивает» из пола с лёгким перелётом.
            float pop = spawnT >= 1f ? 1f : 1f - Mathf.Pow(1f - spawnT, 3f) + Mathf.Sin(spawnT * Mathf.PI) * 0.15f;
            var squash = new Vector3(1f + hitSquash * 0.5f * hitT, 1f - hitSquash * hitT, 1f + hitSquash * 0.5f * hitT);

            model.localPosition = basePos + Vector3.up * bob - Vector3.forward * (recoilDistance * recoilT);
            model.localRotation = Quaternion.Euler(lean, 0f, roll) * baseRot;
            model.localScale = Vector3.Scale(baseScale * pop, squash);
        }
    }
}
