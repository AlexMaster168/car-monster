using System;
using UnityEngine;

namespace CarMonster
{
    /// <summary>
    /// Глобальный баланс заезда: нитро, бой, таймер, ИИ, камера. Один ассет на игру.
    /// Пер-машинные параметры лежат в <see cref="CarDataSO"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "GameBalance", menuName = "Car Monster/Game Balance", order = 1)]
    public class GameBalanceSO : ScriptableObject
    {
        [Serializable]
        public class NitroTuning
        {
            [Tooltip("Сколько длится один уровень буста, сек.")]
            public float boostDurationPerBar = 1.8f;
            public float boostAccelMultiplier = 1.8f;
            public float boostSpeedBonusKmh = 55f;

            [Header("Perfect Injection")]
            [Tooltip("Зелёная зона шкалы впрыска (доля от длительности текущего буста).")]
            [Range(0f, 1f)] public float greenZoneStart = 0.62f;
            [Range(0f, 1f)] public float greenZoneEnd = 0.84f;
            public float perfectAccelMultiplier = 2.5f;
            public float perfectSpeedBonusKmh = 85f;
            [Tooltip("Мгновенный рывок при идеальном впрыске, м/с.")]
            public float perfectImpulse = 7f;
            [Tooltip("Бонус к множителю за каждый идеальный впрыск подряд (макс. 3 в цепочке).")]
            public float perfectChainBonus = 0.15f;

            [Header("Charge sources (единицы заряда)")]
            public float chargePerDriftSecond = 22f;
            public float chargePerAirSecond = 30f;
            [Tooltip("Минимальное время в воздухе, чтобы засчитать прыжок.")]
            public float minAirtime = 0.45f;
            public float nearMissCharge = 18f;
            public float nearMissRadius = 4.2f;
            public float nearMissMinRelativeSpeedKmh = 50f;
            public float nearMissCooldown = 1.2f;
            [Tooltip("Слои, где искать соперников для пролётов впритирку.")]
            public LayerMask racerMask = ~0;
        }

        [Serializable]
        public class CombatTuning
        {
            [Tooltip("Минимальная скорость сближения для регистрации удара, км/ч.")]
            public float minImpactSpeedKmh = 18f;
            [Tooltip("Скорость сближения, при которой удар считается «боевым» даже без нитро, км/ч.")]
            public float highSpeedImpactKmh = 85f;
            [Tooltip("Урон за 1 км/ч скорости сближения.")]
            public float damagePerKmh = 0.9f;
            [Tooltip("Влияние соотношения масс (0 = игнорировать массу).")]
            [Range(0f, 1.5f)] public float massInfluence = 0.7f;
            [Tooltip("Множитель урона, если удар «слабый» (ни нитро, ни высокой скорости).")]
            [Range(0f, 1f)] public float weakHitMultiplier = 0.12f;
            public float nitroDamageMultiplier = 1.8f;
            public float perfectNitroDamageMultiplier = 2.3f;
            [Tooltip("Бонус за удар в борт (T-bone).")]
            public float sideHitMultiplier = 1.5f;
            [Tooltip("Минимальная «фронтальность» атакующего (dot forward→цель), чтобы удар считался его атакой.")]
            [Range(-1f, 1f)] public float minAttackFrontness = 0.2f;
            [Tooltip("При ударе сильнее этого значения отрывается одна деталь.")]
            public float partDetachDamage = 25f;
            public float partEjectSpeed = 9f;
            public float knockoutLaunchSpeed = 8f;

            [Header("Takedown reward & feel")]
            public float takedownTimeBonus = 5f;
            public float takedownNitroReward = 100f;
            public float hitstopFreezeDuration = 0.06f;
            [Tooltip("Длительность слоу-мо (реального времени).")]
            public float slowMoDuration = 0.8f;
            [Range(0.02f, 1f)] public float slowMoTimeScale = 0.2f;
            public float respawnInvulnerability = 2f;

            [Header("Wall crash (самоуничтожение об стены)")]
            [Tooltip("Удар в стену/отбойник с нормальной составляющей скорости выше этой — урон себе, км/ч.")]
            public float wallCrashMinKmh = 100f;
            [Tooltip("Урон себе за 1 км/ч нормальной скорости удара.")]
            public float wallDamagePerKmh = 1f;

            [Header("Self-reassembly (самосборка)")]
            [Tooltip("Время полёта корпуса к точке сборки, сек.")]
            public float reassembleMoveTime = 0.6f;
            [Tooltip("Время полёта одной детали обратно, сек.")]
            public float reassemblePartTime = 0.45f;
            [Tooltip("Задержка между стартами деталей, сек.")]
            public float reassembleStagger = 0.07f;
            public float reassembleHoverHeight = 0.6f;
            [Tooltip("С какой скоростью собранная машина продолжает гонку, км/ч.")]
            public float reassembleLaunchKmh = 90f;
            public Color charredColor = new Color(0.07f, 0.06f, 0.06f);
        }

