using Game.Combat;
using Game.Persistence;
using Game.Performance;
using Game.Pooling;
using Pathfinding;
using System;
using UnityEngine;

namespace Game.Enemies
{
    [DefaultExecutionOrder(-5)]
    [RequireComponent(typeof(Health), typeof(Rigidbody2D), typeof(AIPath))]
    public sealed class ArenaEnemy : MonoBehaviour
    {
        public enum EnemyKind { Melee, Ranged }
        private enum Phase { Ready, Windup, Strike, Dead }

        [SerializeField] private EnemyKind kind;
        [SerializeField] private Health player;
        [SerializeField] private LayerMask wallMask;
        [SerializeField] private Transform facing;
        [SerializeField] private Animator animator;
        [SerializeField] private Material litMaterial;
        [SerializeField] private float attackRange = 1.25f;
        [SerializeField] private float windup = 0.55f;      // 前摇
        [SerializeField] private float impactTime = 0.18f;  // 出手时机
        [SerializeField] private float attackGap = 0.45f;   // 攻击间隔
        [SerializeField] private int damage = 10;
        [SerializeField] private float HurtDuration = 0.10f;
        [SerializeField] private float HurtScaleBoost = 0.08f;
        [SerializeField] private float acquireRange = 10f;  // 追踪玩家的最大距离
        [SerializeField] private float loseRange = 13f;     
        [SerializeField] private AnimationClip deathClip;

        [Header("Ranged")]
        [SerializeField] private Transform muzzle;
        [SerializeField] private PlayerProjectile projectilePrefab;
        [SerializeField] private PrefabPool projectilePool;

        private Health health;
        private Rigidbody2D body;
        private AIPath agent;
        private CircleCollider2D playerCollider;
        private Vector3 normalScale;
        private float hurtUntil;
        private Phase phase;
        private float phaseUntil;
        private float nextAttackAt;
        private float hitAt;
        private bool hitPending;
        private bool trackingPlayer;
        private Vector2 attackDirection;
        private Vector2 shotDirection;
        private ArenaStressRun stressRun;
        private Seeker stressSeeker;
        private double stressRequestAt = -1d;
        private int sharedPathVersion;
        private int sharedRouteSlot;
        private Vector2 stressSpawnPosition;

        //对象池
        private PrefabPool ownerPool;
        private AutoRepathPolicy.Mode chaseRepathMode;//追踪玩家的寻路模式
        private Quaternion normalFacingRotation;
        private float returnAt;

        //动作
        private int idle;
        private int run;
        private int attackPre;
        private int attackDo;
        private int death;
        private int currentAnimation;

        private Vector2 PlayerHitPoint =>
            playerCollider.transform.TransformPoint(playerCollider.offset);

        public EnemyKind Kind => kind;
        internal bool StressChasing => trackingPlayer && phase == Phase.Ready && agent.canMove;
        internal bool StressAttacking => phase == Phase.Windup || phase == Phase.Strike;
        internal bool StressParticipated { get; private set; }

        public event Action<ArenaEnemy> Killed;

        private void Awake()
        {
            health = GetComponent<Health>();
            body = GetComponent<Rigidbody2D>();
            agent = GetComponent<AIPath>();
            agent.gravity = Vector3.zero;
            agent.updateRotation = false;

            chaseRepathMode = agent.autoRepath.mode;
            normalFacingRotation = facing.localRotation;
            animator.writeDefaultValuesOnDisable = true;

            normalScale = animator.transform.localScale;
            string prefix = kind == EnemyKind.Melee
                ? "Base Layer.jiangshi"
                : "Base Layer.outuzhe";

            idle = Animator.StringToHash(prefix + "_idle");
            run = Animator.StringToHash(prefix + "_run");
            attackPre = Animator.StringToHash(prefix + "_attack_pre");
            attackDo = Animator.StringToHash(prefix + "_attack_do");
            death = Animator.StringToHash(prefix + "_dead");

            // 保留原动画资源，由本脚本按原片段时间结算出手。
            animator.fireEvents = false;

            // 让敌人始终使用 lit 材质，避免被场景光照影响。
            foreach (SpriteRenderer sprite in facing.GetComponentsInChildren<SpriteRenderer>(true))
            {
                sprite.sharedMaterial = litMaterial;
                sprite.sortingLayerID = 0;
            }
        }

        public void Spawn(Health target, PrefabPool pool, ArenaStressRun stress = null)
        {
            player = target;
            ownerPool = pool;
            projectilePool = pool;

            // 先停住 AI，等本次的出生位置和目的地都设置好再求路。
            GetComponent<AIPath>().enabled = false;
            gameObject.SetActive(true);
            stressRun = stress;
            sharedPathVersion = -1;
            StressParticipated = false;
            ResetForSpawn();

            if (stressRun != null)
            {
                stressSpawnPosition = body.position;
                if (stressRun.UsesSharedPaths)
                {
                    sharedRouteSlot = stressRun.TakeRouteSlot();
                }
                else
                {
                    stressSeeker = GetComponent<Seeker>();
                    stressSeeker.pathCallback += OnStressPathCompleted;
                    agent.onSearchPath += OnStressPathRequested;
                }
            }
        }

