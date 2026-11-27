using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Game.Pooling
{
    public sealed class PrefabPool : MonoBehaviour
    {
        [SerializeField] private int maxInactivePerPrefab = 64;

        // 记录每个预制体的对象池，避免重复创建。
        private readonly Dictionary<GameObject, ObjectPool<GameObject>> pools = new();
        // 记录每个借出的实例对应的对象池，方便归还时找到对应的池。
        private readonly Dictionary<GameObject, ObjectPool<GameObject>> rented = new();
        private Transform creationRoot;

        private void Awake()
        {
            var root = new GameObject("Pool Creation");
            root.transform.SetParent(transform, false);
            root.SetActive(false);
            creationRoot = root.transform;
        }

        // 通过对象池借出一个失活的实例，并设置位置和旋转。
        public T RentInactive<T>(T prefab, Vector3 position, Quaternion rotation)
            where T : Component
        {
            GameObject key = prefab.gameObject;
            if (!pools.TryGetValue(key, out var pool))
            {
                pool = new ObjectPool<GameObject>(
                    () => CreateInactive(key),
                    actionOnRelease: item => item.SetActive(false),
                    actionOnDestroy: item => Destroy(item),
                    maxSize: maxInactivePerPrefab);

                pools.Add(key, pool);
            }

            GameObject instance = pool.Get();
            instance.transform.SetPositionAndRotation(position, rotation);
            rented.Add(instance, pool);// 记录借出，方便归还时找到对应的池。
            return instance.GetComponent<T>();
        }

        public void Return(Component item)
        {
            GameObject instance = item.gameObject;

            // 先取消这次借出记录，再触发失活与组件清理。
            if (rented.Remove(instance, out var pool))
                pool.Release(instance);// 归还到对应的池。
        }

        private GameObject CreateInactive(GameObject prefab)
        {
            // 在失活父物体下创建，避免借出参数写入前触发 OnEnable。
            GameObject instance = Instantiate(prefab, creationRoot);
            instance.SetActive(false);
            instance.transform.SetParent(transform, false);
            return instance;
        }
    }
}