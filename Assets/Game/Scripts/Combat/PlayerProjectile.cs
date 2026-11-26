using UnityEngine;

namespace Game.Combat
{
    public sealed class PlayerProjectile : MonoBehaviour
    {
        private static readonly int HitWall = Animator.StringToHash("Base Layer.hit_collider");

        [SerializeField] private LayerMask wallMask;
        [SerializeField] private float speed = 16f;
        [SerializeField] private float flightLifetime = 1.25f;
        [SerializeField] private float wallEffectDuration = 2.05f;

        private Animator animator;
        private Vector2 direction;
        private float remainingFlightTime;
        private bool flying;

        private void Awake()
        {
            animator = GetComponent<Animator>();
        }

        public void Launch(Vector2 shotDirection, Vector2 shooterPosition)
        {
            direction = shotDirection.normalized;
            remainingFlightTime = flightLifetime;

            // 贴墙开火时，先检查玩家中心到动画枪口之间是否有墙。
            flying = !TryHitWall(shooterPosition, transform.position);
        }

        private void FixedUpdate()
        {
            if (!flying)
                return;

            Vector3 current = transform.position;
            float step = Mathf.Min(Time.fixedDeltaTime, remainingFlightTime);//确保不会超过剩余飞行时间
            Vector2 next = (Vector2)current + direction * (speed * step);

            //检测飞行时的子弹是否撞墙，如果撞墙则停止飞行
            if (TryHitWall(current, next))
                return;

            //没有撞墙则继续飞行
            transform.position = new Vector3(next.x, next.y, current.z);
            remainingFlightTime -= step;

            if (remainingFlightTime <= 0f)
                Destroy(gameObject);
        }

        private bool TryHitWall(Vector2 start, Vector2 end)
        {
            // 检测从 start 到 end 的线段是否与墙体碰撞
            RaycastHit2D hit = Physics2D.Linecast(start, end, wallMask);
            if (hit.collider == null)
                return false;

            flying = false;
            transform.position = new Vector3(hit.point.x, hit.point.y, transform.position.z);
            animator.Play(HitWall, 0, 0f);
            Destroy(gameObject, wallEffectDuration);
            return true;
        }
    }
}