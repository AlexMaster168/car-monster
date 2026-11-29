using UnityEditor;
using UnityEngine;

namespace CarMonster.EditorTools
{
    /// <summary>Три локации: палитра, форма трассы и процедурный трек под атмосферу.</summary>
    public static class LocationPresets
    {
        public static readonly string[] All = { "NeonCity", "DesertCanyon", "ArcticPort", "MagmaRift", "EmeraldJungle" };

        public static string ScenePath(string id) => $"{CarRoster.Root}/Scenes/Loc_{id}.unity";
        public static string SceneName(string id) => $"Loc_{id}";

        public static LocationSO[] CreateOrUpdateAll()
        {
            CarRoster.EnsureFolder(CarRoster.LocationsFolder);
            var result = new LocationSO[All.Length];
            for (int i = 0; i < All.Length; i++)
            {
                string id = All[i];
                string path = $"{CarRoster.LocationsFolder}/Location_{id}.asset";
                var loc = AssetDatabase.LoadAssetAtPath<LocationSO>(path);
                bool isNew = loc == null;
                if (isNew) loc = ScriptableObject.CreateInstance<LocationSO>();

                AudioClip[] keepClips = loc.musicClips; // свои треки пользователя не трогаем
                Apply(loc, id);
                loc.musicClips = keepClips ?? new AudioClip[0];
                loc.sceneName = SceneName(id);

                if (isNew) AssetDatabase.CreateAsset(loc, path);
                EditorUtility.SetDirty(loc);
                result[i] = loc;
            }
            return result;
        }

