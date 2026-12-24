using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DungeonShooter
{
    // Ноги (корень) смотрят по направлению движения, корпус (кости позвоночника) — на курсор.
    // Пули вылетают из точки перед корпусом в сторону курсора.
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public class Player : MonoBehaviour
    {
        public PlayerStats stats;
        public Animator animator;
        [Tooltip("Кости, которые скручиваются к прицелу (снизу вверх). Поворот делится между ними поровну.")]
        public Transform[] torsoBones;
        public ParticleSystem dashDust;
        [Tooltip("Кольцо под игроком + стрелка/линия прицела (как в Brawl Stars); поворачивается к прицелу независимо от тела")]
        public Transform aimIndicator;

        public Health Health { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Vector3 AimDirection { get; private set; } = Vector3.forward;
        public Vector3 AimPoint { get; private set; }
        public float DashCooldownLeft { get; private set; }
        public float DashCooldownFraction => DashCooldown <= 0f ? 0f : DashCooldownLeft / DashCooldown;
        public bool IsDashing => dashTimer > 0f;
        public bool IsHurtInvulnerable => hurtTimer > 0f;
        public float FireRateMultiplier { get; private set; } = 1f;

        public event Action Dashed;

        // Постоянные улучшения с пультов (поверх PlayerStats; сам ассет не меняется).
        public float DashCooldownMul { get; private set; } = 1f;
        public float SpeedMul { get; private set; } = 1f;
        public float FireRateMul { get; private set; } = 1f;
        public int DamageBonus { get; private set; }
        public float DashCooldown => stats.dashCooldown * DashCooldownMul;
        public float MoveSpeed => stats.moveSpeed * SpeedMul;
        public int BulletDamage => stats.bulletDamage + DamageBonus;

        static readonly int SpeedId = Animator.StringToHash("Speed");

        CharacterController controller;
        Camera cachedCamera;
        float dashTimer, fireTimer, fireRateBoostTimer;
        Vector3 dashDirection;
        float torsoTwist;
        float hurtTimer;
        Renderer[] modelRenderers;
        bool modelVisible = true;

        void Awake()
        {
            Health = GetComponent<Health>();
            controller = GetComponent<CharacterController>();
            cachedCamera = Camera.main;
            Health.SetMax(stats.maxHp);
            Health.Died += _ => OnDied();
            Health.Hit += () => hurtTimer = stats.hurtInvulnerability;
            Health.Damaged += () => Sfx.Play(SfxId.Hurt, transform.position, 0.8f);
            modelRenderers = animator != null ? animator.GetComponentsInChildren<Renderer>() : new Renderer[0];
            if (dashDust != null)
            {
                var emission = dashDust.emission;
                emission.enabled = false;
            }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing)
            {
                if (animator != null) animator.SetFloat(SpeedId, 0f);
                return;
            }
            GameInput.Refresh();
            if (Time.frameCount == gm.PlayStartFrame) return;
            bool cache = gm.Settings.cacheComponents;
            float dt = Time.deltaTime;

            // ЛР 1: без кэширования — Camera.main и GetComponent каждый кадр.
            Camera cam = cache ? cachedCamera : Camera.main;
            CharacterController cc = cache ? controller : GetComponent<CharacterController>();

            // Стик даёт аналоговую скорость (слабый наклон — медленнее), клавиатура — полную.
            var input = GameInput.Move;
            var move = new Vector3(input.x, 0f, input.y);

            if (GameInput.UsingGamepad)
            {
                // Прицел правым стиком (камера не повёрнута по Y, так что «вверх» = +Z). Стик отпущен — прицел сохраняется.
                var stick = GameInput.AimStick;
                if (stick != Vector2.zero) AimDirection = new Vector3(stick.x, 0f, stick.y).normalized;
                else if (move.sqrMagnitude > 0.04f && !GameInput.FireHeld) AimDirection = move.normalized;
                AimPoint = transform.position + AimDirection * 6f;
            }
            else if (GameInput.HasMouse)
            {
                // Прицел мышью: пересечение луча из камеры с плоскостью на высоте дула.
                var ray = cam.ScreenPointToRay(GameInput.MouseScreen);
                var plane = new Plane(Vector3.up, new Vector3(0f, stats.muzzleHeight, 0f));
                if (plane.Raycast(ray, out float enter))
                {
                    AimPoint = ray.GetPoint(enter);
                    var look = AimPoint - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.04f) AimDirection = look.normalized;
                }
            }

            // Рывок: неуязвимость на время рывка, пыль из-под ног.
            DashCooldownLeft = Mathf.Max(0f, DashCooldownLeft - dt);
            if (GameInput.DashPressed && DashCooldownLeft <= 0f && move.sqrMagnitude > 0.01f)
            {
                dashTimer = stats.dashDuration;
                DashCooldownLeft = DashCooldown;
                dashDirection = move.normalized;
                SetDust(true);
                if (dashDust != null) dashDust.Emit(14);
                Sfx.Play(SfxId.Dash, transform.position, 0.6f);
                Dashed?.Invoke();
            }
            Vector3 velocity = dashTimer > 0f ? dashDirection * stats.dashSpeed : move * MoveSpeed;
            if (dashTimer > 0f)
            {
                dashTimer -= dt;
                if (dashTimer <= 0f) SetDust(false);
            }
            // Неуязвим во время рывка и какое-то время после полученного удара.
            hurtTimer = Mathf.Max(0f, hurtTimer - dt);
            Health.Invulnerable = ReleaseBenchmark.Active || dashTimer > 0f || hurtTimer > 0f;
            cc.Move(velocity * dt);
            var pos = transform.position;
            if (pos.y != 0f) transform.position = new Vector3(pos.x, 0f, pos.z);
            Velocity = velocity;

            // Ноги: по движению; стоя на месте — к прицелу. Если корпус скручен сильнее предела — доворачиваем ноги.
            Vector3 legsDir = velocity.sqrMagnitude > 0.01f ? velocity.normalized : AimDirection;
            float twistNeeded = Vector3.SignedAngle(legsDir, AimDirection, Vector3.up);
            if (Mathf.Abs(twistNeeded) > stats.maxTorsoTwist)
                legsDir = Quaternion.AngleAxis(twistNeeded - Mathf.Sign(twistNeeded) * stats.maxTorsoTwist, Vector3.up) * legsDir;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(legsDir), stats.legsTurnSpeed * dt);

            // Стрельба.
            if (fireRateBoostTimer > 0f)
            {
                fireRateBoostTimer -= dt;
                if (fireRateBoostTimer <= 0f) FireRateMultiplier = 1f;
            }
            fireTimer -= dt;
            if (GameInput.FireHeld && fireTimer <= 0f)
            {
                fireTimer = stats.fireInterval / (FireRateMultiplier * FireRateMul);
                var dir = Quaternion.AngleAxis(UnityEngine.Random.Range(-stats.spreadDeg, stats.spreadDeg), Vector3.up) * AimDirection;
                ProjectileSpawner.Spawn(gm.Config.playerBulletPrefab, MuzzlePosition, dir, stats.bulletSpeed, BulletDamage);
                Sfx.Play(SfxId.PlayerShoot, transform.position, 0.35f);
            }

            if (animator != null) animator.SetFloat(SpeedId, move.magnitude);
        }

        public Vector3 MuzzlePosition => transform.position + Vector3.up * stats.muzzleHeight + AimDirection * 0.6f;

        void LateUpdate()
        {
            // Индикатор прицела смотрит точно в сторону выстрела, как бы ни были повёрнуты ноги.
            if (aimIndicator != null) aimIndicator.rotation = Quaternion.LookRotation(AimDirection);

            // Мигание во время неуязвимости после удара.
            bool visible = hurtTimer <= 0f || Health.IsDead || Mathf.Repeat(Time.time, 0.14f) < 0.08f;
            if (visible != modelVisible)
            {
                modelVisible = visible;
                foreach (var r in modelRenderers) if (r != null) r.enabled = visible;
            }

            // Поворот корпуса поверх анимации (после Animator).
            if (torsoBones == null || torsoBones.Length == 0) return;
            float target = Vector3.SignedAngle(transform.forward, AimDirection, Vector3.up);
            target = Mathf.Clamp(target, -stats.maxTorsoTwist, stats.maxTorsoTwist);
            torsoTwist = Mathf.MoveTowardsAngle(torsoTwist, target, 900f * Time.deltaTime);
            float share = torsoTwist / torsoBones.Length;
            foreach (var bone in torsoBones)
                if (bone != null) bone.rotation = Quaternion.AngleAxis(share, Vector3.up) * bone.rotation;
        }

        void SetDust(bool on)
        {
            if (dashDust == null) return;
            var emission = dashDust.emission;
            emission.enabled = on;
        }

        public void ApplyPickup(PickupType type)
        {
            switch (type)
            {
                case PickupType.Heal:
                    Health.Heal(1);
                    FloatingText.Show("+1 здоровье", FloatingText.Heal);
                    Sfx.Play(SfxId.Pickup);
                    break;
                case PickupType.FireRate:
                    FireRateMultiplier = stats.fireRateBoost;
                    fireRateBoostTimer = stats.fireRateBoostDuration;
                    FloatingText.Show("Скорострельность на " + Mathf.RoundToInt(stats.fireRateBoostDuration) + " с", FloatingText.Buff);
                    Sfx.Play(SfxId.Pickup);
                    break;
                case PickupType.Shield:
                    Health.AddShield(1);
                    FloatingText.Show("Щит", FloatingText.Shield);
                    Sfx.Play(SfxId.Pickup);
                    break;
            }
        }

        // Постоянное улучшение с пульта. Возвращает текст для всплывающей надписи.
        public string ApplyUpgrade(UpgradeType type)
        {
            switch (type)
            {
                case UpgradeType.DashCooldown: DashCooldownMul *= 0.85f; return "Перезарядка рывка −15%";
                case UpgradeType.MoveSpeed: SpeedMul *= 1.1f; return "Скорость +10%";
                case UpgradeType.Damage: DamageBonus += 1; return "Урон +1";
                case UpgradeType.MaxHp: Health.IncreaseMax(1); return "Макс. здоровье +1";
                default: FireRateMul *= 1.15f; return "Скорострельность +15%";
            }
        }

        void OnDied()
        {
            Velocity = Vector3.zero;
            SetDust(false);
            GameEvents.RaisePlayerDied();
        }
    }
}