        [Serializable]
        public class TimeAttackTuning
        {
            public float startTime = 45f;
            public float checkpointTimeBonus = 7f;
            public int laps = 3;
            public float countdownDuration = 3f;
            public float respawnDelay = 3f;
            [Tooltip("Насколько вперёд по трассе от места аварии собирается машина, м.")]
            public float respawnAheadOffset = 6f;
            public float respawnClearRadius = 2.8f;
            [Tooltip("Ниже этой высоты машина считается упавшей с трассы.")]
            public float killY = -30f;
            [Tooltip("Дальше от края дороги — «вылет с трассы», м.")]
            public float offTrackDistance = 12f;
            [Tooltip("Сколько можно быть вне трассы до авто-возврата, сек.")]
            public float offTrackTime = 2.5f;
        }

        [Serializable]
        public class AITuning
        {
            public float lookaheadBase = 8f;
            public float lookaheadPerMs = 0.35f;
            [Tooltip("Угол к цели, при котором руль в упоре, град.")]
            public float steerAngleFull = 28f;
            public float cornerSpeedKmh = 140f;
            [Tooltip("Угол поворота трассы впереди, при котором ИИ сбрасывает до cornerSpeed, град.")]
            public float hardCornerAngle = 70f;
            public float driftCornerAngle = 40f;
            public float straightAngle = 8f;
            public float avoidRayLength = 10f;
            public float avoidRayPerMs = 0.8f;
            public float avoidStrength = 1.1f;
            public LayerMask obstacleMask = ~0;
            public float attackRange = 35f;
            public float nitroCooldown = 2.5f;
            public float stuckTime = 2f;
            public float reverseTime = 1.2f;
        }

        [Serializable]
        public class CameraTuning
        {
            public float baseFov = 60f;
            public float maxSpeedFov = 78f;
            public float nitroFovBonus = 8f;
            public float perfectFovBonus = 6f;
            public float fovLerpSpeed = 5f;
            public float shakePerDamage = 0.03f;
            public float maxShake = 1.6f;
            public float landingShakePerSecondAir = 0.35f;
            public float takedownShake = 1.2f;
            [Tooltip("Сколько держать фокус на разбитой машине после слоу-мо, сек реального времени.")]
            public float takedownFocusHold = 0.35f;
        }

        [Serializable]
        public class AudioTuning
        {
            [Range(0f, 1f)] public float musicVolume = 0.55f;
            [Range(0f, 1f)] public float engineVolume = 0.6f;
            [Range(0f, 1f)] public float botEngineVolume = 0.45f;
            [Range(0f, 1f)] public float weaponVolume = 0.7f;
            [Range(0f, 1f)] public float botWeaponVolume = 0.4f;
            [Tooltip("Питч музыки во время слоу-мо.")]
            [Range(0.3f, 1f)] public float slowMoMusicPitch = 0.72f;
            public float slowMoMusicCutoff = 900f;
            public float musicFadeSpeed = 1.5f;
        }

        [Serializable]
        public class EconomyTuning
        {
            public int startingCredits = 20000;
            public int creditsPerCheckpoint = 500;
            public int creditsPerTakedown = 3000;
            public int finishBonus = 8000;
            public int creditsPerSecondLeft = 100;
            public int consolationCredits = 1000;
            [Tooltip("Кнопка «+бабки» в гараже (отключи перед релизом).")]
            public bool showMoneyCheat = true;
            public int moneyCheatAmount = 1000000;
        }

        /// <summary>Характеристики одного типа оружия.</summary>
        [Serializable]
        public class WeaponStats
        {
            public string displayName = "Gun";
            [Tooltip("Пауза между выстрелами, сек.")]
            public float fireInterval = 0.08f;
            [Tooltip("Урон одной пули/дробины/ракеты (до брони).")]
            public float damage = 4f;
            [Tooltip("Дробин за выстрел (1 = одиночная пуля).")]
            public int pellets = 1;
            [Tooltip("Разброс, град.")]
            public float spread = 0.8f;
            public float range = 110f;
            [Tooltip("Урон падает до 40% к концу дальности, начиная с этой доли.")]
            [Range(0f, 1f)] public float falloffStart = 0.6f;
            [Tooltip("Нагрев за выстрел (1 = перегрев).")]
            public float heatPerShot = 0.035f;
            [Tooltip("Отбрасывание цели за попадание, м/с.")]
            public float knockback = 0.15f;
            [Tooltip("Попадание может отстрелить деталь.")]
            public bool heavy;
            [Tooltip("Пробивает машины насквозь (рейлган).")]
            public bool pierce;
            [Tooltip("Раскрутка стволов перед стрельбой, сек (миниган).")]
            public float spinUp;
            [Header("Projectile (ракеты)")]
            public bool projectile;
            [Tooltip("Скорость снаряда относительно машины, м/с.")]
            public float projectileSpeed = 95f;
            public float splashRadius = 6f;
            [Tooltip("Доворот к цели, град/с.")]
            public float homing = 35f;
            [Header("FX")]
            public Color tracerColor = new Color(1f, 0.85f, 0.4f);
            public float tracerWidth = 0.06f;
            public float tracerTime = 0.05f;
        }

