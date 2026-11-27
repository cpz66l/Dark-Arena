using Game.Pooling;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Combat
{
    public sealed class PlayerProjectile : MonoBehaviour
    {
        private static readonly int Fly = Animator.StringToHash("Base Layer.fly");
        private static readonly int HitWall = Animator.StringToHash("Base Layer.hit_collider");
        private static readonly int HitTarget = Animator.StringToHash("Base Layer.hit");

        [SerializeField] private LayerMask wallMask;
        [SerializeField] private LayerMask targetMask;
        [SerializeField] private float speed = 16f;
        [SerializeField] private float flightLifetime = 1.25f;

        [FormerlySerializedAs("wallEffectDuration")]
        [SerializeField] private float impactDuration = 2.05f;

        private Animator animator;
        private ParticleSystem[] particles;
        private PrefabPool pool;
        private Vector2 direction;
        private int damage;
        private CombatTeam sourceTeam;
        private float flightLeft;
        private float impactLeft;
        private bool flying;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            particles = GetComponentsInChildren<ParticleSystem>(true);
        }

        public void Launch(PrefabPool owner, Vector2 shotDirection, Vector2 shooterPosition,
            int shotDamage, CombatTeam shotTeam)
        {
            pool = owner;// 记录归还池，方便飞行结束后归还。
            direction = shotDirection.normalized;
            damage = shotDamage;
            sourceTeam = shotTeam;
            flightLeft = flightLifetime;
            impactLeft = 0f;
            flying = true;

            gameObject.SetActive(true);
            animator.Play(Fly, 0, 0f);
            animator.Update(0f);

            // 枪口可能越过近处的墙或目标，因此也要扫这一段。
            TryResolveHit(shooterPosition, transform.position);
        }

        private void FixedUpdate()
        {
            if (!flying)
                return;

            Vector3 current = transform.position;
            float step = Mathf.Min(Time.fixedDeltaTime, flightLeft);
            Vector2 next = (Vector2)current + direction * (speed * step);

            if (TryResolveHit(current, next))
                return;

            transform.position = new Vector3(next.x, next.y, current.z);
            flightLeft -= step;
            if (flightLeft <= 0f)
                pool.Return(this);
        }

        private void Update()
        {
            if (flying || pool == null)
                return;

            impactLeft -= Time.deltaTime;
            if (impactLeft <= 0f)
                pool.Return(this);
        }

        private bool TryResolveHit(Vector2 start, Vector2 end)
        {
            RaycastHit2D hit = Physics2D.Linecast(
                start, end, wallMask.value | targetMask.value);

            if (hit.collider == null)
                return false;

            // 在扣血通知之前结束飞行，同一枚弹只结算这一次命中。
            flying = false;
            impactLeft = impactDuration;
            transform.position = new Vector3(hit.point.x, hit.point.y, transform.position.z);

            bool isWall = wallMask.value == hit.collider.gameObject.layer;
            animator.Play(isWall ? HitWall : HitTarget, 0, 0f);

            if (!isWall)
            {
                //处理伤害逻辑，尝试获取 IDamageable 接口并应用伤害
                var target = hit.collider.GetComponentInParent<IDamageable>();
                target?.TryApplyDamage(new DamageInfo(damage, sourceTeam, hit.point));
            }

            return true;
        }

        private void OnDisable()
        {
            flying = false;
            pool = null;
            // 停止所有粒子系统，避免残留效果。
            foreach (ParticleSystem particle in particles)
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}