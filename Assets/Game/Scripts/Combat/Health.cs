using System;
using UnityEngine;

namespace DungeonShooter
{
    public class Health : MonoBehaviour
    {
        [SerializeField] int max = 3;

        public int Max => max;
        public int Current { get; private set; }
        public int Shield { get; private set; }
        public bool Invulnerable { get; set; }
        public bool IsDead => Current <= 0;

        public event Action<Health> Died;
        public event Action Changed;
        public event Action Damaged;
        public event Action Hit;   // любой прошедший удар: и по HP, и по щиту

        void Awake() => Current = max;

        public void SetMax(int value)
        {
            max = value;
            Current = value;
            Shield = 0;
            Changed?.Invoke();
        }

        // true, если удар «прошёл» (снял щит или HP).
        public bool TakeDamage(int amount)
        {
            if (Invulnerable || IsDead || amount <= 0) return false;
            if (Shield > 0)
            {
                Shield--;
                Changed?.Invoke();
                Hit?.Invoke();
                return true;
            }
            Current = Mathf.Max(0, Current - amount);
            Changed?.Invoke();
            Damaged?.Invoke();
            Hit?.Invoke();
            if (Current == 0) Died?.Invoke(this);
            return true;
        }

        public void Heal(int amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(max, Current + amount);
            Changed?.Invoke();
        }

        // Увеличивает максимум и сразу лечит на ту же величину (улучшение с пульта).
        public void IncreaseMax(int amount)
        {
            max += amount;
            if (!IsDead) Current = Mathf.Min(max, Current + amount);
            Changed?.Invoke();
        }

        public void AddShield(int amount)
        {
            Shield += amount;
            Changed?.Invoke();
        }
    }
}
