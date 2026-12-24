using UnityEngine;

namespace DungeonShooter
{
    // Направления для паттернов пуль. Флаг precomputedPatterns (ЛР 2 — кэширование результатов вычислений):
    //  • false — Sin/Cos на каждую пулю и новый массив на каждый залп (мусор для GC);
    //  • true  — таблица направлений с шагом 0.1°, посчитанная один раз, и общий буфер без аллокаций.
    public static class BulletPatterns
    {
        const int TableSize = 3600;
        static readonly Vector3[] Table = BuildTable();

        // Общий буфер залпа: заполняется и сразу расходуется вызывающим кодом (не хранить).
        public static readonly Vector3[] Buffer = new Vector3[256];

        static Vector3[] BuildTable()
        {
            var t = new Vector3[TableSize];
            for (int i = 0; i < TableSize; i++) t[i] = DirFromAngle(i * 360f / TableSize);
            return t;
        }

        public static Vector3 DirFromAngle(float deg)
        {
            float rad = deg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
        }

        static Vector3 FromTable(float deg)
        {
            int i = Mathf.RoundToInt(deg * (TableSize / 360f)) % TableSize;
            if (i < 0) i += TableSize;
            return Table[i];
        }

        static float AngleOf(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        // ---------- Наивные версии: новый массив + тригонометрия ----------

        public static Vector3[] Fan(Vector3 forward, int count, float spreadDeg)
        {
            var result = new Vector3[count];
            float center = AngleOf(forward);
            if (count == 1)
            {
                result[0] = DirFromAngle(center);
                return result;
            }
            float step = spreadDeg / (count - 1);
            for (int i = 0; i < count; i++)
                result[i] = DirFromAngle(center - spreadDeg / 2f + step * i);
            return result;
        }

        public static Vector3[] Ring(int count, float phaseDeg)
        {
            var result = new Vector3[count];
            float step = 360f / count;
            for (int i = 0; i < count; i++)
                result[i] = DirFromAngle(phaseDeg + step * i);
            return result;
        }

        // ---------- Запись в буфер (выбор реализации по флагу) ----------

        // Кольцо из count пуль в Buffer начиная с offset. Возвращает новый offset (конец записанного).
        public static int RingInto(int count, float phaseDeg, int offset) => RingInto(count, phaseDeg, Buffer, offset);

        public static int RingInto(int count, float phaseDeg, Vector3[] buffer, int offset)
        {
            count = Mathf.Min(count, buffer.Length - offset);
            if (!Opt.Settings.precomputedPatterns)
            {
                var a = Ring(count, phaseDeg);
                a.CopyTo(buffer, offset);
                return offset + count;
            }
            float step = 360f / count;
            for (int i = 0; i < count; i++) buffer[offset + i] = FromTable(phaseDeg + step * i);
            return offset + count;
        }

        public static int FanInto(Vector3 forward, int count, float spreadDeg, int offset)
        {
            count = Mathf.Min(count, Buffer.Length - offset);
            if (!Opt.Settings.precomputedPatterns)
            {
                var a = Fan(forward, count, spreadDeg);
                a.CopyTo(Buffer, offset);
                return offset + count;
            }
            float center = AngleOf(forward);
            if (count == 1) { Buffer[offset] = FromTable(center); return offset + 1; }
            float step = spreadDeg / (count - 1);
            for (int i = 0; i < count; i++) Buffer[offset + i] = FromTable(center - spreadDeg / 2f + step * i);
            return offset + count;
        }
    }
}
