using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarMonster.Tests
{
    /// <summary>Скриптовый ввод для тестов.</summary>
    public class ScriptedInput : CarInputSource
    {
        public void Set(float throttle, float steer, bool drift)
        {
            Throttle = throttle;
            Steer = steer;
            Drift = drift;
        }

        public void TapNitro() => PressNitro();

        public void SetFire(bool value) => Fire = value;
    }

    /// <summary>
    /// Интеграционные тесты на реальных сценах локаций: физика, ИИ, нитро, тейкдауны, ковш, звук, музыка, гараж.
    /// </summary>
    public class GameplayPlayModeTests
    {
        private const string MainScene = "Loc_NeonCity";
        private static readonly string[] DefaultBots = { "PLAID-EV", "SF90-V8", "HRC-V10", "CYB-TRK", "Z34-RZ" };

        private TimeAttackManager _manager;
        private ArcadeCarController _player;
        private ScriptedInput _input;

        private IEnumerator LoadRace(string playerCode, string scene = MainScene, bool autoStart = true)
        {
            RaceSession.AutoStart = autoStart;
            RaceSession.PlayerCarCode = playerCode;
            RaceSession.BotCarCodes = DefaultBots;
            RaceSession.DisableRewards = true;
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;

            _manager = TimeAttackManager.Instance;
            Assert.IsNotNull(_manager, $"TimeAttackManager не найден в сцене {scene}");
            _player = _manager.Player;
            Assert.IsNotNull(_player, "Машина игрока не заспавнилась");
            if (!autoStart) yield break;

            _input = _player.gameObject.AddComponent<ScriptedInput>();
            _player.SetInputSource(_input);
            yield return WaitSeconds(_manager.Balance.timeAttack.countdownDuration + 0.3f);
            Assert.AreEqual(RaceState.Racing, _manager.State);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            AudioListener.pause = false;
            RaceSession.AutoStart = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Player_Accelerates_Bots_Follow_And_Engine_Shifts()
        {
            yield return LoadRace("R35-GT");
            Assert.AreEqual(6, _manager.Racers.Count, "Игрок + 5 ботов");

            // Тест про физику и ИИ, не про бой: боты не должны выбить игрока посреди замера.
            _player.GetComponent<TakedownSystem>().SetInvulnerable(30f);
            foreach (ArcadeCarController racer in _manager.Racers)
                if (racer.TryGetComponent(out CarWeapon gun)) gun.enabled = false;
            Vector3 start = _player.Body.position;
            _input.Set(1f, 0f, false);
            // 6.5 с: машина успевает взлететь с трамплина и приземлиться — проверяем, что прыжок не гасит скорость.
            yield return WaitSeconds(6.5f);

            float travelled = Vector3.Distance(start, _player.Body.position);
            var engine = _player.GetComponent<EngineAudio>();
            Debug.Log($"[Test] speed {_player.SpeedKmh:0} km/h, travelled {travelled:0} m, gear {engine.Gear}, rpm {engine.Rpm:0}");
            Assert.Greater(_player.SpeedKmh, 150f, "После прыжка с трамплина скорость должна сохраниться");
            Assert.Greater(travelled, 300f);
            Assert.Greater(Vector3.Dot(_player.transform.up, Vector3.up), 0.9f, "Машина не должна перевернуться");
            Assert.GreaterOrEqual(engine.Gear, 3, "Коробка должна переключаться вверх");
            Assert.That(engine.Rpm, Is.InRange(_player.Data.engineSound.idleRpm, _player.Data.engineSound.redlineRpm + 1f));

            // Боты бьются между собой (это геймплей), поэтому одного выбитого допускаем.
            int moving = 0;
            foreach (ArcadeCarController racer in _manager.Racers)
            {
                if (racer == _player) continue;
                var ai = racer.GetComponent<RacerAI>();
                Debug.Log($"[Test] {racer.name} progress {ai.TotalDistance:0} m");
                if (ai.TotalDistance > 150f) moving++;
            }
            Assert.GreaterOrEqual(moving, 4, "Минимум 4 из 5 ботов должны уверенно ехать по трассе");
        }

        [UnityTest]
        public IEnumerator Nitro_PerfectInjection_In_GreenZone()
        {
            yield return LoadRace("R35-GT");
            var nitro = _player.GetComponent<NitroSystem>();
            nitro.ResetCharge(nitro.Capacity);

            _input.Set(1f, 0f, false);
            _input.TapNitro();
            yield return null;
            yield return null;
            Assert.IsTrue(nitro.IsBoosting);
            Assert.AreEqual(2, nitro.FilledBars);

            float timeout = 5f;
            while (!nitro.InGreenZone && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            _input.TapNitro();
            yield return null;
            yield return null;
            Assert.IsTrue(nitro.IsPerfectBoost, "Нажатие в зелёной зоне = идеальный впрыск");
            Assert.AreEqual(1, nitro.FilledBars);

            nitro.ResetCharge(nitro.Capacity);
            _input.TapNitro();
            yield return null;
            yield return null;
            _input.TapNitro(); // сразу — слишком рано
            yield return null;
            yield return null;
            Assert.IsFalse(nitro.InGreenZone, "Раннее нажатие срывает впрыск");
            Assert.AreEqual(2, nitro.FilledBars, "Раннее нажатие не тратит заряд");
        }

        [UnityTest]
        public IEnumerator Ram_With_Nitro_Knocks_Out_Bot_Gives_Time_And_Respawns()
        {
            yield return LoadRace("R35-GT");
            ArcadeCarController victim = ParkBotsAndPlaceTarget("HRC-V10", 60f);
            var victimTd = victim.GetComponent<TakedownSystem>();

            float bonus = 0f;
            void OnBonus(float s, TimeBonusReason r)
            {
                if (r == TimeBonusReason.Takedown) bonus += s;
            }
            _manager.TimeBonusAdded += OnBonus;

            var nitro = _player.GetComponent<NitroSystem>();
            nitro.ResetCharge(nitro.Capacity);
            _input.Set(1f, 0f, false);
            yield return WaitSeconds(0.6f);
            _input.TapNitro();

            bool slowMo = false;
            float timeout = 8f;
            while (!victimTd.IsWrecked && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            for (int i = 0; i < 5; i++)
            {
                slowMo |= TimeScaleController.IsSlowMo;
                yield return null;
            }
            _manager.TimeBonusAdded -= OnBonus;

            Assert.IsTrue(victimTd.IsWrecked, "Таран с нитро в борт должен выбить машину");
            Assert.AreEqual(_player.GetComponent<TakedownSystem>(), victimTd.LastAttacker);
            Assert.IsTrue(slowMo, "Тейкдаун включает слоу-мо");
            Assert.AreEqual(1, _manager.TakedownCount);
            Assert.AreEqual(_manager.Balance.combat.takedownTimeBonus, bonus, 0.001f);

            yield return WaitUntilReassembled(victimTd, _manager.Balance.timeAttack.respawnDelay + 6f);
            Assert.IsFalse(victimTd.IsWrecked, "Машина должна сама собраться");
            Assert.AreEqual(victimTd.MaxHealth, victimTd.Health);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }

        [UnityTest]
        public IEnumerator Player_Crashes_Into_Wall_Reassembles_And_Drives_On()
        {
            yield return LoadRace("R35-GT");
            ParkBotsAndPlaceTarget(null, 0f);
            var td = _player.GetComponent<TakedownSystem>();
            Transform p = _player.transform;

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(p.position + p.forward * 110f + Vector3.up * 2f, p.rotation);
            wall.transform.localScale = new Vector3(40f, 6f, 2f);

            var nitro = _player.GetComponent<NitroSystem>();
            nitro.ResetCharge(nitro.Capacity);
            _input.Set(1f, 0f, false);
            yield return WaitSeconds(0.5f);
            _input.TapNitro();

            float timeout = 10f;
            while (!td.IsWrecked && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(td.IsWrecked, "Лобовой удар в стену на скорости уничтожает машину игрока");
            Assert.IsNull(td.LastAttacker, "Краш в стену — без атакующего");
            Assert.IsFalse(_player.ControlEnabled, "Разбитой машиной нельзя управлять");

            bool sawReassembly = false;
            timeout = _manager.Balance.timeAttack.respawnDelay + 6f;
            while ((td.IsWrecked || td.IsReassembling) && timeout > 0f)
            {
                sawReassembly |= td.IsReassembling;
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(sawReassembly, "Должна быть анимация самосборки");
            Assert.IsFalse(td.IsWrecked);
            Assert.IsTrue(_player.ControlEnabled, "После сборки управление возвращается");
            Assert.AreEqual(td.MaxHealth, td.Health);
            yield return WaitSeconds(0.2f);
            Debug.Log($"[Test] after reassembly speed {_player.SpeedKmh:0} km/h");
            Assert.Greater(_player.SpeedKmh, 40f, "Машина продолжает гонку с разгона");
            foreach (DetachablePart part in _player.GetComponentsInChildren<DetachablePart>(true))
                Assert.IsFalse(part.IsDetached, $"{part.name} должна вернуться на место");
            Object.Destroy(wall);
        }

        [UnityTest]
        public IEnumerator BoostPad_Gives_Impulse_And_Nitro()
        {
            yield return LoadRace("R35-GT");
            ParkBotsAndPlaceTarget(null, 0f);
            BoostPad pad = Object.FindFirstObjectByType<BoostPad>();
            Assert.IsNotNull(pad);
            var nitro = _player.GetComponent<NitroSystem>();
            nitro.ResetCharge(0f);

            Transform t = pad.transform;
            _player.Teleport(t.position - t.forward * 25f + Vector3.up * 0.6f, t.rotation);
            _input.Set(1f, 0f, false);
            float timeout = 6f;
            while (pad.TriggerCount == 0 && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            Assert.Greater(pad.TriggerCount, 0, "Машина должна проехать через пад");
            Assert.Greater(nitro.Charge, 0f, "Пад даёт нитро");
        }

        [UnityTest]
        public IEnumerator Desert_Chasm_Can_Be_Jumped()
        {
            yield return LoadRace("SF90-V8", "Loc_DesertCanyon");
            ParkBotsAndPlaceTarget(null, 0f);
            WaypointCircuit circuit = _manager.Circuit;
            float gapEnd = circuit.SkipGaps(_manager.Location.straightLength * _manager.Location.chasmAt) - 12f;
            var nitro = _player.GetComponent<NitroSystem>();
            nitro.ResetCharge(nitro.Capacity);
            _input.Set(1f, 0f, false);

            bool crossed = false;
            bool respawned = false;
            float timeout = 15f;
            float nextNitro = 1f;
            while (!crossed && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                nextNitro -= Time.deltaTime;
                if (nextNitro <= 0f)
                {
                    _input.TapNitro();
                    nextNitro = 1.9f;
                }
                respawned |= _manager.IsRespawning(_player);
                float along = circuit.GetClosestDistance(_player.Body.position);
                crossed = along > gapEnd + 25f && along < gapEnd + 300f && _player.Body.position.y > -2f;
                yield return null;
            }
            Debug.Log($"[Test] chasm: crossed {crossed}, respawned {respawned}, speed {_player.SpeedKmh:0}");
            Assert.IsTrue(crossed, "Пропасть должна перепрыгиваться");
            Assert.IsFalse(respawned, "Без падения и самосборки");
        }

        /// <summary>
        /// Фотограф для README: настоящие кадры краша и самосборки из игры.
        /// Запуск: Unity -runTests -testPlatform PlayMode -testFilter Screenshot_Tour
        /// </summary>
        [UnityTest, Explicit, Category("Screenshots")]
        public IEnumerator Screenshot_Tour()
        {
            yield return LoadRace("KNT-XV");
            ArcadeCarController victim = ParkBotsAndPlaceTarget("SF90-V8", 30f);
            var victimTd = victim.GetComponent<TakedownSystem>();
            yield return WaitSeconds(0.5f);
            var gun = _player.GetComponent<CarWeapon>();
            gun.ForceFire = true;
            yield return WaitSeconds(0.9f);
            var cam = new GameObject("PhotoCam").AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.farClipPlane = 2000f;
            Camera main = Camera.main;
            if (main != null)
            {
                cam.clearFlags = main.clearFlags;
                cam.backgroundColor = main.backgroundColor;
            }

            // Перестрелка: миниган бронемашины по цели.
            Transform pt = _player.transform;
            Vector3 mid = (pt.position + victim.transform.position) * 0.5f;
            PhotoAt(cam, pt.position - pt.forward * 9f + pt.right * 6f + Vector3.up * 4.5f, mid + Vector3.up * 1f, "gunfight.png");
            gun.ForceFire = false;
            _player.SetControlEnabled(false);

            victimTd.ReceiveHit(_player.GetComponent<TakedownSystem>(), 9999f, victim.transform.position, _player.transform.forward, true);
            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Photo(cam, victim.transform, "wreck.png");

            float timeout = 12f;
            while (!victimTd.IsReassembling && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            yield return WaitSeconds(_manager.Balance.combat.reassembleMoveTime + 0.28f);
            Photo(cam, victim.transform, "reassemble.png");
            Object.Destroy(cam.gameObject);
        }

        private static void Photo(Camera cam, Transform target, string file)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            PhotoAt(cam, target.position + right * 9f - fwd * 5f + Vector3.up * 3.5f, target.position + Vector3.up * 0.8f, file);
        }

        private static void PhotoAt(Camera cam, Vector3 position, Vector3 lookAt, string file)
        {
            cam.transform.position = position;
            cam.transform.LookAt(lookAt);

            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            string dir = System.IO.Path.Combine(Application.dataPath, "..", "Docs", "screenshots");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, file), tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.Destroy(tex);
            rt.Release();
        }

        private static IEnumerator WaitUntilReassembled(TakedownSystem td, float timeout)
        {
            while ((td.IsWrecked || td.IsReassembling) && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Armored_Plow_Ram_Wrecks_Without_Nitro()
        {
            yield return LoadRace("KNT-XV");
            Assert.IsTrue(_player.Data.hasRamPlow);
            ArcadeCarController victim = ParkBotsAndPlaceTarget("SF90-V8", 45f);
            var victimTd = victim.GetComponent<TakedownSystem>();

            _input.Set(1f, 0f, false); // без нитро
            float timeout = 10f;
            while (!victimTd.IsWrecked && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log($"[Test] plow ram: wrecked {victimTd.IsWrecked}, player speed {_player.SpeedKmh:0}");
            Assert.IsTrue(victimTd.IsWrecked, "Ковш бронемашины выбивает соперника даже без нитро");
        }

        [UnityTest]
        public IEnumerator Armored_Plow_Absorbs_Frontal_Hits()
        {
            yield return LoadRace("BLW-CUL");
            var td = _player.GetComponent<TakedownSystem>();
            Transform t = _player.transform;

            float before = td.Health;
            td.ReceiveHit(null, 100f, t.position + t.forward * 3f, -t.forward, true); // удар спереди, в ковш
            float frontal = before - td.Health;

            before = td.Health;
            td.ReceiveHit(null, 100f, t.position + t.right * 2f, -t.right, true); // в борт
            float side = before - td.Health;

            Debug.Log($"[Test] frontal {frontal:0.0} vs side {side:0.0}");
            Assert.Less(frontal, side * 0.5f, "Ковш должен поглощать фронтальные удары");
        }

        [UnityTest]
        public IEnumerator Garage_Preview_Swaps_Car_And_Starts_Race()
        {
            yield return LoadRace("R35-GT", MainScene, false);
            Assert.AreEqual(RaceState.Setup, _manager.State);
            Assert.AreEqual(1, _manager.Racers.Count, "В гараже только машина игрока");

            _manager.SetPreviewCar(_manager.Catalog.FindCar("G66-ARM"));
            yield return null;
            yield return null;
            Assert.AreEqual("G66-ARM", _manager.Player.Data.chassisCode);
            int wheels = 0;
            foreach (Transform child in _manager.Player.transform)
                if (child.name.StartsWith("WheelAnchor_")) wheels++;
            Assert.AreEqual(6, wheels, "Mammoth 6x6 — шесть колёс");
            Assert.IsNotNull(_manager.Player.transform.Find("RamPlow"), "У бронемашины есть ковш");

            _manager.BeginRace();
            yield return null;
            Assert.AreEqual(RaceState.Countdown, _manager.State);
            Assert.AreEqual(6, _manager.Racers.Count);
        }

        [UnityTest]
        public IEnumerator All_Locations_Load_With_Music()
        {
            string[] scenes = { "Loc_NeonCity", "Loc_DesertCanyon", "Loc_ArcticPort", "Loc_MagmaRift", "Loc_EmeraldJungle" };
            foreach (string scene in scenes)
            {
                yield return LoadRace("R35-GT", scene, false);
                var music = Object.FindFirstObjectByType<MusicPlayer>();
                Assert.IsNotNull(music, $"{scene}: нет MusicPlayer");

                float timeout = 20f;
                while (!music.IsReady && timeout > 0f)
                {
                    timeout -= Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(music.IsReady, $"{scene}: трек не сгенерировался");
                Debug.Log($"[Test] {scene}: {music.Location.musicStyle.genre} track {music.CurrentClip.length:0.0}s");
                Assert.Greater(music.CurrentClip.length, 50f);
            }
        }

        [Test]
        public void Rewards_Are_Calculated_From_Result()
        {
            var e = new GameBalanceSO.EconomyTuning();
            var finished = new RaceResult { finished = true, checkpoints = 15, takedowns = 2, timeLeft = 12.4f };
            Assert.AreEqual(15 * e.creditsPerCheckpoint + 2 * e.creditsPerTakedown + e.finishBonus + 12 * e.creditsPerSecondLeft,
                RaceRewards.Calculate(finished, e));

            var failed = new RaceResult { finished = false, checkpoints = 3, takedowns = 0 };
            Assert.AreEqual(3 * e.creditsPerCheckpoint + e.consolationCredits, RaceRewards.Calculate(failed, e));
        }

        // ---------- Оружие ----------

        [UnityTest]
        public IEnumerator Every_Car_Has_A_Weapon_Turret()
        {
            yield return LoadRace("R35-GT", MainScene, false);
            CarDataSO[] cars = _manager.Catalog.cars;
            Assert.GreaterOrEqual(cars.Length, 43, "39 машин + 4 премиум");
            var types = new System.Collections.Generic.HashSet<WeaponType>();
            foreach (CarDataSO car in cars)
            {
                Assert.AreNotEqual(WeaponType.None, car.weapon, $"{car.chassisCode}: нет оружия");
                Assert.IsNotNull(_manager.Balance.weapons.Get(car.weapon), $"{car.chassisCode}: нет статов оружия");
                var weapon = car.prefab.GetComponent<CarWeapon>();
                Assert.IsNotNull(weapon, $"{car.chassisCode}: в префабе нет CarWeapon");
                Assert.IsNotNull(weapon.Muzzle, $"{car.chassisCode}: нет дула");
                Assert.IsNotNull(car.prefab.transform.Find("WeaponMount/Turret"), $"{car.chassisCode}: нет турели");
                types.Add(car.weapon);
            }
            Assert.AreEqual(5, types.Count, "В ростере встречаются все 5 типов оружия");
        }

        [UnityTest]
        public IEnumerator Machine_Gun_Wrecks_Bot_And_Counts_Takedown()
        {
            yield return LoadRace("R35-GT");
            Assert.AreEqual(WeaponType.MachineGun, _player.Data.weapon);
            ArcadeCarController victim = ParkBotsAndPlaceTarget("HRC-V10", 40f);
            var victimTd = victim.GetComponent<TakedownSystem>();
            var weapon = _player.GetComponent<CarWeapon>();
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(victimTd, weapon.Target, "Автонаводка берёт машину перед капотом");

            _input.Set(0f, 0f, false);
            _input.SetFire(true);
            float timeout = 8f;
            while (!victimTd.IsWrecked && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            _input.SetFire(false);
            yield return null;
            Debug.Log($"[Test] MG: shots {weapon.ShotsFired}, heat {weapon.Heat01:0.00}, wrecked {victimTd.IsWrecked}");
            Assert.IsTrue(victimTd.IsWrecked, "Очередь из пулемёта выбивает машину");
            Assert.AreEqual(_player.GetComponent<TakedownSystem>(), victimTd.LastAttacker);
            Assert.AreEqual(1, _manager.TakedownCount, "Выбитая из пушки машина — тейкдаун игрока");
            Assert.IsNull(weapon.Target, "В разбитую машину не целимся");
        }

        [UnityTest]
        public IEnumerator Rockets_Deal_Splash_Damage_Overheat_And_Cool_Down()
        {
            yield return LoadRace("AMG-1");
            Assert.AreEqual(WeaponType.Rockets, _player.Data.weapon);
            ArcadeCarController victim = ParkBotsAndPlaceTarget("CYB-TRK", 50f);
            var victimTd = victim.GetComponent<TakedownSystem>();
            var weapon = _player.GetComponent<CarWeapon>();
            yield return WaitSeconds(0.3f);

            _input.Set(0f, 0f, false);
            _input.SetFire(true);
            bool overheated = false;
            float timeout = 6f;
            while (!overheated && timeout > 0f)
            {
                overheated |= weapon.Overheated;
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            _input.SetFire(false);
            yield return WaitSeconds(1f); // последние ракеты долетают
            Debug.Log($"[Test] rockets: shots {weapon.ShotsFired}, victim hp {victimTd.Health:0}/{victimTd.MaxHealth:0}");
            Assert.IsTrue(overheated, "Непрерывный огонь перегревает оружие");
            Assert.Less(victimTd.Health, victimTd.MaxHealth * 0.8f, "Ракеты наносят ощутимый урон");

            timeout = 4f;
            while (weapon.Overheated && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            Assert.IsFalse(weapon.Overheated, "Оружие остывает");
        }

        [UnityTest]
        public IEnumerator Bot_Shoots_At_Player()
        {
            yield return LoadRace("R35-GT");
            ParkBotsAndPlaceTarget(null, 0f);
            ArcadeCarController bot = null;
            foreach (ArcadeCarController racer in _manager.Racers)
                if (racer.Data.chassisCode == "SF90-V8") bot = racer;
            Assert.IsNotNull(bot);
            Transform p = _player.transform;
            bot.Teleport(p.position - p.forward * 45f + Vector3.up * 0.3f, p.rotation);
            bot.GetComponent<RacerAI>().ResetProgress();
            bot.SetControlEnabled(true);
            _input.Set(0f, 0f, false);

            var td = _player.GetComponent<TakedownSystem>();
            var weapon = bot.GetComponent<CarWeapon>();
            float timeout = 6f;
            while ((weapon.ShotsFired == 0 || td.Health >= td.MaxHealth) && !td.IsWrecked && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            Debug.Log($"[Test] bot {weapon.Type}: shots {weapon.ShotsFired}, player hp {td.Health:0}/{td.MaxHealth:0}");
            Assert.Greater(weapon.ShotsFired, 0, "Бот стреляет, когда игрок в прицеле");
            Assert.IsTrue(td.Health < td.MaxHealth || td.IsWrecked, "Бот попадает по игроку");
        }

        // ---------- Новые карты, бонусы, бортики, премиум ----------

        [UnityTest]
        public IEnumerator New_Spline_Maps_Are_Drivable_By_AI()
        {
            foreach (string scene in new[] { "Loc_MagmaRift", "Loc_EmeraldJungle" })
            {
                yield return LoadRace("R35-GT", scene);
                Assert.AreEqual(TrackLayout.Spline, _manager.Location.layout);
                _player.GetComponent<TakedownSystem>().SetInvulnerable(60f);
                foreach (ArcadeCarController racer in _manager.Racers)
                    if (racer.TryGetComponent(out CarWeapon gun)) gun.enabled = false;
                _input.Set(0f, 0f, false);
                yield return WaitSeconds(16f);

                int driving = 0;
                foreach (ArcadeCarController racer in _manager.Racers)
                {
                    if (racer == _player) continue;
                    float progress = racer.GetComponent<RacerAI>().TotalDistance;
                    Debug.Log($"[Test] {scene} {racer.name}: {progress:0} m");
                    if (progress > 600f) driving++;
                }
                Assert.GreaterOrEqual(driving, 3, $"{scene}: боты должны уверенно ехать по сплайн-трассе");
            }
        }

        [UnityTest]
        public IEnumerator Pickups_Apply_All_Five_Effects()
        {
            yield return LoadRace("R35-GT");
            ParkBotsAndPlaceTarget(null, 0f);
            TrackPickup[] all = Object.FindObjectsByType<TrackPickup>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(all.Length, 15, "На трассе есть ряды бонусов");
            var byType = new System.Collections.Generic.Dictionary<PickupType, TrackPickup>();
            foreach (TrackPickup p in all)
                if (!byType.ContainsKey(p.Type)) byType[p.Type] = p;
            Assert.AreEqual(5, byType.Count, "Все 5 типов бонусов на трассе");

            var td = _player.GetComponent<TakedownSystem>();
            var nitro = _player.GetComponent<NitroSystem>();
            var weapon = _player.GetComponent<CarWeapon>();
            _input.Set(0f, 0f, false);

            // Ремонт.
            td.ReceiveHit(null, 70f, _player.transform.position, _player.transform.forward, false);
            float hurt = td.Health;
            yield return DriveInto(byType[PickupType.Repair]);
            Assert.Greater(td.Health, hurt + 10f, "Ремонт лечит");

            // Нитро.
            nitro.ResetCharge(0f);
            yield return DriveInto(byType[PickupType.Nitro]);
            Assert.Greater(nitro.Charge, 0f, "Канистра даёт нитро");

            // Щит.
            yield return DriveInto(byType[PickupType.Shield]);
            Assert.IsTrue(td.IsShielded, "Щит включился");
            float before = td.Health;
            td.ReceiveHit(null, 80f, _player.transform.position, _player.transform.forward, true);
            Assert.AreEqual(before, td.Health, 0.001f, "Под щитом урон не проходит");

            // Ярость.
            float baseMultiplier = weapon.DamageMultiplier;
            yield return DriveInto(byType[PickupType.Rage]);
            Assert.IsTrue(weapon.IsRaging);
            Assert.AreEqual(baseMultiplier * _manager.Balance.pickups.rageDamageMultiplier, weapon.DamageMultiplier, 0.001f);

            // Часы.
            float timeBefore = _manager.TimeLeft;
            yield return DriveInto(byType[PickupType.Time]);
            Assert.Greater(_manager.TimeLeft, timeBefore + _manager.Balance.pickups.timeBonus - 0.7f, "Часы дают время");

            foreach (TrackPickup p in byType.Values)
                Assert.IsFalse(p.IsAvailable, $"{p.Type}: после подбора бонус исчезает до респавна");
        }

        private IEnumerator DriveInto(TrackPickup pickup)
        {
            Transform t = pickup.transform;
            _player.Teleport(t.position - t.up * 1.0f - t.forward * 1.5f, t.rotation);
            float timeout = 1f;
            while (pickup.IsAvailable && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            Assert.IsFalse(pickup.IsAvailable, $"{pickup.Type}: машина не подобрала бонус");
        }

        [UnityTest]
        public IEnumerator Invisible_Boundary_Keeps_Car_On_Track()
        {
            yield return LoadRace("R35-GT");
            ParkBotsAndPlaceTarget(null, 0f);
            _player.GetComponent<TakedownSystem>().SetInvulnerable(60f);
            var nitro = _player.GetComponent<NitroSystem>();
            nitro.ResetCharge(nitro.Capacity);
            _input.Set(1f, 0f, false); // без руля: машина влетает в первый поворот на полной
            _input.TapNitro();

            float worst = 0f;
            bool respawned = false;
            float t = 0f;
            while (t < 13f)
            {
                t += Time.deltaTime;
                _manager.Circuit.DistanceToTrack(_player.Body.position, out float lateral, out _);
                worst = Mathf.Max(worst, lateral);
                respawned |= _manager.IsRespawning(_player);
                yield return null;
            }
            Debug.Log($"[Test] boundary: worst lateral {worst:0.0} m, respawned {respawned}");
            Assert.Less(worst, 3.5f, "Машина не вылетает за край трассы");
            Assert.IsFalse(respawned, "Без вылета — без авто-возврата");
        }

        [UnityTest]
        public IEnumerator Premium_Car_Survives_Wall_Crash_And_Bots_Never_Get_Premium()
        {
            yield return LoadRace("DSX-16", MainScene, false);
            _manager.SetPreviewCar(_manager.Catalog.FindCar("DSX-16"));
            yield return null;
            _player = _manager.Player;
            Assert.AreEqual(CarTier.Premium, _player.Data.tier);
            RaceSession.BotCarCodes = null; // случайные боты из каталога
            _manager.BeginRace();
            yield return null;
            foreach (ArcadeCarController racer in _manager.Racers)
                if (racer != _player)
                    Assert.AreNotEqual(CarTier.Premium, racer.Data.tier, $"{racer.name}: премиум достался боту");

            _input = _player.gameObject.AddComponent<ScriptedInput>();
            _player.SetInputSource(_input);
            yield return WaitSeconds(_manager.Balance.timeAttack.countdownDuration + 0.3f);
            ParkBotsAndPlaceTarget(null, 0f);
            var td = _player.GetComponent<TakedownSystem>();
            Transform p = _player.transform;
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(p.position + p.forward * 105f + Vector3.up * 2f, p.rotation); // до трамплина (139 м)
            wall.transform.localScale = new Vector3(40f, 6f, 2f);

            var nitro = _player.GetComponent<NitroSystem>();
            nitro.ResetCharge(nitro.Capacity);
            _input.Set(1f, 0f, false);
            yield return WaitSeconds(0.5f);
            _input.TapNitro();
            float topSpeed = 0f;
            float timeout = 6f;
            while (timeout > 0f && td.Health >= td.MaxHealth)
            {
                topSpeed = Mathf.Max(topSpeed, _player.SpeedKmh);
                timeout -= Time.deltaTime;
                yield return null;
            }
            yield return WaitSeconds(0.5f);
            Debug.Log($"[Test] premium: top {topSpeed:0} km/h, hp {td.Health:0}/{td.MaxHealth:0}, wrecked {td.IsWrecked}");
            Assert.Less(td.Health, td.MaxHealth, "Удар в стену был");
            Assert.IsFalse(td.IsWrecked, "Премиум переживает лобовой в стену на скорости");
            Assert.Greater(td.Health, td.MaxHealth * 0.8f, "Почти без урона");
            Object.Destroy(wall);
        }

        // ---------- helpers ----------
        /// <summary>Убирает ботов с трассы, а один ставит неподвижной мишенью бортом к игроку.</summary>
        private ArcadeCarController ParkBotsAndPlaceTarget(string targetCode, float distance)
        {
            Transform p = _player.transform;
            ArcadeCarController target = null;
            int parked = 0;
            foreach (ArcadeCarController racer in _manager.Racers)
            {
                if (racer == _player) continue;
                racer.SetControlEnabled(false);
                if (targetCode != null && racer.Data.chassisCode == targetCode && target == null)
                {
                    target = racer;
                    continue;
                }
                racer.Teleport(new Vector3(700f + 20f * parked++, 1f, 300f), Quaternion.identity);
            }
            if (targetCode == null) return null;
            Assert.IsNotNull(target, $"Бот {targetCode} не найден");
            target.Teleport(p.position + p.forward * distance + Vector3.up * 0.3f, p.rotation * Quaternion.Euler(0f, 90f, 0f));
            return target;
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }
    }
}