        private static void Apply(LocationSO l, string id)
        {
            // Общие значения по умолчанию: старые локации — овалы, бонусы на всех картах.
            l.layout = TrackLayout.Oval;
            l.layoutPoints = new Vector2[0];
            l.featureFrom = 0;
            l.featureTo = 0;
            l.pickupRows = 6;
            l.lavaInChasm = false;

            switch (id)
            {
                case "MagmaRift":
                    l.displayName = "Magma Rift";
                    l.description = "Вулканический разлом: прыжок через лавовую пропасть, шпилька на вершине и мост над огненной рекой.";
                    l.layout = TrackLayout.Spline;
                    l.layoutPoints = new[]
                    {
                        new Vector2(0f, -300f), new Vector2(0f, -150f), new Vector2(0f, 0f), new Vector2(0f, 150f), new Vector2(0f, 300f),
                        new Vector2(30f, 390f), new Vector2(110f, 440f), new Vector2(200f, 420f), new Vector2(250f, 340f),
                        new Vector2(240f, 240f), new Vector2(200f, 150f), new Vector2(230f, 60f), new Vector2(320f, 20f),
                        new Vector2(400f, -40f), new Vector2(420f, -150f), new Vector2(390f, -260f), new Vector2(310f, -330f),
                        new Vector2(200f, -390f), new Vector2(90f, -430f), new Vector2(20f, -390f)
                    };
                    l.featureFrom = 12; l.featureTo = 16;
                    l.straightLength = 600f;
                    l.cornerRadius = 100f;
                    l.sBendAmplitude = 0f;
                    l.sBendWaves = 0f;
                    l.hillHeight = 16f; l.hillWaves = 2f; l.crestHeight = 3f; l.crestCount = 3; l.bankAngle = 14f;
                    l.chasm = true; l.chasmAt = 0.5f; l.chasmLength = 20f; l.lavaInChasm = true; l.tunnel = false;
                    l.boostPads = 6; l.propDensity = 0.8f; l.pickupRows = 7;
                    l.barrierColorA = new Color(1f, 0.4f, 0.05f); l.barrierColorB = new Color(0.1f, 0.08f, 0.08f);
                    l.decor = DecorStyle.VolcanoSpires;
                    l.groundColor = new Color(0.13f, 0.1f, 0.09f);
                    l.roadColor = new Color(0.07f, 0.07f, 0.08f);
                    l.decorColor = new Color(0.24f, 0.18f, 0.16f);
                    l.glowColor = new Color(1f, 0.4f, 0.05f);
                    l.fogColor = new Color(0.3f, 0.1f, 0.05f);
                    l.fogStart = 160f;
                    l.fogEnd = 850f;
                    l.sunEuler = new Vector3(14f, 70f, 0f);
                    l.sunColor = new Color(1f, 0.5f, 0.3f);
                    l.sunIntensity = 1.2f;
                    l.skyTint = new Color(0.6f, 0.2f, 0.1f);
                    l.groundHorizon = new Color(0.25f, 0.08f, 0.04f);
                    l.atmosphere = 2.5f;
                    l.skyExposure = 0.8f;
                    l.solidSky = true;
                    l.solidSkyColor = new Color(0.14f, 0.04f, 0.02f);
                    l.musicStyle = new MusicStyle
                    {
                        genre = MusicGenre.Techno, bpm = 140f, rootMidi = 40, scale = ScaleType.Phrygian,
                        progression = new[] { 0, 1, 0, 6 }, bars = 32, seed = 51, swing = 0f
                    };
                    return;

                case "EmeraldJungle":
                    l.displayName = "Emerald Jungle";
                    l.description = "Джунгли с руинами: каменный тоннель, техничные связки среди деревьев и пирамиды на горизонте.";
                    l.layout = TrackLayout.Spline;
                    l.layoutPoints = new[]
                    {
                        new Vector2(0f, -250f), new Vector2(0f, -125f), new Vector2(0f, 0f), new Vector2(0f, 125f), new Vector2(0f, 250f),
                        new Vector2(-20f, 340f), new Vector2(-90f, 390f), new Vector2(-185f, 385f), new Vector2(-240f, 300f),
                        new Vector2(-210f, 220f), new Vector2(-260f, 140f), new Vector2(-340f, 110f), new Vector2(-420f, 60f),
                        new Vector2(-440f, -40f), new Vector2(-430f, -160f), new Vector2(-420f, -280f), new Vector2(-370f, -370f),
                        new Vector2(-280f, -410f), new Vector2(-190f, -385f), new Vector2(-105f, -410f), new Vector2(-35f, -370f)
                    };
                    l.featureFrom = 12; l.featureTo = 16;
                    l.straightLength = 500f;
                    l.cornerRadius = 100f;
                    l.sBendAmplitude = 0f;
                    l.sBendWaves = 0f;
                    l.hillHeight = 11f; l.hillWaves = 3f; l.crestHeight = 2.4f; l.crestCount = 3; l.bankAngle = 10f;
                    l.chasm = false; l.tunnel = true; l.boostPads = 6; l.propDensity = 1.3f; l.pickupRows = 7;
                    l.barrierColorA = new Color(0.2f, 0.75f, 0.3f); l.barrierColorB = new Color(0.6f, 0.58f, 0.48f);
                    l.decor = DecorStyle.JungleRuins;
                    l.groundColor = new Color(0.18f, 0.32f, 0.12f);
                    l.roadColor = new Color(0.16f, 0.14f, 0.12f);
                    l.decorColor = new Color(0.18f, 0.48f, 0.16f);
                    l.glowColor = new Color(0.3f, 1f, 0.5f);
                    l.fogColor = new Color(0.55f, 0.68f, 0.5f);
                    l.fogStart = 90f;
                    l.fogEnd = 600f;
                    l.sunEuler = new Vector3(50f, -120f, 0f);
                    l.sunColor = new Color(1f, 0.95f, 0.8f);
                    l.sunIntensity = 1.3f;
                    l.skyTint = new Color(0.4f, 0.6f, 0.45f);
                    l.groundHorizon = new Color(0.3f, 0.4f, 0.25f);
                    l.atmosphere = 1.2f;
                    l.skyExposure = 1.3f;
                    l.solidSky = false;
                    l.musicStyle = new MusicStyle
                    {
                        genre = MusicGenre.Synthwave, bpm = 108f, rootMidi = 43, scale = ScaleType.Dorian,
                        progression = new[] { 0, 3, 4, 3 }, bars = 32, seed = 61, swing = 0.05f
                    };
                    return;

                case "NeonCity":
                    l.displayName = "Neon City";
                    l.description = "Ночной мегаполис: неоновый тоннель, виражи, гребни-трамплины и эстакада над городом.";
                    l.hillHeight = 12f; l.hillWaves = 2f; l.crestHeight = 2.6f; l.crestCount = 3; l.bankAngle = 12f;
                    l.chasm = false; l.tunnel = true; l.boostPads = 6; l.propDensity = 1f;
                    l.barrierColorA = new Color(1f, 0.2f, 0.85f); l.barrierColorB = new Color(0.15f, 0.15f, 0.22f);
                    l.decor = DecorStyle.CityTowers;
                    l.straightLength = 520f;
                    l.cornerRadius = 140f;
                    l.sBendAmplitude = 38f;
                    l.sBendWaves = 1f;
                    l.groundColor = new Color(0.1f, 0.1f, 0.16f);
                    l.roadColor = new Color(0.09f, 0.09f, 0.12f);
                    l.decorColor = new Color(0.16f, 0.15f, 0.26f);
                    l.glowColor = new Color(1f, 0.2f, 0.85f);
                    l.fogColor = new Color(0.32f, 0.16f, 0.42f);
                    l.fogStart = 180f;
                    l.fogEnd = 750f;
                    l.sunEuler = new Vector3(12f, -60f, 0f);
                    l.sunColor = new Color(1f, 0.55f, 0.65f);
                    l.sunIntensity = 1.1f;
                    l.skyTint = new Color(0.55f, 0.25f, 0.75f);
                    l.groundHorizon = new Color(0.2f, 0.1f, 0.25f);
                    l.atmosphere = 2.2f;
                    l.skyExposure = 0.9f;
                    l.solidSky = true;
                    l.solidSkyColor = new Color(0.08f, 0.04f, 0.14f);
                    l.fogColor = new Color(0.16f, 0.08f, 0.24f);
                    l.musicStyle = new MusicStyle
                    {
                        genre = MusicGenre.Synthwave, bpm = 116f, rootMidi = 45, scale = ScaleType.Minor,
                        progression = new[] { 0, 5, 2, 6 }, bars = 32, seed = 11, swing = 0f
                    };
                    break;

                case "DesertCanyon":
                    l.displayName = "Desert Canyon";
                    l.description = "Раскалённый каньон: прыжок через пропасть на стартовой прямой, мост над ущельем и горбатые дюны.";
                    l.hillHeight = 18f; l.hillWaves = 3f; l.crestHeight = 3.2f; l.crestCount = 4; l.bankAngle = 8f;
                    l.chasm = true; l.chasmAt = 0.47f; l.chasmLength = 18f; l.tunnel = false; l.boostPads = 6; l.propDensity = 1.2f;
                    l.barrierColorA = new Color(0.85f, 0.1f, 0.1f); l.barrierColorB = new Color(0.92f, 0.92f, 0.92f);
                    l.decor = DecorStyle.DesertMesas;
                    l.straightLength = 640f;
                    l.cornerRadius = 170f;
                    l.sBendAmplitude = 55f;
                    l.sBendWaves = 1.5f;
                    l.groundColor = new Color(0.78f, 0.6f, 0.38f);
                    l.roadColor = new Color(0.2f, 0.18f, 0.17f);
                    l.decorColor = new Color(0.62f, 0.32f, 0.17f);
                    l.glowColor = new Color(1f, 0.55f, 0.1f);
                    l.fogColor = new Color(0.93f, 0.78f, 0.58f);
                    l.fogStart = 300f;
                    l.fogEnd = 1300f;
                    l.sunEuler = new Vector3(55f, 30f, 0f);
                    l.sunColor = new Color(1f, 0.92f, 0.78f);
                    l.sunIntensity = 1.6f;
                    l.skyTint = new Color(0.55f, 0.5f, 0.42f);
                    l.groundHorizon = new Color(0.7f, 0.55f, 0.4f);
                    l.atmosphere = 1.4f;
                    l.skyExposure = 1.4f;
                    l.solidSky = false;
                    l.musicStyle = new MusicStyle
                    {
                        genre = MusicGenre.Phonk, bpm = 130f, rootMidi = 42, scale = ScaleType.Phrygian,
                        progression = new[] { 0, 0, 5, 6 }, bars = 32, seed = 23, swing = 0.12f
                    };
                    break;

                default: // ArcticPort
                    l.displayName = "Arctic Port";
                    l.description = "Ледяной порт: крутые виражи, две S-связки среди контейнеров и эстакада над доками.";
                    l.hillHeight = 9f; l.hillWaves = 2.5f; l.crestHeight = 2.2f; l.crestCount = 2; l.bankAngle = 20f;
                    l.chasm = false; l.tunnel = false; l.boostPads = 5; l.propDensity = 1.5f;
                    l.barrierColorA = new Color(0.1f, 0.35f, 0.9f); l.barrierColorB = new Color(0.92f, 0.92f, 0.92f);
                    l.decor = DecorStyle.PortContainers;
                    l.straightLength = 430f;
                    l.cornerRadius = 115f;
                    l.sBendAmplitude = 32f;
                    l.sBendWaves = 2f;
                    l.groundColor = new Color(0.86f, 0.9f, 0.95f);
                    l.roadColor = new Color(0.16f, 0.17f, 0.2f);
                    l.decorColor = new Color(0.75f, 0.2f, 0.15f);
                    l.glowColor = new Color(0.4f, 0.85f, 1f);
                    l.fogColor = new Color(0.74f, 0.82f, 0.9f);
                    l.fogStart = 120f;
                    l.fogEnd = 650f;
                    l.sunEuler = new Vector3(18f, 140f, 0f);
                    l.sunColor = new Color(0.8f, 0.88f, 1f);
                    l.sunIntensity = 1.2f;
                    l.skyTint = new Color(0.45f, 0.55f, 0.7f);
                    l.groundHorizon = new Color(0.6f, 0.66f, 0.72f);
                    l.atmosphere = 0.8f;
                    l.skyExposure = 1.2f;
                    l.solidSky = false;
                    l.musicStyle = new MusicStyle
                    {
                        genre = MusicGenre.Techno, bpm = 128f, rootMidi = 38, scale = ScaleType.Minor,
                        progression = new[] { 0, 0, 5, 3 }, bars = 32, seed = 37, swing = 0f
                    };
                    break;
            }
        }
    }
}
