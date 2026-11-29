using System;
using UnityEngine;

namespace CarMonster
{
    // Новые значения — только в конец (сериализуются числом).
    public enum PickupType
    {
        Repair,
        Nitro,
        Shield,
        Rage,
        Time
    }

    /// <summary>
    /// Подбираемый бонус над дорогой: крутится и покачивается, при проезде применяет эффект
    /// и через respawnTime появляется снова. Подбирают и игрок, и боты; часы (+время) — только игрок,
    /// бот проезжает их насквозь.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TrackPickup : MonoBehaviour
    {
        [SerializeField] private PickupType type;
        [SerializeField] private GameBalanceSO balance;
        [Tooltip("Модель, которая крутится и прячется после подбора.")]
        [SerializeField] private Transform visual;
        [Tooltip("Материал пузыря щита.")]
        [SerializeField] private Material shieldMaterial;

        /// <summary>pickup, машина — любой подбор (HUD, тесты).</summary>
        public static event Action<TrackPickup, ArcadeCarController> AnyCollected;

        public PickupType Type => type;
        public bool IsAvailable { get; private set; } = true;
        public int CollectCount { get; private set; }

        private Collider _trigger;
        private float _respawnAt;
        private Vector3 _visualHome;
        private float _phase;
        private float _popTimer;

        private void Awake()
        {
            _trigger = GetComponent<Collider>();
            _trigger.isTrigger = true;
            if (visual != null) _visualHome = visual.localPosition;
            _phase = UnityEngine.Random.value * 10f;
        }

        private void Update()
        {
            if (!IsAvailable && Time.time >= _respawnAt) SetAvailable(true);
            if (visual == null || !IsAvailable) return;

            visual.localPosition = _visualHome + Vector3.up * (Mathf.Sin(Time.time * 2.4f + _phase) * 0.25f);
            visual.Rotate(0f, 120f * Time.deltaTime, 0f, Space.Self);
            if (_popTimer > 0f)
            {
                _popTimer -= Time.deltaTime;
                visual.localScale = Vector3.one * Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(_popTimer / 0.3f));
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsAvailable) return;
            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || !rb.TryGetComponent(out ArcadeCarController car)) return;
            TryCollect(car);
        }

        /// <summary>Применить бонус к машине. false — машина не может его взять (разбита, бот у часов).</summary>
        public bool TryCollect(ArcadeCarController car)
        {
            if (!IsAvailable || car == null || balance == null) return false;
            var td = car.GetComponent<TakedownSystem>();
            if (td != null && (td.IsWrecked || td.IsReassembling)) return false;

            TimeAttackManager manager = TimeAttackManager.Instance;
            bool isPlayer = manager != null && manager.Player == car;
            GameBalanceSO.PickupTuning p = balance.pickups;

            switch (type)
            {
                case PickupType.Repair:
                    if (td == null) return false;
                    td.Heal(td.MaxHealth * p.repairFraction);
                    break;
                case PickupType.Nitro:
                    var nitro = car.GetComponent<NitroSystem>();
                    if (nitro == null) return false;
                    nitro.AddCharge(car.Data.nitroCapacityPerBar * p.nitroBars, NitroGainSource.Pickup);
                    break;
                case PickupType.Shield:
                    if (td == null) return false;
                    td.ActivateShield(p.shieldDuration, shieldMaterial);
                    break;
                case PickupType.Rage:
                    var weapon = car.GetComponent<CarWeapon>();
                    if (weapon == null || !weapon.enabled) return false;
                    weapon.ActivateRage(p.rageDuration);
                    break;
                case PickupType.Time:
                    if (!isPlayer) return false;
                    manager.AddTime(p.timeBonus, TimeBonusReason.Pickup);
                    break;
            }

            CollectCount++;
            SetAvailable(false);
            _respawnAt = Time.time + p.respawnTime;
            if (isPlayer && WeaponSounds.Pickup != null)
                AudioSource.PlayClipAtPoint(WeaponSounds.Pickup, transform.position, balance.audio.weaponVolume);
            AnyCollected?.Invoke(this, car);
            return true;
        }

        private void SetAvailable(bool value)
        {
            IsAvailable = value;
            if (_trigger != null) _trigger.enabled = value;
            if (visual != null)
            {
                visual.gameObject.SetActive(value);
                if (value)
                {
                    visual.localScale = Vector3.zero;
                    _popTimer = 0.3f;
                }
            }
        }

        public static string DisplayName(PickupType type) => type switch
        {
            PickupType.Repair => "РЕМОНТ",
            PickupType.Nitro => "НИТРО",
            PickupType.Shield => "ЩИТ",
            PickupType.Rage => "ЯРОСТЬ",
            _ => "+ВРЕМЯ"
        };

        public static Color ColorOf(PickupType type) => type switch
        {
            PickupType.Repair => new Color(0.2f, 1f, 0.35f),
            PickupType.Nitro => new Color(0.15f, 0.55f, 1f),
            PickupType.Shield => new Color(0.3f, 0.95f, 1f),
            PickupType.Rage => new Color(1f, 0.15f, 0.1f),
            _ => new Color(1f, 0.85f, 0.15f)
        };

#if UNITY_EDITOR
        public void EditorSetup(PickupType pickupType, GameBalanceSO balanceAsset, Transform model, Material bubble)
        {
            type = pickupType;
            balance = balanceAsset;
            visual = model;
            shieldMaterial = bubble;
        }
#endif
    }
}
