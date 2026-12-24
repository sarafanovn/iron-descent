using UnityEngine;

namespace DungeonShooter
{
    // Метка экземпляра: из какого префаба он создан (ключ пула).
    public class PooledObject : MonoBehaviour
    {
        public GameObject prefab;
        public bool inPool;
        internal IPoolable[] callbacks;
    }
}
