using Game.Pooling;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Combat
{
    public sealed class PlayerProjectile : MonoBehaviour
    {
        // 让敌人的 Animator 通过编辑面板也能使用同样的状态机
        [SerializeField] private string flyState = "Base Layer.fly";
        [SerializeField] private string wallHitState = "Base Layer.hit_collider";
        [SerializeField] private string targetHitState = "Base Layer.hit";

        private int flyHash;
        private int wallHitHash;
        private int targetHitHash;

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
            flyHash = Animator.StringToHash(flyState);
            wallHitHash = Animator.StringToHash(wallHitState);
            targetHitHash = Animator.StringToHash(targetHitState);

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
            animator.Play(flyHash, 0, 0f);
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

            int hitlayer = 1 << hit.collider.gameObject.layer; 
            bool isWall = (wallMask.value & hitlayer) != 0;
            animator.Play(isWall ? wallHitHash : targetHitHash, 0, 0f);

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