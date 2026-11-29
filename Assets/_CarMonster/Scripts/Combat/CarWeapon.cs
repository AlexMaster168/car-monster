using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarMonster
{
    /// <summary>
    /// Огнестрел на крыше. Тип и множитель урона берутся из CarDataSO, характеристики — из
    /// GameBalanceSO.weapons. Автонаводка выбирает ближайшую к курсу машину в конусе перед капотом,
    /// турель доворачивается к ней. Вместо патронов — перегрев. Урон идёт через TakedownSystem.ReceiveHit,
    /// так что выбитые из пушки машины считаются тейкдаунами и собираются сами, как после тарана.
    /// </summary>
    [RequireComponent(typeof(ArcadeCarController))]
    public class CarWeapon : MonoBehaviour
    {
        [SerializeField] private GameBalanceSO balance;
        [Tooltip("Турель, поворачивается по рысканию к цели.")]
        [SerializeField] private Transform turret;
        [Tooltip("Точка вылета пуль.")]
        [SerializeField] private Transform muzzle;
        [Tooltip("Блок стволов минигана (крутится при стрельбе).")]
        [SerializeField] private Transform spinner;
        [SerializeField] private ParticleSystem muzzleFlash;
        [Tooltip("World-space система: переносится в точку попадания.")]
        [SerializeField] private ParticleSystem impactFx;
        [Tooltip("World-space система взрывов ракет.")]
        [SerializeField] private ParticleSystem explosionFx;
        [SerializeField] private Material tracerMaterial;
        [SerializeField] private Material rocketMaterial;
        [SerializeField] private AudioSource audioSource;

        /// <summary>Любой выстрел (для HUD/тестов).</summary>
        public static event Action<CarWeapon> AnyShot;

        public ArcadeCarController Car { get; private set; }
        public TakedownSystem Takedown { get; private set; }
        public WeaponType Type => Car != null && Car.Data != null ? Car.Data.weapon : WeaponType.None;
        public GameBalanceSO.WeaponStats Stats { get; private set; }
        public GameBalanceSO Balance => balance;
        public float Heat01 { get; private set; }
        public bool Overheated { get; private set; }
        public float Spin01 { get; private set; }
        public TakedownSystem Target { get; private set; }
        public bool HasTarget => Target != null && Target.IsTargetable;
        public int ShotsFired { get; private set; }
        public bool IsPlayer => CompareTag("Player");
        public Transform Muzzle => muzzle;

        /// <summary>Маска попаданий без невидимых бортиков трассы.</summary>
        public int HitMask => balance.weapons.hitMask & ~TrackBoundary.LayerMaskBit;

        /// <summary>Итоговый множитель урона: машина × (бот/игрок).</summary>
        public float DamageMultiplier =>
            (Car.Data != null ? Car.Data.weaponDamageMultiplier : 1f) * (IsPlayer ? 1f : balance.weapons.botDamageMultiplier) *
            (IsRaging ? balance.pickups.rageDamageMultiplier : 1f);

        private float _rageUntil;

        /// <summary>Ярость (бонус с трассы): двойной урон и без перегрева.</summary>
        public bool IsRaging => Time.time < _rageUntil;
        public float RageTimeLeft => Mathf.Max(0f, _rageUntil - Time.time);

        public void ActivateRage(float seconds)
        {
            _rageUntil = Mathf.Max(_rageUntil, Time.time + seconds);
            Heat01 = 0f;
            Overheated = false;
        }

        /// <summary>Принудительный огонь (тесты, скрипты). Складывается с вводом.</summary>
        public bool ForceFire { get; set; }

        private float _cooldown;
        private float _lastShotTime = -10f;
        private float _retargetAt;
        private float _turretYaw;
        private Tracer[] _tracers;
        private int _nextTracer;
        private static readonly RaycastHit[] HitBuffer = new RaycastHit[24];
        private static readonly Collider[] OverlapBuffer = new Collider[64];
        private static readonly HashSet<Rigidbody> Touched = new HashSet<Rigidbody>();

        private struct Tracer
        {
            public LineRenderer line;
            public float endTime, duration;
            public Color color;
        }

        private void Awake()
        {
            Car = GetComponent<ArcadeCarController>();
            Takedown = GetComponent<TakedownSystem>();
            if (balance == null)
            {
                enabled = false;
                return;
            }
            Stats = balance.weapons.Get(Type);
            if (Stats == null)
            {
                enabled = false;
                return;
            }
            if (muzzle == null) muzzle = transform;
            BuildTracers(Stats.projectile ? 2 : (Stats.pellets > 1 ? Stats.pellets * 2 : 10));
        }

        private void BuildTracers(int count)
        {
            _tracers = new Tracer[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"Tracer_{i}");
                go.transform.SetParent(transform, false);
                LineRenderer line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.sharedMaterial = tracerMaterial;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.numCapVertices = 2;
                line.enabled = false;
                _tracers[i] = new Tracer { line = line };
            }
        }

        private bool CanOperate =>
            Car.ControlEnabled && !Car.IsFrozen && (Takedown == null || (!Takedown.IsWrecked && !Takedown.IsReassembling));

        private void Update()
        {
            float dt = Time.deltaTime;
            GameBalanceSO.WeaponTuning w = balance.weapons;
            UpdateTracers();

            if (Time.time - _lastShotTime > w.coolDelay) Heat01 = Mathf.Max(0f, Heat01 - w.coolRate * dt);
            if (Overheated && Heat01 <= w.overheatRecover) Overheated = false;

            bool operate = CanOperate;
            if (Target != null && !Target.IsTargetable) Target = null;
            if (Time.time >= _retargetAt)
            {
                _retargetAt = Time.time + 0.1f;
                Target = operate ? FindTarget() : null;
            }
            AimTurret(dt, w);

            CarInputSource input = Car.InputSource;
            bool trigger = operate && (ForceFire || (input != null && input.Fire));

            if (Stats.spinUp > 0f)
            {
                Spin01 = Mathf.MoveTowards(Spin01, trigger && !Overheated ? 1f : 0f, dt / Stats.spinUp);
                if (spinner != null) spinner.Rotate(0f, 0f, Spin01 * 1800f * dt, Space.Self);
            }

            _cooldown -= dt;
            if (_cooldown < -Stats.fireInterval) _cooldown = 0f;
            if (!trigger || Overheated || (Stats.spinUp > 0f && Spin01 < 0.999f)) return;

            int guard = 0;
            while (_cooldown <= 0f && !Overheated && guard++ < 4)
            {
                Shoot();
                _cooldown += Stats.fireInterval;
            }
        }

        // ---------- Наведение ----------

        private TakedownSystem FindTarget()
        {
            float cone = balance.weapons.aimConeAngle;
            Vector3 origin = muzzle.position;
            Vector3 forward = transform.forward;
            TakedownSystem best = null;
            float bestScore = float.MaxValue;

            IReadOnlyList<TakedownSystem> all = TakedownSystem.All;
            for (int i = 0; i < all.Count; i++)
            {
                TakedownSystem td = all[i];
                if (td == null || td == Takedown || !td.IsTargetable) continue;
                Vector3 to = AimPoint(td) - origin;
                float distance = to.magnitude;
                if (distance < 1f || distance > Stats.range) continue;
                float angle = Vector3.Angle(forward, to);
                if (angle > cone) continue;
                if (!HasLineOfSight(origin, to / distance, distance, td)) continue;

                float score = angle / cone + distance / Stats.range * 0.6f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = td;
                }
            }
            return best;
        }

        private bool HasLineOfSight(Vector3 origin, Vector3 direction, float distance, TakedownSystem target)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, HitBuffer, distance, HitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody rb = HitBuffer[i].rigidbody;
                if (rb == Car.Body || rb == target.Car.Body) continue;
                if (rb != null && !rb.isKinematic) continue; // обломки и реквизит не закрывают цель
                return false;
            }
            return true;
        }

        private static Vector3 AimPoint(TakedownSystem td) => td.Car.Body.worldCenterOfMass + Vector3.up * 0.35f;

        private void AimTurret(float dt, GameBalanceSO.WeaponTuning w)
        {
            if (turret == null) return;
            float desired = 0f;
            if (HasTarget)
            {
                Vector3 local = transform.InverseTransformPoint(AimPoint(Target));
                desired = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -w.aimConeAngle * 1.5f, w.aimConeAngle * 1.5f);
            }
            _turretYaw = Mathf.MoveTowardsAngle(_turretYaw, desired, w.turretTurnSpeed * dt);
            turret.localRotation = Quaternion.Euler(0f, _turretYaw, 0f);
        }

        private Vector3 AimDirection()
        {
            Vector3 origin = muzzle.position;
            if (HasTarget) return (AimPoint(Target) - origin).normalized;
            // Без цели — по курсу машины, чуть вниз, чтобы попадать в машины, а не в небо.
            return (transform.forward - transform.up * 0.01f).normalized;
        }

        // ---------- Выстрел ----------

        private void Shoot()
        {
            ShotsFired++;
            _lastShotTime = Time.time;
            if (!IsRaging) Heat01 += Stats.heatPerShot;
            if (Heat01 >= 1f)
            {
                Heat01 = 1f;
                Overheated = true;
                PlaySound(WeaponSounds.Overheat, 0.8f);
            }

            Vector3 origin = muzzle.position;
            Vector3 aim = AimDirection();
            float multiplier = DamageMultiplier;

            if (Stats.projectile)
            {
                Vector3 direction = Spread(aim, Stats.spread);
                Rocket.Launch(this, origin, direction, Car.Body.GetVelocity(), Target, Stats, multiplier, rocketMaterial, tracerMaterial);
            }
            else
            {
                for (int i = 0; i < Mathf.Max(1, Stats.pellets); i++)
                    FireHitscan(origin, Spread(aim, Stats.spread), multiplier);
            }

            if (muzzleFlash != null) muzzleFlash.Emit(Stats.pellets > 1 ? 14 : 6);
            PlaySound(WeaponSounds.Shot(Type), 1f);
            AnyShot?.Invoke(this);
        }

        private static Vector3 Spread(Vector3 direction, float degrees)
        {
            if (degrees <= 0f) return direction;
            Vector2 r = UnityEngine.Random.insideUnitCircle * degrees;
            Quaternion q = Quaternion.LookRotation(direction);
            return q * Quaternion.Euler(r.y, r.x, 0f) * Vector3.forward;
        }

        private void FireHitscan(Vector3 origin, Vector3 direction, float multiplier)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, HitBuffer, Stats.range, HitMask, QueryTriggerInteraction.Ignore);
            SortByDistance(HitBuffer, count);

            Vector3 end = origin + direction * Stats.range;
            Touched.Clear();
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = HitBuffer[i];
                Rigidbody rb = hit.rigidbody;
                if (rb != null && rb == Car.Body) continue;
                // У машины много коллайдеров (кузов, двери, бамперы) — одна пуля бьёт машину один раз.
                if (rb != null && !Touched.Add(rb)) continue;

                float falloff = Falloff(hit.distance);
                if (rb != null && rb.TryGetComponent(out TakedownSystem td))
                {
                    if (td.IsTargetable)
                    {
                        td.ReceiveHit(Takedown, Stats.damage * multiplier * falloff, hit.point, direction, Stats.heavy);
                        if (!rb.isKinematic)
                            rb.AddForce(direction * Stats.knockback * falloff, ForceMode.VelocityChange);
                    }
                    if (Stats.pierce) continue;
                    end = hit.point;
                    break;
                }

                if (rb != null && rb.TryGetComponent(out DestructibleProp prop))
                    prop.Knock((direction + Vector3.up * 0.4f) * (2f + Stats.knockback * 3f));
                else if (rb != null && !rb.isKinematic)
                    rb.AddForceAtPosition(direction * (1f + Stats.knockback * 5f), hit.point, ForceMode.VelocityChange);

                EmitImpact(hit.point, hit.normal, Stats.pellets > 1 ? 2 : 4);
                end = hit.point;
                break;
            }

            SpawnTracer(origin, end, Stats.tracerColor, Stats.tracerWidth, Stats.tracerTime);
        }

        private float Falloff(float distance)
        {
            float start = Stats.range * Stats.falloffStart;
            if (distance <= start) return 1f;
            return Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(start, Stats.range, distance));
        }

        private static void SortByDistance(RaycastHit[] hits, int count)
        {
            for (int i = 1; i < count; i++)
            {
                RaycastHit key = hits[i];
                int j = i - 1;
                while (j >= 0 && hits[j].distance > key.distance)
                {
                    hits[j + 1] = hits[j];
                    j--;
                }
                hits[j + 1] = key;
            }
        }

        // ---------- Взрыв (вызывает Rocket) ----------

        /// <summary>Урон по площади с падением к краю, отбрасывание машин, обломков и реквизита.</summary>
        public static void Explode(CarWeapon owner, TakedownSystem ownerTakedown, Vector3 point, GameBalanceSO.WeaponStats stats,
            float multiplier, LayerMask mask)
        {
            if (owner != null)
            {
                owner.EmitExplosion(point);
                owner.PlaySoundAt(WeaponSounds.Explosion, point, 1f);
            }

            Touched.Clear();
            int count = Physics.OverlapSphereNonAlloc(point, stats.splashRadius, OverlapBuffer, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody rb = OverlapBuffer[i].attachedRigidbody;
                if (rb == null || !Touched.Add(rb)) continue;
                if (ownerTakedown != null && rb == ownerTakedown.Car.Body) continue;

                Vector3 center = rb.worldCenterOfMass;
                Vector3 offset = center - point;
                float distance = Mathf.Max(0f, offset.magnitude - 1.2f);
                float falloff = Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(distance / stats.splashRadius));
                Vector3 flat = Vector3.ProjectOnPlane(offset, Vector3.up);
                Vector3 push = (flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.forward) + Vector3.up * 0.9f;

                if (rb.TryGetComponent(out TakedownSystem td))
                {
                    if (td.IsTargetable)
                        td.ReceiveHit(ownerTakedown, stats.damage * multiplier * falloff, point, push.normalized, stats.heavy);
                    if (!rb.isKinematic)
                        rb.AddForce(push.normalized * stats.knockback * falloff, ForceMode.VelocityChange);
                }
                else if (rb.TryGetComponent(out DestructibleProp prop))
                {
                    prop.Knock(push.normalized * (8f * falloff));
                }
                else if (!rb.isKinematic)
                {
                    rb.AddForce(push.normalized * (6f * falloff), ForceMode.VelocityChange);
                }
            }
        }

        // ---------- FX ----------

        private void SpawnTracer(Vector3 from, Vector3 to, Color color, float width, float duration)
        {
            if (_tracers == null || _tracers.Length == 0 || tracerMaterial == null) return;
            ref Tracer t = ref _tracers[_nextTracer];
            _nextTracer = (_nextTracer + 1) % _tracers.Length;
            t.line.SetPosition(0, from);
            t.line.SetPosition(1, to);
            t.line.widthMultiplier = width;
            t.line.startColor = color;
            t.line.endColor = color;
            t.line.enabled = true;
            t.color = color;
            t.duration = Mathf.Max(0.01f, duration);
            t.endTime = Time.time + t.duration;
        }

        private void UpdateTracers()
        {
            if (_tracers == null) return;
            for (int i = 0; i < _tracers.Length; i++)
            {
                ref Tracer t = ref _tracers[i];
                if (!t.line.enabled) continue;
                float left = t.endTime - Time.time;
                if (left <= 0f)
                {
                    t.line.enabled = false;
                    continue;
                }
                Color c = t.color;
                c.a = Mathf.Clamp01(left / t.duration);
                t.line.startColor = c;
                c.a *= 0.3f;
                t.line.endColor = c;
            }
        }

        private void EmitImpact(Vector3 point, Vector3 normal, int count)
        {
            if (impactFx == null) return;
            Transform t = impactFx.transform;
            t.position = point;
            if (normal.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(normal);
            impactFx.Emit(count);
        }

        public void EmitExplosion(Vector3 point)
        {
            if (explosionFx == null) return;
            explosionFx.transform.position = point;
            explosionFx.Emit(60);
            EmitImpact(point, Vector3.up, 20);
        }

        private float Volume => balance.audio != null ? (IsPlayer ? balance.audio.weaponVolume : balance.audio.botWeaponVolume) : 0.6f;

        private void PlaySound(AudioClip clip, float volume)
        {
            if (audioSource == null || clip == null) return;
            audioSource.pitch = UnityEngine.Random.Range(0.93f, 1.07f);
            audioSource.PlayOneShot(clip, volume * Volume);
        }

        private void PlaySoundAt(AudioClip clip, Vector3 point, float volume)
        {
            if (clip == null) return;
            AudioSource.PlayClipAtPoint(clip, point, volume * Volume);
        }

#if UNITY_EDITOR
        public void EditorSetup(GameBalanceSO balanceAsset, Transform turretPivot, Transform muzzlePoint, Transform barrelSpinner,
            ParticleSystem flash, ParticleSystem impact, ParticleSystem explosion, Material tracer, Material rocket, AudioSource source)
        {
            balance = balanceAsset;
            turret = turretPivot;
            muzzle = muzzlePoint;
            spinner = barrelSpinner;
            muzzleFlash = flash;
            impactFx = impact;
            explosionFx = explosion;
            tracerMaterial = tracer;
            rocketMaterial = rocket;
            audioSource = source;
        }
#endif
    }
}
