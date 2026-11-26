using Unity.VisualScripting;
using UnityEngine;

namespace Game.Player
{
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float smoothSpeed = 0.125f;

        private float fixedZ;

        private void Awake()
        {
            if (target == null)
            {
                enabled = false;
                return;
            }

            fixedZ = transform.position.z;//缓存相机自己的Z轴位置，避免跟随目标时改变Z轴
        }

        private void LateUpdate()
        {
            Vector3 position = target.position;
            position.z = fixedZ;
            //将相机位置设置平滑移动至目标位置
            transform.position = Vector3.Lerp(transform.position, position, smoothSpeed);
        }
    }
}
