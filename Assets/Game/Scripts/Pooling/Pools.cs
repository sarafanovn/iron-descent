using System.Collections.Generic;
using UnityEngine;

namespace DungeonShooter
{
    // Объекты, которым нужно сбрасывать состояние при повторном использовании из пула.
    public interface IPoolable
    {
        void OnSpawned();
        void OnDespawned();
    }


    // Object Pool (ЛР 2, 5): один пул на префаб, авторасширение, объекты не уничтожаются, а выключаются и переиспользуются.
    // Флаг OptimizationSettings.usePooling = false — «в лоб»: Instantiate/Destroy (для сравнения до/после).
    public static class Pools
    {
        static readonly Dictionary<GameObject, Stack<GameObject>> Free = new Dictionary<GameObject, Stack<GameObject>>();
        static Transform root;

        public static int Created { get; private set; }     // сколько экземпляров создано за сцену
        public static int Reused { get; private set; }      // сколько раз объект взят из пула
        public static int Destroyed { get; private set; }   // сколько уничтожено (режим без пула)
        public static int InPool { get; private set; }

        public static bool Enabled => Opt.Settings.usePooling;

        public static void Clear()
        {
            Free.Clear();
            root = null;
            Created = Reused = Destroyed = InPool = 0;
        }

        public static T Spawn<T>(T prefab, Vector3 position, Quaternion rotation) where T : Component =>
            Spawn(prefab.gameObject, position, rotation).GetComponent<T>();

        public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            GameObject go = null;
            PooledObject tag;
            bool pooling = Enabled;
            if (pooling && Free.TryGetValue(prefab, out var stack))
            {
                while (stack.Count > 0 && go == null) go = stack.Pop();   // null — если объект уничтожили извне
            }

            if (go != null)
            {
                InPool--;
                Reused++;
                go.transform.SetParent(null, false);
                go.transform.SetPositionAndRotation(position, rotation);
                go.transform.localScale = prefab.transform.localScale;
                tag = go.GetComponent<PooledObject>();
                tag.inPool = false;
                go.SetActive(true);
            }
            else
            {
                go = Object.Instantiate(prefab, position, rotation);
                Created++;
                tag = go.AddComponent<PooledObject>();
                tag.prefab = prefab;
            }

            foreach (var p in Callbacks(go, tag, pooling)) p.OnSpawned();
            return go;
        }

        public static void Despawn(GameObject go, float delay)
        {
            if (go == null) return;
            if (delay <= 0f) { Despawn(go); return; }
            var timer = go.GetComponent<DespawnTimer>();
            if (timer == null) timer = go.AddComponent<DespawnTimer>();   // не `??`: «фальшивый null» Unity
            timer.Begin(delay);
        }

        public static void Despawn(GameObject go)
        {
            if (go == null) return;
            var tag = go.GetComponent<PooledObject>();
            if (tag != null && tag.inPool) return;   // уже в пуле (двойной возврат)
            bool pooling = Enabled && tag != null;
            foreach (var p in Callbacks(go, tag, pooling)) p.OnDespawned();

            if (!pooling)
            {
                Destroyed++;
                Object.Destroy(go);
                return;
            }

            tag.inPool = true;
            go.SetActive(false);
            if (root == null) root = new GameObject("[Pools]").transform;
            go.transform.SetParent(root, false);
            if (!Free.TryGetValue(tag.prefab, out var stack)) Free[tag.prefab] = stack = new Stack<GameObject>();
            stack.Push(go);
            InPool++;
        }

        // IPoolable-компоненты задаются префабом; таймер возврата в этот список не входит.
        static IPoolable[] Callbacks(GameObject go, PooledObject tag, bool pooling) =>
            pooling ? (tag.callbacks ??= go.GetComponents<IPoolable>()) : go.GetComponents<IPoolable>();
    }

}
