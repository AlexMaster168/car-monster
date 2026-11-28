using UnityEngine;

namespace CarMonster
{
    /// <summary>
    /// Самонаводящаяся ракета без Rigidbody: летит кинематически, каждый кадр проверяет путь сферой,
    /// при попадании или в конце дальности взрывается через <see cref="CarWeapon.Explode"/>.
    /// </summary>
    public class Rocket : MonoBehaviour
    {
        private const float Radius = 0.3f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private CarWeapon _owner;
        private TakedownSystem _ownerTakedown;
        private Rigidbody _ownerBody;
        private TakedownSystem _target;
        private GameBalanceSO.WeaponStats _stats;
        private float _multiplier;
        private LayerMask _mask;
        private Vector3 _velocity;
        private float _lifeLeft;
        private bool _done;

        public static Rocket Active { get; private set; }

        public static Rocket Launch(CarWeapon owner, Vector3 position, Vector3 direction, Vector3 inheritVelocity, TakedownSystem target,
            GameBalanceSO.WeaponStats stats, float multiplier, Material bodyMaterial, Material trailMaterial)
        {
            var go = new GameObject("Rocket");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.22f, 0.45f, 0.22f);
            if (bodyMaterial != null) body.GetComponent<Renderer>().sharedMaterial = bodyMaterial;
            body.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            trail.widthMultiplier = 0.35f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.sharedMaterial = trailMaterial;
            Color c = stats.tracerColor;
            trail.startColor = c;
            trail.endColor = new Color(0.4f, 0.4f, 0.4f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Rocket rocket = go.AddComponent<Rocket>();
            rocket._owner = owner;
            rocket._ownerTakedown = owner.Takedown;
            rocket._ownerBody = owner.Car.Body;
            rocket._target = target;
            rocket._stats = stats;
            rocket._multiplier = multiplier;
            rocket._mask = owner.Balance.weapons.hitMask;
            // Скорость машины по курсу ракеты + собственная: на 380 км/ч ракета всё равно обгоняет.
            float inherit = Mathf.Max(0f, Vector3.Dot(inheritVelocity, direction));
            rocket._velocity = direction * (inherit + stats.projectileSpeed);
            rocket._lifeLeft = stats.range / stats.projectileSpeed + 0.5f;
            Active = rocket;
            return rocket;
        }

        private void Update()
        {
            if (_done) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_target != null && _target.IsTargetable && _stats.homing > 0f)
            {
                Vector3 to = _target.Car.Body.worldCenterOfMass - transform.position;
                float speed = _velocity.magnitude;
                Vector3 dir = Vector3.RotateTowards(_velocity / speed, to.normalized, _stats.homing * Mathf.Deg2Rad * dt, 0f);
                _velocity = dir * speed;
            }

            Vector3 position = transform.position;
            float step = _velocity.magnitude * dt;
            Vector3 direction = _velocity.normalized;
            int count = Physics.SphereCastNonAlloc(position, Radius, direction, Hits, step, _mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool hit = false;
            Vector3 point = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = Hits[i];
                if (h.rigidbody != null && h.rigidbody == _ownerBody) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue; // старт внутри коллайдера
                if (h.distance < best)
                {
                    best = h.distance;
                    point = h.point;
                    hit = true;
                }
            }

            if (hit)
            {
                transform.position = point;
                Detonate(point);
                return;
            }

            transform.SetPositionAndRotation(position + direction * step, Quaternion.LookRotation(direction));
            _lifeLeft -= dt;
            if (_lifeLeft <= 0f) Detonate(transform.position);
        }

        private void Detonate(Vector3 point)
        {
            _done = true;
            CarWeapon.Explode(_owner, _ownerTakedown, point, _stats, _multiplier, _mask);
            // Корпус прячем сразу, хвост дотлевает.
            foreach (Renderer r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            if (TryGetComponent(out TrailRenderer trail)) trail.emitting = false;
            Destroy(gameObject, 0.5f);
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
        }
    }
}