        [Serializable]
        public class WeaponTuning
        {
            [Tooltip("Автонаводка: полуугол конуса перед машиной, град.")]
            public float aimConeAngle = 16f;
            [Tooltip("Поворот турели к цели, град/с.")]
            public float turretTurnSpeed = 360f;
            [Tooltip("Остывание в секунду (доля шкалы).")]
            public float coolRate = 0.45f;
            [Tooltip("Остывание начинается через столько секунд после последнего выстрела.")]
            public float coolDelay = 0.35f;
            [Tooltip("После перегрева стрелять можно, когда нагрев упадёт ниже этого.")]
            [Range(0f, 1f)] public float overheatRecover = 0.3f;
            [Tooltip("Урон ботов по сравнению с игроком.")]
            [Range(0f, 1.5f)] public float botDamageMultiplier = 0.5f;
            [Tooltip("Как часто бот решает стрелять/не стрелять, сек.")]
            public float botTriggerInterval = 0.7f;
            public LayerMask hitMask = ~0;

            public WeaponStats machineGun = new WeaponStats
            {
                displayName = "Пулемёт", fireInterval = 0.08f, damage = 4f, spread = 0.9f, range = 110f, heatPerShot = 0.035f,
                knockback = 0.12f, tracerColor = new Color(1f, 0.85f, 0.4f)
            };
            public WeaponStats shotgun = new WeaponStats
            {
                displayName = "Дробовик", fireInterval = 0.65f, damage = 4.5f, pellets = 9, spread = 4.5f, range = 50f, falloffStart = 0.35f,
                heatPerShot = 0.28f, knockback = 0.5f, heavy = true, tracerColor = new Color(1f, 0.6f, 0.25f), tracerWidth = 0.04f
            };
            public WeaponStats rockets = new WeaponStats
            {
                displayName = "Ракеты", fireInterval = 0.55f, damage = 48f, spread = 1.5f, range = 220f, heatPerShot = 0.27f, knockback = 7f,
                heavy = true, projectile = true, projectileSpeed = 95f, splashRadius = 6.5f, homing = 40f,
                tracerColor = new Color(1f, 0.45f, 0.1f)
            };
            public WeaponStats railgun = new WeaponStats
            {
                displayName = "Рейлган", fireInterval = 1.3f, damage = 60f, spread = 0f, range = 260f, falloffStart = 1f, heatPerShot = 0.42f,
                knockback = 4f, heavy = true, pierce = true, tracerColor = new Color(0.3f, 0.9f, 1f), tracerWidth = 0.22f, tracerTime = 0.3f
            };
            public WeaponStats minigun = new WeaponStats
            {
                displayName = "Миниган", fireInterval = 0.04f, damage = 2.6f, spread = 1.6f, range = 95f, heatPerShot = 0.018f,
                knockback = 0.1f, spinUp = 0.45f, tracerColor = new Color(1f, 0.95f, 0.6f), tracerWidth = 0.05f
            };

            public WeaponStats Get(WeaponType type) => type switch
            {
                WeaponType.MachineGun => machineGun,
                WeaponType.Shotgun => shotgun,
                WeaponType.Rockets => rockets,
                WeaponType.Railgun => railgun,
                WeaponType.Minigun => minigun,
                _ => null
            };
        }

        [Serializable]
        public class PickupTuning
        {
            [Tooltip("Через сколько секунд подобранный бонус появляется снова.")]
            public float respawnTime = 8f;
            [Tooltip("Ремонт: доля от максимального HP.")]
            [Range(0f, 1f)] public float repairFraction = 0.5f;
            [Tooltip("Нитро: сколько уровней шкалы даёт канистра.")]
            public float nitroBars = 1f;
            [Tooltip("Щит: секунд без урона (таранить и стрелять можно).")]
            public float shieldDuration = 5f;
            [Tooltip("Ярость: секунд двойного урона оружия без перегрева.")]
            public float rageDuration = 6f;
            public float rageDamageMultiplier = 2f;
            [Tooltip("Часы: бонусное время игроку, сек.")]
            public float timeBonus = 3f;
        }

        public WeaponTuning weapons = new WeaponTuning();
        public PickupTuning pickups = new PickupTuning();
        public NitroTuning nitro = new NitroTuning();
        public AudioTuning audio = new AudioTuning();
        public EconomyTuning economy = new EconomyTuning();
        public CombatTuning combat = new CombatTuning();
        public TimeAttackTuning timeAttack = new TimeAttackTuning();
        public AITuning ai = new AITuning();
        public CameraTuning cameraFx = new CameraTuning();
    }
}