        internal EnemySave CaptureSave()
        {
            Vector2 position = body.position;
            return new EnemySave
            {
                kind = (int)kind,
                health = health.CurrentHealth,
                position = new Vector3(position.x, position.y, transform.position.z),
                rotation = body.rotation,
                facingAngle = facing.eulerAngles.z,
                trackingPlayer = trackingPlayer
            };
        }

        internal void RestoreSave(EnemySave save)
        {
            // 载入后保留追踪状态，从普通待机重新判定下一次攻击。
            health.RestoreCurrentHealth(save.health);
            facing.rotation = Quaternion.Euler(0f, 0f, save.facingAngle);
            trackingPlayer = save.trackingPlayer;
        }

        private void Start()
        {
            if (ownerPool == null)
                ResetForSpawn();
        }

        // 重置敌人状态，准备出生。
        private void ResetForSpawn()
        {
            playerCollider = player.GetComponent<CircleCollider2D>();

            phase = Phase.Ready;
            phaseUntil = 0f;
            nextAttackAt = 0f;
            hitAt = 0f;
            hitPending = false;
            trackingPlayer = false;
            hurtUntil = 0f;
            returnAt = 0f;
            attackDirection = Vector2.zero;
            shotDirection = Vector2.zero;
            health.ResetForSpawn();

            Vector3 spawnPosition = transform.position;
            float spawnAngle = transform.eulerAngles.z;
            body.simulated = true;
            body.position = spawnPosition;
            body.rotation = spawnAngle;
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;

            facing.localRotation = normalFacingRotation;
            animator.transform.localScale = normalScale;
            currentAnimation = 0;
            Play(idle);
            animator.Update(0f);

            //出生先停住，等待玩家进入追踪范围
            agent.destination = Vector3.positiveInfinity;
            agent.canMove = false;
            agent.autoRepath.mode = AutoRepathPolicy.Mode.Never;
            agent.enabled = true;
        }

        private void ReturnAfterDeath()
        {
            PrefabPool pool = ownerPool;
            ownerPool = null;

            if (pool != null)
                pool.Return(this);
            else
                gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            if (stressSeeker != null)
            {
                CancelStressPath();
                stressSeeker.pathCallback -= OnStressPathCompleted;
                agent.onSearchPath -= OnStressPathRequested;
                stressSeeker = null;
            }
            stressRun = null;
        }

        private void FixedUpdate()
        {
            if (phase == Phase.Dead)
            {
                if (Time.time >= returnAt)
                    ReturnAfterDeath();

                return;
            }

            float now = Time.time;
            // 受伤闪烁结束后恢复原始缩放。
            if (hurtUntil > 0f)
            {
                float remaining = Mathf.Clamp01((hurtUntil - now) / HurtDuration);
                animator.transform.localScale = normalScale * (1f + HurtScaleBoost * remaining);

                if (remaining <= 0f)
                    hurtUntil = 0f;
            }

            if (player.IsDead)
            {
                if (trackingPlayer)
                    StopTracking();

                return;
            }

            if (stressRun != null && !StressParticipated &&
                (body.position - stressSpawnPosition).sqrMagnitude > 0.0025f)
                StressParticipated = true;

            Vector2 hitPoint = PlayerHitPoint;
            Vector2 toPlayer = hitPoint - body.position;

            
            if (!UpdateTracking(toPlayer.sqrMagnitude))
                return;     
            //若怪物不追踪则不执行后续逻辑

            if (phase == Phase.Windup)
            {
                if (now >= phaseUntil)
                    BeginStrike(now);
                return;
            }

            if (phase == Phase.Strike)
            {
                if (hitPending && now >= hitAt)
                {
                    hitPending = false;
                    ResolveAttack();
                }

                if (now >= phaseUntil)
                {
                    phase = Phase.Ready;
                    nextAttackAt = now + attackGap;
                }
                return;
            }

            //是否在攻击范围内且能看到玩家
            bool inRange = toPlayer.sqrMagnitude <= attackRange * attackRange
                && CanSee(hitPoint);

            if (!inRange)
            {
                //不能攻击则使用寻路代理追踪玩家
                ChasePlayer();
                return;
            }

            //在攻击范围内，停止移动，面向玩家，准备攻击
            StopMoving();
            Face(toPlayer);
            if (now < nextAttackAt)
            {
                Play(idle);
                return;
            }
            //攻击
            phase = Phase.Windup;
            StressParticipated = true;
            phaseUntil = now + windup;
            attackDirection = toPlayer.normalized;
            Play(attackPre, 1f / windup);
        }

        private void BeginStrike(float now)
        {
            if (kind == EnemyKind.Ranged)
            {
                Vector2 target = PlayerHitPoint;
                Face(target - body.position);
                shotDirection = (target - (Vector2)muzzle.position).normalized;
            }

            // 两个原版 attack_do 都是 1 秒，呕吐者原出弹点在 0.333 秒。
            phase = Phase.Strike;
            phaseUntil = now + 1f;
            hitAt = now + impactTime;
            hitPending = true;
            Play(attackDo);
        }

