using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DungeonShooter
{
    // Камера сверху: мягко догоняет игрока и чуть смещается в сторону прицела.
    // Эффекты: тряска и красная виньетка при уроне, рывок FOV и хроматическая аберрация при дэше.
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        [Header("Следование")]
        public Vector3 offset = new Vector3(0f, 15f, -8.5f);
        [Tooltip("Время сглаживания, с (больше — плавнее и ленивее)")]
        [Range(0.02f, 1f)] public float smoothTime = 0.28f;
        [Tooltip("Смещение к прицелу, доля расстояния игрок→курсор")]
        [Range(0f, 0.5f)] public float aimLookAhead = 0.15f;
        [Tooltip("Максимум смещения к прицелу, м")]
        [Range(0f, 8f)] public float maxAimLookAhead = 3f;
        [Tooltip("Смещение по ходу движения: на сколько секунд пути вперёд смотреть")]
        [Range(0f, 1.5f)] public float moveLookAhead = 0.45f;
        [Tooltip("Максимум смещения по ходу движения, м")]
        [Range(0f, 8f)] public float maxMoveLookAhead = 3f;
        [Tooltip("Максимум суммарного смещения (движение + прицел), м")]
        [Range(0f, 10f)] public float maxLookAhead = 5f;
        [Tooltip("Сглаживание смещения, с: не даёт камере дёргаться при резкой смене направления")]
        [Range(0.05f, 1.5f)] public float lookAheadSmoothTime = 0.45f;

        [Header("Урон")]
        [Range(0f, 1f)] public float damageShake = 0.55f;
        [Range(0f, 1f)] public float damageVignette = 0.5f;
        public Color damageColor = new Color(0.8f, 0.05f, 0.05f);

        [Header("Рывок")]
        [Range(0f, 20f)] public float dashFovKick = 7f;
        [Range(0f, 1f)] public float dashAberration = 0.8f;
        [Range(0f, 1f)] public float dashShake = 0.12f;

        [Header("Тряска")]
        [Tooltip("Максимальное смещение при полной тряске, м")]
        [Range(0f, 2f)] public float maxShakeOffset = 0.6f;
        [Range(0f, 10f)] public float maxShakeAngle = 3f;
        [Range(1f, 60f)] public float shakeFrequency = 22f;
        [Range(0.1f, 5f)] public float traumaDecay = 1.6f;

        public Volume volume;

        Camera cam;
        Transform target;
        Player player;
        Vector3 velocity;
        Vector3 lookAhead, lookAheadVelocity, lastMoveVelocity;
        Vector3 basePosition;
        Quaternion baseRotation;
        float baseFov;
        float trauma, fovKick, aberration, damageFlash;
        Vignette vignette;
        ChromaticAberration chroma;
        float baseVignette;
        Color baseVignetteColor;

        void Awake()
        {
            cam = GetComponent<Camera>();
            baseFov = cam.fieldOfView;
            if (volume != null && volume.profile != null)
            {
                volume.profile.TryGet(out vignette);
                volume.profile.TryGet(out chroma);
                if (vignette != null) { baseVignette = vignette.intensity.value; baseVignetteColor = vignette.color.value; }
            }
        }

        public void Follow(Player p)
        {
            player = p;
            target = p.transform;
            basePosition = target.position + offset;
            transform.position = basePosition;
            transform.LookAt(target.position);
            baseRotation = transform.rotation;
            p.Health.Damaged += OnPlayerDamaged;
            p.Dashed += OnPlayerDashed;
        }

        void OnDestroy()
        {
            if (player == null) return;
            player.Health.Damaged -= OnPlayerDamaged;
            player.Dashed -= OnPlayerDashed;
        }

        public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        void OnPlayerDamaged()
        {
            AddTrauma(damageShake);
            damageFlash = 1f;
        }

        void OnPlayerDashed()
        {
            AddTrauma(dashShake);
            fovKick = 1f;
            aberration = 1f;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;

            // Точка слежения: игрок + смещение по ходу движения + смещение к прицелу (сумма ограничена и сглажена).
            if (player != null)
            {
                var toAim = player.AimPoint - target.position;
                toAim.y = 0f;
                var aimLead = Vector3.ClampMagnitude(toAim * aimLookAhead, maxAimLookAhead);
                // Скорость рывка не учитываем — иначе камеру швыряет вперёд на каждом дэше.
                var move = player.IsDashing ? lastMoveVelocity : player.Velocity;
                lastMoveVelocity = move;
                var moveLead = Vector3.ClampMagnitude(move * moveLookAhead, maxMoveLookAhead);
                var wanted = Vector3.ClampMagnitude(aimLead + moveLead, maxLookAhead);
                lookAhead = Vector3.SmoothDamp(lookAhead, wanted, ref lookAheadVelocity, lookAheadSmoothTime);
            }
            basePosition = Vector3.SmoothDamp(basePosition, target.position + lookAhead + offset, ref velocity, smoothTime);

            // Тряска: перлин-шум, сила = trauma².
            trauma = Mathf.Max(0f, trauma - traumaDecay * dt);
            float shake = trauma * trauma;
            float t = Time.time * shakeFrequency;
            var shakeOffset = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * maxShakeOffset * shake;
            float roll = (Mathf.PerlinNoise(t, t) - 0.5f) * 2f * maxShakeAngle * shake;

            transform.position = basePosition + shakeOffset;
            transform.rotation = baseRotation * Quaternion.Euler(0f, 0f, roll);

            // Рывок: FOV и аберрация быстро возвращаются к норме.
            fovKick = Mathf.MoveTowards(fovKick, 0f, dt * 4f);
            cam.fieldOfView = baseFov + dashFovKick * Mathf.SmoothStep(0f, 1f, fovKick);
            aberration = Mathf.MoveTowards(aberration, 0f, dt * 3f);
            if (chroma != null) chroma.intensity.value = dashAberration * aberration;

            // Урон: виньетка краснеет и сжимается.
            damageFlash = Mathf.MoveTowards(damageFlash, 0f, dt * 2.5f);
            if (vignette != null)
            {
                vignette.intensity.value = Mathf.Lerp(baseVignette, baseVignette + damageVignette, damageFlash);
                vignette.color.value = Color.Lerp(baseVignetteColor, damageColor, damageFlash);
            }
        }
    }
}