        // 近战攻击判定和远程发射
        private void ResolveAttack()
        {
            stressRun?.CountAttack(kind);
            if (kind == EnemyKind.Ranged)
            {
                float angle = Mathf.Atan2(shotDirection.y, shotDirection.x) * Mathf.Rad2Deg;
                Quaternion rotation = Quaternion.Euler(0f, 0f, angle);

                PlayerProjectile shot = projectilePool.RentInactive(
                    projectilePrefab, muzzle.position, rotation);

                shot.Launch(projectilePool, shotDirection, body.position, damage, CombatTeam.Enemy);
                return;
            }

            // 近战前摇锁方向，出手时再判距离、正面和墙体。
            Vector2 hitPoint = PlayerHitPoint;
            Vector2 offset = hitPoint - body.position;
            if (offset.sqrMagnitude > attackRange * attackRange ||          //如果敌人和玩家距离过远，取消攻击
                Vector2.Dot(attackDirection, offset.normalized) < 0.4f ||   //如果敌人背对玩家，取消攻击
                !CanSee(hitPoint))                                          //如果敌人和玩家之间有墙体阻挡，取消攻击
                return;

            IDamageable target = player;
            target.TryApplyDamage(new DamageInfo(damage, CombatTeam.Enemy, hitPoint));
        }

        private bool CanSee(Vector2 point) =>
            Physics2D.Linecast(body.position, point, wallMask).collider == null;//如果敌人和玩家之间没有墙体阻挡，返回 true

        // 使用寻路代理来追踪玩家
        private void ChasePlayer()
        {
            agent.destination = player.transform.position;
            if (stressRun != null && stressRun.UsesSharedPaths)
            {
                agent.canMove = true;
                int version = stressRun.SharedVersion;
                if (version > 0 && version != sharedPathVersion &&
                    (sharedPathVersion < 0 || stressRun.CanRefreshRoute(sharedRouteSlot)))
                {
                    // Translate the shared route into a path for the existing movement component.
                    ABPath path = stressRun.TraceSharedPath(body.position);
                    sharedPathVersion = version;
                    if (path != null)
                        agent.SetPath(path);
                }
            }
            else if (!agent.canMove)
            {
                agent.canMove = true;
                agent.autoRepath.mode = chaseRepathMode;
                agent.SearchPath();
            }

            Vector2 direction = agent.desiredVelocity;
            Face(direction);
            Play(direction.sqrMagnitude > 0.01f ? run : idle);
        }

        private void StopMoving()
        {
            if (!agent.canMove)
                return;

            agent.canMove = false;
            agent.autoRepath.mode = AutoRepathPolicy.Mode.Never;
            sharedPathVersion = -1;
            body.velocity = Vector2.zero;
        }

        private void Face(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f)
                facing.rotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        private void Play(int state, float speed = 1f)
        {
            if (currentAnimation == state)
                return;

            animator.speed = speed;
            animator.Play(state, 0, 0f);
            currentAnimation = state;
        }

        private void OnStressPathRequested()
        {
            CancelStressPath();
            stressRequestAt = Time.realtimeSinceStartupAsDouble;
            stressRun.PathRequested();
        }

        private void OnStressPathCompleted(Path path)
        {
            if (stressRequestAt < 0d)
                return;

            stressRun.PathFinished(Time.realtimeSinceStartupAsDouble - stressRequestAt, !path.error);
            stressRequestAt = -1d;
        }

        private void CancelStressPath()
        {
            if (stressRequestAt < 0d)
                return;

            stressRequestAt = -1d;
            stressRun.PathCanceled();
        }

        private void OnDamaged(DamageInfo _)
        {
            if (health.IsDead)
                return;

            // 只缩放美术根。Muzzle 是 Facing 下的另一个子节点。
            animator.transform.localScale = normalScale * (1f + HurtScaleBoost);
            hurtUntil = Time.time + HurtDuration;
        }

        private void OnDied(DamageInfo _)
        {
            phase = Phase.Dead;
            hitPending = false;
            body.velocity = Vector2.zero;
            CancelStressPath();
            agent.enabled = false;
            body.simulated = false;
            animator.transform.localScale = normalScale;
            Play(death);

            //将归还时间设置为死亡动画播放完毕后再加上一个小的缓冲时间，确保动画播放完整
            returnAt = Time.time + deathClip.length + 0.05f;
            Killed?.Invoke(this);
        }

        //更新追踪状态
        private bool UpdateTracking(float distanceSquared)
        {
            //如果敌人正在追踪玩家，则使用 loseRange，否则使用 acquireRange来决定追不追
            float range = trackingPlayer
                ? loseRange
                : acquireRange;
            if (stressRun != null)
                range = stressRun.TrackingRange;

            if (distanceSquared <= range * range)
            {
                trackingPlayer = true;
                return true;
            }

            if (trackingPlayer)
                StopTracking();

            return false;
        }

        private void StopTracking()
        {
            trackingPlayer = false;
            phase = Phase.Ready;
            hitPending = false;

            StopMoving();
            agent.destination = Vector3.positiveInfinity;
            CancelStressPath();
            agent.SetPath(null);
            Play(idle);
        }
    }
}
