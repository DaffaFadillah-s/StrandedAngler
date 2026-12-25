using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.U2D.Sprites;
using StrandedAngler.Player;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Customization;
using StrandedAngler.Data;
using StrandedAngler.Fishing;
using StrandedAngler.NPC;
using StrandedAngler.UI;
using StrandedAngler.Visuals;
using StrandedAngler.World;

namespace StrandedAngler.EditorTools
{
    /// <summary>
    /// Automatically imports and applies:
    /// 1) All 5 wide (2568x756) dock-free weather panoramas on BG_Weather_Panorama
    /// 2) Natural pixel-art wooden fishing dock (Prop_WoodenPier_Detailed.png) with pilings & rope
    /// 3) Removes all floating trees in the lake across parallax/near layers
    /// 4) Converts miniature trees in Near_Forest & Parallax_Foreground into realistic pixel-art bushes
    /// </summary>
    [InitializeOnLoad]
    public static class DayBackgroundSceneApplier
    {
        public const string DayNormalPath     = "Assets/Art/Environment/BG_Forest_Lake_Day_Normal.png";
        public const string AutumnPath        = "Assets/Art/Environment/BG_Forest_Lake_Autumn.png";
        public const string SnowPath          = "Assets/Art/Environment/BG_Forest_Lake_Snow.png";
        public const string RainstormPath     = "Assets/Art/Environment/BG_Forest_Lake_Rainstorm.png";
        public const string CreepyMoonlitPath = "Assets/Art/Environment/BG_Forest_Lake_Creepy_Moonlit.png";

        public const string WoodenPierPath    = "Assets/Art/Sprites/Prop_WoodenPier_Detailed.png";
        public const string BushRegularPath   = "Assets/Art/Sprites/Prop_ForestBush_Detailed.png";
        public const string BushWidePath      = "Assets/Art/Sprites/Prop_ForestBush_Wide.png";

        public const string ForestGroundTilePath    = "Assets/Art/Sprites/Tile_ForestGround_Layered.png";
        public const string ShoreSlopePath          = "Assets/Art/Sprites/Shore_NaturalBankSlope.png";
        public const string UnderwaterLakebedPath   = "Assets/Art/Sprites/Tile_UnderwaterLakebed.png";
        public const string WaterShoreTransPath     = "Assets/Art/Sprites/Water_SlopedShoreTransition.png";
        public const string WaterDeepTilePath       = "Assets/Art/Sprites/Water_DeepVolumeTile.png";

        public const string UnderwaterWeedTallPath  = "Assets/Art/Sprites/Prop_UnderwaterWeeds_Tall.png";
        public const string UnderwaterWeedFernPath  = "Assets/Art/Sprites/Prop_UnderwaterWeeds_Fern.png";
        public const string UnderwaterStonesPath    = "Assets/Art/Sprites/Prop_UnderwaterStones_Mossy.png";

        public const string BushFernPath            = "Assets/Art/Sprites/Bush_ForestFern.png";
        public const string BushWildBerryPath       = "Assets/Art/Sprites/Bush_WildBerryShrub.png";
        public const string BushMossyBoulderPath    = "Assets/Art/Sprites/Bush_MossyBoulderGrass.png";
        public const string BushLakesideReedsPath   = "Assets/Art/Sprites/Bush_LakesideReeds.png";

        public const string TreeTallPinePath        = "Assets/Art/Sprites/Tree_TallPine.png";
        public const string TreeBroadleafPath       = "Assets/Art/Sprites/Tree_AutumnBroadleaf.png";
        public const string TreeBirchPath           = "Assets/Art/Sprites/Tree_BirchSapling.png";
        public const string TreeHollowPath          = "Assets/Art/Sprites/Tree_WeatheredHollow.png";

        public const string FishingBobberPath     = "Assets/Art/Sprites/Prop_FishingBobber.png";
        public const string WaterSplashRipplePath = "Assets/Art/Sprites/FX_WaterSplashRipple_6f.png";
        public const string BiteAlertBadgePath    = "Assets/Art/Sprites/UI_BiteAlert_Exclamation.png";

        private const string MainScenePath = "Assets/Scenes/MainLakePrototype.unity";
        private const string SessionKey    = "StrandedAngler_GroundedNaturePolish_v36_AchievementsAndCompletedStoryDashboard";

        static DayBackgroundSceneApplier()
        {
            if (Application.isBatchMode) return;
            if (SessionState.GetBool(SessionKey, false)) return;

            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            EditorApplication.delayCall += TryRunPendingAutoApply;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += TryRunPendingAutoApply;
            }
        }

        private static void TryRunPendingAutoApply()
        {
            if (SessionState.GetBool(SessionKey, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;

            SessionState.SetBool(SessionKey, true);
            AutoApplyToMainSceneIfSafe();
        }

        private static void AutoApplyToMainSceneIfSafe()
        {
            if (!File.Exists(MainScenePath))
                return;

            Scene active = SceneManager.GetActiveScene();
            bool isMainOpen = string.Equals(active.path, MainScenePath, System.StringComparison.OrdinalIgnoreCase);
            bool isCleanUntitled = string.IsNullOrEmpty(active.path) && !active.isDirty;

            if (!isMainOpen && !isCleanUntitled)
                return;

            if (isCleanUntitled)
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            ApplyAllToActiveScene(saveScene: true);

            if (SceneView.lastActiveSceneView != null && !SceneView.lastActiveSceneView.in2DMode)
            {
                SceneView.lastActiveSceneView.in2DMode = true;
                SceneView.lastActiveSceneView.Repaint();
            }
        }

        [MenuItem("StrandedAngler/Attach Wide Weather Panoramas & Polish Dock + Bushes")]
        public static void AttachAndPolishMenuItem()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool(SessionKey, false);
                EditorApplication.isPlaying = false;
                Debug.Log("[StrandedAngler] Stopping Play Mode so changes can be saved to MainLakePrototype.unity...");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            bool isMainOpen = string.Equals(active.path, MainScenePath, System.StringComparison.OrdinalIgnoreCase);
            if (!isMainOpen && File.Exists(MainScenePath) && (Application.isBatchMode || (string.IsNullOrEmpty(active.path) && !active.isDirty)))
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            ApplyAllToActiveScene(saveScene: true);

            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.in2DMode = true;
                SceneView.lastActiveSceneView.Repaint();
            }
        }

        private static void ApplyAllToActiveScene(bool saveScene)
        {
            GameObject worldObj = GameObject.Find("World_2D_SideView");
            Transform worldRoot = worldObj != null ? worldObj.transform : null;
            Camera cam = Camera.main;

            AddOrUpdateDayBackground(worldRoot, cam);
            ApplyNaturalDockAndVegetationPolish(worldRoot);
            ApplyDetailedPlayerSprites();
            ApplyFishingBobberVfx(worldRoot);
            ApplyUnderwaterIndonesianFishAndUiIcons(worldRoot);
            ApplyInventoryAndHotbarSystem();

            // Re-apply active atmospheric palette so newly created bushes get matching weather tint
            WeatherPanoramaController pano = Object.FindAnyObjectByType<WeatherPanoramaController>();
            if (pano != null)
            {
                DayWeatherFSM fsm = Object.FindAnyObjectByType<DayWeatherFSM>();
                pano.SetSceneLinks(fsm, worldRoot);
            }

            Scene active = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(active);
            if (saveScene && !string.IsNullOrEmpty(active.path))
            {
                EditorSceneManager.SaveScene(active);
            }

            Debug.Log("[StrandedAngler] Updated dock, removed floating lake trees, replaced mini trees with bushes, and attached weather panoramas in " + active.path);
        }

        public static Sprite EnsureEnvironmentSprite(string assetPath)
        {
            return EnsureSingleSprite(assetPath, 100f, 4096, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
        }

        public static Sprite EnsureSingleSprite(
            string assetPath,
            float ppu,
            int maxSize,
            SpriteAlignment alignment,
            Vector2 pivot,
            bool fullRectTiled = false)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning("[StrandedAngler] Missing sprite texture: " + assetPath);
                return null;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);

                SpriteMeshType desiredMesh = fullRectTiled ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
                TextureWrapMode desiredWrapU = fullRectTiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

                bool needsReimport =
                    importer.textureType != TextureImporterType.Sprite ||
                    importer.spriteImportMode != SpriteImportMode.Single ||
                    Mathf.Abs(importer.spritePixelsPerUnit - ppu) > 0.01f ||
                    importer.filterMode != FilterMode.Point ||
                    importer.mipmapEnabled ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.maxTextureSize < maxSize ||
                    importer.wrapModeU != desiredWrapU ||
                    importer.wrapModeV != TextureWrapMode.Clamp ||
                    settings.spriteMeshType != desiredMesh ||
                    settings.spriteAlignment != (int)alignment ||
                    Vector2.Distance(settings.spritePivot, pivot) > 0.005f;

                if (needsReimport)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = ppu;
                    importer.filterMode = FilterMode.Point;
                    importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.maxTextureSize = maxSize;
                    importer.alphaIsTransparency = true;
                    importer.wrapModeU = desiredWrapU;
                    importer.wrapModeV = TextureWrapMode.Clamp;

                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = desiredMesh;
                    settings.spriteAlignment = (int)alignment;
                    settings.spritePivot = pivot;
                    importer.SetTextureSettings(settings);

                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Material EnsureWindSwayMaterial(
            string matPath,
            float trunkRigidHeight,
            float swayAmplitude,
            float rustleAmplitude,
            float swaySpeed,
            float phaseOffset,
            float receiveWeatherCaps)
        {
            Shader sh = Shader.Find("WildDrift/URP2D_WindSwaySprite");
            if (sh == null)
            {
                AssetDatabase.ImportAsset("Assets/Shaders/WildDrift_WindSway2D.shader", ImportAssetOptions.ForceSynchronousImport);
                sh = Shader.Find("WildDrift/URP2D_WindSwaySprite");
            }
            if (sh == null) return null;

            string dir = Path.GetDirectoryName(matPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }

            mat.SetFloat("_TrunkRigidHeight", trunkRigidHeight);
            mat.SetFloat("_SwayAmplitude", swayAmplitude);
            mat.SetFloat("_RustleAmplitude", rustleAmplitude);
            mat.SetFloat("_SwaySpeed", swaySpeed);
            mat.SetFloat("_PhaseOffset", phaseOffset);
            mat.SetFloat("_ReceiveWeatherCaps", receiveWeatherCaps);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static GameObject AddOrUpdateDayBackground(Transform worldRoot, Camera cam)
        {
            Sprite dayNormal     = EnsureEnvironmentSprite(DayNormalPath);
            Sprite autumn        = EnsureEnvironmentSprite(AutumnPath);
            Sprite snow          = EnsureEnvironmentSprite(SnowPath);
            Sprite rainstorm     = EnsureEnvironmentSprite(RainstormPath);
            Sprite creepyMoonlit = EnsureEnvironmentSprite(CreepyMoonlitPath);

            if (dayNormal == null && autumn == null) return null;

            GameObject oldBackdrop = GameObject.Find("BG_Day_Backdrop");
            if (oldBackdrop != null) Object.DestroyImmediate(oldBackdrop);

            GameObject bgObj = GameObject.Find("BG_Weather_Panorama");
            if (bgObj == null) bgObj = new GameObject("BG_Weather_Panorama");

            if (worldRoot != null && bgObj.transform.parent != worldRoot)
                bgObj.transform.SetParent(worldRoot, false);

            float camX = cam != null ? cam.transform.position.x : -6f;
            bgObj.transform.position = new Vector3(camX * 0.68f, 1.05f, 5f);
            bgObj.transform.localScale = new Vector3(1.50f, 1.50f, 1f);

            SpriteRenderer sr = bgObj.GetComponent<SpriteRenderer>();
            if (sr == null) sr = bgObj.AddComponent<SpriteRenderer>();
            sr.sprite = dayNormal != null ? dayNormal : autumn;
            sr.color = Color.white;
            sr.sortingOrder = -50;

            WeatherPanoramaController controller = bgObj.GetComponent<WeatherPanoramaController>();
            if (controller == null) controller = bgObj.AddComponent<WeatherPanoramaController>();

            DayWeatherFSM fsm = Object.FindAnyObjectByType<DayWeatherFSM>();

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("dayNormalSprite").objectReferenceValue = dayNormal;
            so.FindProperty("autumnSprite").objectReferenceValue = autumn;
            so.FindProperty("snowSprite").objectReferenceValue = snow;
            so.FindProperty("rainstormSprite").objectReferenceValue = rainstorm;
            so.FindProperty("creepyMoonlitSprite").objectReferenceValue = creepyMoonlit;
            so.FindProperty("dayWeatherFsm").objectReferenceValue = fsm;
            so.FindProperty("worldRoot").objectReferenceValue = worldRoot;
            so.FindProperty("parallaxFactor").floatValue = 0.68f;
            so.FindProperty("fixedY").floatValue = 1.05f;
            so.FindProperty("fixedZ").floatValue = 5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            controller.SetSprites(dayNormal, autumn, snow, rainstorm, creepyMoonlit);
            controller.SetSceneLinks(fsm, worldRoot);

            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
            }

            return bgObj;
        }

        public static void ApplyNaturalDockAndVegetationPolish(Transform worldRoot)
        {
            if (worldRoot == null) return;

            // 0. Ensure 4 shared URP 2D Wind & Weather Cap materials (Rigid-Trunk Lock + Snow/Sun-Rim Caps!)
            Material matTreeWind = EnsureWindSwayMaterial(
                "Assets/Art/Materials/Mat_TreeCanopyWind.mat",
                trunkRigidHeight: 0.44f, swayAmplitude: 0.105f, rustleAmplitude: 0.024f, swaySpeed: 1.32f, phaseOffset: 1.25f, receiveWeatherCaps: 1.0f);
            Material matBushWind = EnsureWindSwayMaterial(
                "Assets/Art/Materials/Mat_UndergrowthWind.mat",
                trunkRigidHeight: 0.22f, swayAmplitude: 0.065f, rustleAmplitude: 0.018f, swaySpeed: 1.65f, phaseOffset: 1.60f, receiveWeatherCaps: 1.0f);
            Material matUnderwaterSway = EnsureWindSwayMaterial(
                "Assets/Art/Materials/Mat_UnderwaterWeedSway.mat",
                trunkRigidHeight: 0.18f, swayAmplitude: 0.075f, rustleAmplitude: 0.020f, swaySpeed: 1.12f, phaseOffset: 1.40f, receiveWeatherCaps: 0.0f);
            Material matStaticTerrain = EnsureWindSwayMaterial(
                "Assets/Art/Materials/Mat_StaticWeatherTerrain.mat",
                trunkRigidHeight: 1.00f, swayAmplitude: 0.000f, rustleAmplitude: 0.000f, swaySpeed: 0.00f, phaseOffset: 0.00f, receiveWeatherCaps: 1.0f);

            AssetDatabase.SaveAssets();

            // 1. Import continuous 44-PPU geological terrain & contoured water sprites
            Sprite forestGroundTile = EnsureSingleSprite(ForestGroundTilePath,  44f, 1024, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), fullRectTiled: true);
            Sprite shoreSlopeSpr    = EnsureSingleSprite(ShoreSlopePath,        44f, 1024, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), fullRectTiled: false);
            Sprite lakebedTile      = EnsureSingleSprite(UnderwaterLakebedPath, 44f, 1024, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), fullRectTiled: true);
            Sprite waterShoreSpr    = EnsureSingleSprite(WaterShoreTransPath,   44f, 1024, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), fullRectTiled: false);
            Sprite waterDeepTile    = EnsureSingleSprite(WaterDeepTilePath,     44f, 1024, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), fullRectTiled: true);

            // Exact 1/44th-texel-aligned world coordinates:
            // Strip height = 186/44 = 4.2272727f; centerY = -146/44 = -3.3181818f -> grass sole at -1.5000f, water surface at -2.2500f!
            const float stripH      = 186f / 44f;
            const float stripCenterY = -146f / 44f;
            const float forestWidth = 10f * (256f / 44f); // Exact 10 integer repeats: -47.363636 .. +10.818182
            const float forestCenterX = -804f / 44f;
            const float shoreCenterX  =  668f / 44f;      // +10.818182 .. +19.545455 (384/44 = 8.727273 wide)
            const float lakeWidth   =  7f * (256f / 44f); // Exact 7 integer repeats: +19.545455 .. +60.272727
            const float lakeCenterX   = 1756f / 44f;

            // 1a. Seamless Layered Forest Ground (replaces flat brown box Ground_AutumnShore & Ground_TopMoss!)
            Transform groundT = EnsureChildObject(worldRoot, "Ground_AutumnShore");
            groundT.localPosition = new Vector3(forestCenterX, stripCenterY, 0f);
            groundT.localScale = Vector3.one;
            SpriteRenderer groundSr = EnsureSpriteRenderer(groundT.gameObject);
            if (forestGroundTile != null)
            {
                groundSr.sprite = forestGroundTile;
                groundSr.drawMode = SpriteDrawMode.Tiled;
                groundSr.tileMode = SpriteTileMode.Continuous;
                groundSr.size = new Vector2(forestWidth, stripH);
                groundSr.color = Color.white;
                groundSr.sortingOrder = -5;
                if (matStaticTerrain != null) groundSr.sharedMaterial = matStaticTerrain;
            }

            Transform topMoss = worldRoot.Find("Ground_TopMoss");
            if (topMoss != null) topMoss.gameObject.SetActive(false);

            // Deep dark bedrock skirt below y = -5.43 so tall aspect ratios never reveal camera clear color below soil
            Sprite whiteBox = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/PlaceholderWhite.png");
            if (whiteBox != null)
            {
                Transform skirtT = EnsureChildObject(worldRoot, "Ground_DeepBedrockSkirt");
                skirtT.localPosition = new Vector3(6f, -7.25f, 0f);
                skirtT.localScale = new Vector3(116f, 3.7f, 1f);
                SpriteRenderer skirtSr = EnsureSpriteRenderer(skirtT.gameObject);
                skirtSr.drawMode = SpriteDrawMode.Simple;
                skirtSr.sprite = whiteBox;
                skirtSr.color = new Color(0.12f, 0.10f, 0.11f, 1f);
                skirtSr.sortingOrder = -9;
            }

            // 1b. Natural Sloped Rocky/Mossy Shoreline Bank & Seamless Underwater Lakebed Floor (ZERO 90-degree cut!)
            Transform shoreSlopeT = EnsureChildObject(worldRoot, "Shore_NaturalBankSlope");
            shoreSlopeT.localPosition = new Vector3(shoreCenterX, stripCenterY, 0f);
            shoreSlopeT.localScale = Vector3.one;
            SpriteRenderer shoreSlopeSr = EnsureSpriteRenderer(shoreSlopeT.gameObject);
            if (shoreSlopeSpr != null)
            {
                shoreSlopeSr.drawMode = SpriteDrawMode.Simple;
                shoreSlopeSr.sprite = shoreSlopeSpr;
                shoreSlopeSr.color = Color.white;
                shoreSlopeSr.sortingOrder = -8;
                if (matStaticTerrain != null) shoreSlopeSr.sharedMaterial = matStaticTerrain;
            }

            Transform lakebedT = EnsureChildObject(worldRoot, "Lakebed_UnderwaterFloor");
            lakebedT.localPosition = new Vector3(lakeCenterX, stripCenterY, 0f);
            lakebedT.localScale = Vector3.one;
            SpriteRenderer lakebedSr = EnsureSpriteRenderer(lakebedT.gameObject);
            if (lakebedTile != null)
            {
                lakebedSr.sprite = lakebedTile;
                lakebedSr.drawMode = SpriteDrawMode.Tiled;
                lakebedSr.tileMode = SpriteTileMode.Continuous;
                lakebedSr.size = new Vector2(lakeWidth, stripH);
                lakebedSr.color = new Color(0.84f, 0.93f, 0.97f, 1f);
                lakebedSr.sortingOrder = -8;
            }

            // 1c. Detailed Wooden Pier planted over grassy crest & down into sloped rocky bank
            Sprite pierSprite = EnsureSingleSprite(WoodenPierPath, 32f, 1024, SpriteAlignment.Custom, new Vector2(0.5f, 136f / 192f));
            Transform pierT = worldRoot.Find("Pier_Wood");
            if (pierT != null && pierSprite != null)
            {
                pierT.localPosition = new Vector3(22f, -1.50f, 0f);
                pierT.localScale = Vector3.one;
                SpriteRenderer pierSr = EnsureSpriteRenderer(pierT.gameObject);
                pierSr.drawMode = SpriteDrawMode.Simple;
                pierSr.sprite = pierSprite;
                pierSr.color = Color.white;
                pierSr.sortingOrder = -3;
                if (matStaticTerrain != null) pierSr.sharedMaterial = matStaticTerrain;
            }

            // 1d. Contour-Fitted Translucent Graded Water Volume + Shoreline Lapping Foam
            Transform waterShoreT = EnsureChildObject(worldRoot, "Water_ShoreTransition");
            waterShoreT.localPosition = new Vector3(shoreCenterX, stripCenterY, 0f);
            waterShoreT.localScale = Vector3.one;
            SpriteRenderer waterShoreSr = EnsureSpriteRenderer(waterShoreT.gameObject);
            if (waterShoreSpr != null)
            {
                waterShoreSr.drawMode = SpriteDrawMode.Simple;
                waterShoreSr.sprite = waterShoreSpr;
                waterShoreSr.color = Color.white;
                waterShoreSr.sortingOrder = -2;
            }

            Transform lakeWater = EnsureChildObject(worldRoot, "Lake_Water");
            lakeWater.localPosition = new Vector3(lakeCenterX, stripCenterY, 0f);
            lakeWater.localScale = Vector3.one;
            SpriteRenderer deepWaterSr = EnsureSpriteRenderer(lakeWater.gameObject);
            if (waterDeepTile != null)
            {
                deepWaterSr.sprite = waterDeepTile;
                deepWaterSr.drawMode = SpriteDrawMode.Tiled;
                deepWaterSr.tileMode = SpriteTileMode.Continuous;
                deepWaterSr.size = new Vector2(lakeWidth, stripH);
                deepWaterSr.color = Color.white;
                deepWaterSr.sortingOrder = -2;
            }

            Transform lakeSurface = worldRoot.Find("Lake_Surface");
            if (lakeSurface != null) lakeSurface.gameObject.SetActive(false);

            // 1e. Underwater Aquatic Plants & Submerged Mossy River Stones along Slope & Lakebed
            Sprite uwTall   = EnsureSingleSprite(UnderwaterWeedTallPath, 44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite uwFern   = EnsureSingleSprite(UnderwaterWeedFernPath, 44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite uwStones = EnsureSingleSprite(UnderwaterStonesPath,   44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            PopulateUnderwaterFlora(worldRoot, uwTall, uwFern, uwStones, matUnderwaterSway);

            // 2. Import 4 Distinct Woodland Tree Species & 6 Undergrowth Varieties
            Sprite treePine   = EnsureSingleSprite(TreeTallPinePath,      44f, 1024, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite treeBroad  = EnsureSingleSprite(TreeBroadleafPath,     44f, 1024, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite treeBirch  = EnsureSingleSprite(TreeBirchPath,         44f, 1024, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite treeHollow = EnsureSingleSprite(TreeHollowPath,        44f, 1024, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite[] treeSpecies = new[] { treePine, treeBroad, treeBirch, treeHollow }.Where(s => s != null).ToArray();

            Sprite bushRegular = EnsureSingleSprite(BushRegularPath,       32f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite bushWide    = EnsureSingleSprite(BushWidePath,          32f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite bushFern    = EnsureSingleSprite(BushFernPath,          44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite bushBerry   = EnsureSingleSprite(BushWildBerryPath,     44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite bushBoulder = EnsureSingleSprite(BushMossyBoulderPath,  44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite bushReeds   = EnsureSingleSprite(BushLakesideReedsPath, 44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite[] forestBushes = new[] { bushFern, bushBerry, bushBoulder, bushRegular, bushWide }.Where(s => s != null).ToArray();

            // 3. Upgrade Far, Mid, Near, and Foreground vegetation (0% trunk-dancing animators, rich natural variety!)
            Transform farForest  = worldRoot.Find("Parallax_Far_Forest");
            Transform midForest  = worldRoot.Find("Parallax_Mid_Forest");
            Transform nearForest = worldRoot.Find("Near_Forest");
            Transform foreLayer  = worldRoot.Find("Parallax_Foreground");

            PruneChildrenPastX(farForest, -2.5f);
            PruneChildrenPastX(midForest,  7.5f);
            PruneChildrenPastX(nearForest, 11.8f);
            PruneChildrenPastX(foreLayer,  13.2f);

            UpgradeLayerTreesAndUndergrowth(farForest,  treeSpecies, forestBushes, matTreeWind, matBushWind, isForegroundOnly: false, seed: 4101);
            UpgradeLayerTreesAndUndergrowth(midForest,  treeSpecies, forestBushes, matTreeWind, matBushWind, isForegroundOnly: false, seed: 4202);
            UpgradeLayerTreesAndUndergrowth(nearForest, treeSpecies, forestBushes, matTreeWind, matBushWind, isForegroundOnly: false, seed: 4303, groundPlanting: true);

            // Remove the old stacked shoreline props before curating a clean, breathable pier entrance.
            foreach (string oldName in new[] { "Bush_Shore_Left", "Bush_Shore_Edge", "Reeds_Shore_Upper", "Reeds_Shore_Water", "Reeds_Behind_Pier", "Fern_Shore_Accent", "Boulder_Shore_Accent" })
            {
                Transform stale = nearForest != null ? nearForest.Find(oldName) : null;
                if (stale != null) Object.DestroyImmediate(stale.gameObject);
            }

            if (foreLayer != null)
            {
                PruneChildrenInRangeX(foreLayer, -22.5f, -8.5f); // Keep Camper Van & Campfire clearly visible
                PruneChildrenInRangeX(foreLayer,   2.8f,  7.2f); // Keep Mysterious Wanderer clearly visible
                UpgradeLayerTreesAndUndergrowth(foreLayer, treeSpecies, forestBushes, matTreeWind, matBushWind, isForegroundOnly: true, seed: 4404, groundPlanting: true);
            }

            // Natural spacing: >= 3.6 units of open grass between bushes, nothing at all around the pier entrance (x 10.4 .. 16.4).
            EnforceBushSpacing(nearForest, 3.6f, 10.4f, 16.4f);
            EnforceBushSpacing(foreLayer,  4.4f, 10.4f, 16.4f);

            if (nearForest != null)
            {
                // Two small grounded accents on the land side only (wide open grass between them and the first pier post)
                EnsureStyledProp(nearForest, "Fern_Shore_Accent",    bushFern != null ? bushFern : bushRegular,
                    new Vector3(8.2f, GroundedBushY, 0f),  new Vector3(0.95f, 0.95f, 1f), GroundedBushSort, false, matBushWind);
                EnsureStyledProp(nearForest, "Boulder_Shore_Accent", bushBoulder != null ? bushBoulder : bushWide,
                    new Vector3(11.5f, GroundedBushY, 0f), new Vector3(0.85f, 0.85f, 1f), GroundedBushSort, true,  matBushWind);

                // Lakeside reeds rooted in the shallow shelf BEHIND the pier frame (sorting -4 < pier -3), never on top of the planks.
                EnsureStyledProp(nearForest, "Reeds_Behind_Pier",    bushReeds,
                    new Vector3(15.1f, -2.22f, 0f),        new Vector3(0.80f, 0.80f, 1f), -4, false, matBushWind);
            }

            // 4. Attach & wire NatureAtmosphereSystem_2D (Sunbeams, Rim-Light, Falling Leaves, Rain+Splashes, Snow Caps!)
            Transform atmoT = EnsureChildObject(worldRoot, "NatureAtmosphereSystem_2D");
            atmoT.localPosition = Vector3.zero;
            atmoT.localRotation = Quaternion.identity;
            atmoT.localScale = Vector3.one;
            NatureAtmosphereController2D atmoCtrl = atmoT.GetComponent<NatureAtmosphereController2D>();
            if (atmoCtrl == null) atmoCtrl = atmoT.gameObject.AddComponent<NatureAtmosphereController2D>();

            SerializedObject soAtmo = new SerializedObject(atmoCtrl);
            SerializedProperty pFsm = soAtmo.FindProperty("dayWeatherFsm");
            SerializedProperty pPano = soAtmo.FindProperty("panoramaController");
            SerializedProperty pSw = soAtmo.FindProperty("shoreWaterRenderer");
            SerializedProperty pDw = soAtmo.FindProperty("deepWaterRenderer");
            SerializedProperty pWlX = soAtmo.FindProperty("waterlineX");
            SerializedProperty pWsY = soAtmo.FindProperty("waterSurfaceY");
            if (pFsm != null) pFsm.objectReferenceValue = Object.FindAnyObjectByType<DayWeatherFSM>();
            if (pPano != null) pPano.objectReferenceValue = Object.FindAnyObjectByType<WeatherPanoramaController>();
            if (pSw != null) pSw.objectReferenceValue = waterShoreSr;
            if (pDw != null) pDw.objectReferenceValue = deepWaterSr;
            if (pWlX != null) pWlX.floatValue = 14.86f;
            if (pWsY != null) pWsY.floatValue = -2.25f;
            soAtmo.ApplyModifiedPropertiesWithoutUndo();

            // 5. Keep dock fishing zone & Campfire/Van props cleanly synced
            MoveFishingCastZoneToDockEnd();
            ApplyCampfireAndVanProps(worldRoot);
        }

        private static Transform EnsureChildObject(Transform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            if (existing != null)
            {
                existing.gameObject.SetActive(true);
                return existing;
            }
            GameObject go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static SpriteRenderer EnsureSpriteRenderer(GameObject go)
        {
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            return sr;
        }

        private static void PopulateUnderwaterFlora(Transform worldRoot, Sprite uwTall, Sprite uwFern, Sprite uwStones, Material uwMat)
        {
            if (worldRoot == null) return;
            Transform root = EnsureChildObject(worldRoot, "Underwater_Flora_Root");
            root.localPosition = Vector3.zero;
            root.localScale = Vector3.one;

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(root.GetChild(i).gameObject);
            }

            var placements = new (string name, Sprite spr, float x, float y, float scale, bool flip)[]
            {
                ("UW_SlopeStones_01", uwStones, 16.45f, -3.38f, 0.88f, false),
                ("UW_SlopeFern_02",   uwFern,   18.05f, -4.02f, 0.86f, false),
                ("UW_SlopeStones_03", uwStones, 19.30f, -4.22f, 0.94f, true),
                ("UW_WeedTall_04",    uwTall,   20.85f, -4.24f, 0.92f, false),
                ("UW_Stones_05",      uwStones, 22.90f, -4.25f, 0.96f, false),
                ("UW_WeedFern_06",    uwFern,   25.10f, -4.24f, 0.95f, true),
                ("UW_WeedTall_07",    uwTall,   27.45f, -4.24f, 1.00f, true),
                ("UW_Stones_08",      uwStones, 29.80f, -4.25f, 0.92f, true),
                ("UW_WeedFern_09",    uwFern,   32.40f, -4.24f, 0.90f, false),
                ("UW_WeedTall_10",    uwTall,   35.60f, -4.24f, 0.96f, false),
                ("UW_Stones_11",      uwStones, 38.80f, -4.25f, 0.94f, false),
                ("UW_WeedFern_12",    uwFern,   42.10f, -4.24f, 0.92f, true),
            };

            foreach (var p in placements)
            {
                if (p.spr == null) continue;
                EnsureStyledProp(root, p.name, p.spr, new Vector3(p.x, p.y, 0f), new Vector3(p.scale, p.scale, 1f), -7, p.flip, uwMat);
            }
        }

        // Grass-tucking constants: Ground_AutumnShore sits at sortingOrder -5 and its solid turf line is y = -1.50,
        // so planting roots at y ~ -1.60 with sortingOrder < -5 lets the wild grass blades grow IN FRONT of every root base.
        private const float GroundedBushY  = -1.60f;
        private const float GroundedTreeY  = -1.60f;
        private const int   GroundedBushSort = -6;
        private const int   GroundedTreeSortBase = -8;

        private static void EnforceBushSpacing(Transform layer, float minGap, float exclusionMinX, float exclusionMaxX)
        {
            if (layer == null) return;
            var bushes = new List<Transform>();
            for (int i = 0; i < layer.childCount; i++)
            {
                Transform c = layer.GetChild(i);
                if (c.name.StartsWith("Bush_Near_") || c.name.StartsWith("Bush_Fore_")) bushes.Add(c);
            }
            bushes.Sort((a, b) => a.localPosition.x.CompareTo(b.localPosition.x));

            var toDelete = new List<GameObject>();
            float lastKeptX = float.NegativeInfinity;
            foreach (Transform b in bushes)
            {
                float x = b.localPosition.x;
                if (x >= exclusionMinX && x <= exclusionMaxX) { toDelete.Add(b.gameObject); continue; }
                if (x - lastKeptX < minGap) { toDelete.Add(b.gameObject); continue; }
                lastKeptX = x;
            }
            foreach (GameObject go in toDelete) Object.DestroyImmediate(go);
        }

        private static void UpgradeLayerTreesAndUndergrowth(
            Transform layer,
            Sprite[] treeSpecies,
            Sprite[] bushSpecies,
            Material treeMat,
            Material bushMat,
            bool isForegroundOnly,
            int seed,
            bool groundPlanting = false)
        {
            if (layer == null) return;
            var rng = new System.Random(seed);

            for (int i = 0; i < layer.childCount; i++)
            {
                Transform child = layer.GetChild(i);
                if (child.name.StartsWith("Bush_Shore_") || child.name.StartsWith("Reeds_Shore_")) continue;

                // Strip old 6-frame trunk-dancing PixelSpriteAnimator from EVERY tree & bush!
                PixelSpriteAnimator oldAnim = child.GetComponent<PixelSpriteAnimator>();
                if (oldAnim != null) Object.DestroyImmediate(oldAnim);

                SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
                if (sr == null) continue;

                bool treatAsBush = isForegroundOnly || child.name.StartsWith("Bush_") || child.localScale.y < 0.72f;
                if (treatAsBush)
                {
                    if (bushSpecies == null || bushSpecies.Length == 0) continue;
                    Sprite chosenBush = bushSpecies[(i + rng.Next(0, 2)) % bushSpecies.Length];
                    sr.sprite = chosenBush;
                    sr.flipX = rng.NextDouble() < 0.5;
                    if (bushMat != null) sr.sharedMaterial = bushMat;

                    // Prop_ForestBush_* are 32 PPU (wider in units), while new 44-PPU bushes look crisp around 0.85..1.12 scale
                    bool isLegacy32Ppu = (chosenBush.pixelsPerUnit < 36f);
                    float baseScale = isLegacy32Ppu
                        ? Mathf.Lerp(0.42f, 0.62f, (float)rng.NextDouble())
                        : Mathf.Lerp(0.84f, 1.12f, (float)rng.NextDouble());

                    Vector3 pos = child.localPosition;
                    if (groundPlanting)
                    {
                        // Root base sinks ~0.1 unit into the turf; blades of Ground_AutumnShore (sorting -5) overlap the base.
                        pos.y = GroundedBushY + ((float)rng.NextDouble() - 0.5f) * 0.05f;
                        sr.sortingOrder = GroundedBushSort;
                    }
                    else
                    {
                        pos.y = (isForegroundOnly ? -1.55f : -1.52f) + ((float)rng.NextDouble() - 0.5f) * 0.04f;
                    }
                    child.localPosition = pos;
                    child.localScale = new Vector3(baseScale * Mathf.Lerp(0.94f, 1.10f, (float)rng.NextDouble()), baseScale, 1f);
                    child.name = (isForegroundOnly ? "Bush_Fore_" : "Bush_Near_") + i.ToString("00");
                }
                else
                {
                    if (treeSpecies == null || treeSpecies.Length == 0) continue;
                    // Organic woodland species mix: TallPine, AutumnBroadleaf, BirchSapling, WeatheredHollow
                    Sprite chosenTree = treeSpecies[(i * 3 + seed) % treeSpecies.Length];
                    sr.sprite = chosenTree;
                    sr.flipX = rng.NextDouble() < 0.5;
                    if (treeMat != null) sr.sharedMaterial = treeMat;

                    float scY = Mathf.Lerp(0.86f, 1.16f, (float)rng.NextDouble());
                    float scX = scY * Mathf.Lerp(0.94f, 1.08f, (float)rng.NextDouble());
                    Vector3 pos = child.localPosition;
                    if (groundPlanting)
                    {
                        pos.y = GroundedTreeY + ((float)rng.NextDouble() - 0.5f) * 0.04f;
                        sr.sortingOrder = GroundedTreeSortBase - (i % 2); // always behind the grass blades (-5) and the grounded bushes (-6)
                    }
                    else
                    {
                        pos.y = -1.53f + ((float)rng.NextDouble() - 0.5f) * 0.05f;
                    }
                    child.localPosition = pos;
                    child.localScale = new Vector3(scX, scY, 1f);
                    child.name = "Tree_Woodland_" + i.ToString("00");
                }
            }
        }

        private static void EnsureStyledProp(
            Transform parent,
            string name,
            Sprite spr,
            Vector3 pos,
            Vector3 scale,
            int sortOrder,
            bool flipX,
            Material sharedMat)
        {
            if (parent == null || spr == null) return;
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name);
            if (existing == null) go.transform.SetParent(parent, false);
            go.SetActive(true);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;

            PixelSpriteAnimator anim = go.GetComponent<PixelSpriteAnimator>();
            if (anim != null) Object.DestroyImmediate(anim);

            SpriteRenderer sr = EnsureSpriteRenderer(go);
            sr.drawMode = SpriteDrawMode.Simple;
            sr.sprite = spr;
            sr.flipX = flipX;
            sr.color = Color.white;
            sr.sortingOrder = sortOrder;
            if (sharedMat != null) sr.sharedMaterial = sharedMat;
        }

        private static void PruneChildrenInRangeX(Transform layer, float minX, float maxX)
        {
            if (layer == null) return;
            var toDelete = new List<GameObject>();
            for (int i = 0; i < layer.childCount; i++)
            {
                Transform child = layer.GetChild(i);
                if (child.localPosition.x >= minX && child.localPosition.x <= maxX)
                    toDelete.Add(child.gameObject);
            }
            foreach (GameObject go in toDelete) Object.DestroyImmediate(go);
        }

        private static void PruneChildrenPastX(Transform layer, float maxAllowedX)
        {
            if (layer == null) return;
            var toDelete = new List<GameObject>();
            for (int i = 0; i < layer.childCount; i++)
            {
                Transform child = layer.GetChild(i);
                if (child.localPosition.x > maxAllowedX)
                {
                    toDelete.Add(child.gameObject);
                }
            }
            foreach (GameObject go in toDelete)
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void MoveFishingCastZoneToDockEnd()
        {
            GameController gc = Object.FindAnyObjectByType<GameController>();
            if (gc != null)
            {
                SerializedObject soGc = new SerializedObject(gc);
                SerializedProperty pierMin = soGc.FindProperty("pierZoneMinX");
                if (pierMin != null)
                {
                    pierMin.floatValue = 25.0f;
                    soGc.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            foreach (ProximityPrompt2D prompt in Object.FindObjectsByType<ProximityPrompt2D>(FindObjectsInactive.Include))
            {
                if (prompt.gameObject.name == "Prompt_Pier")
                {
                    SerializedObject soP = new SerializedObject(prompt);
                    SerializedProperty wp = soP.FindProperty("worldPosition");
                    SerializedProperty minX = soP.FindProperty("triggerMinX");
                    SerializedProperty maxX = soP.FindProperty("triggerMaxX");
                    SerializedProperty attachSide = soP.FindProperty("attachToPlayerSide");
                    SerializedProperty prefRight = soP.FindProperty("preferRightSide");
                    SerializedProperty sideX = soP.FindProperty("sideHorizontalOffset");
                    SerializedProperty sideY = soP.FindProperty("sideChestHeightOffset");
                    if (wp != null) wp.vector3Value = new Vector3(30.4f, -1.5f, 0f);
                    if (minX != null) minX.floatValue = 25.0f;
                    if (maxX != null) maxX.floatValue = 32f;
                    if (attachSide != null) attachSide.boolValue = true;
                    if (prefRight != null) prefRight.boolValue = true;
                    if (sideX != null) sideX.floatValue = 2.45f;
                    if (sideY != null) sideY.floatValue = 1.25f;
                    soP.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        public static void ApplyDetailedPlayerSprites()
        {
            PlayerController2D playerCtrl = Object.FindAnyObjectByType<PlayerController2D>();
            if (playerCtrl == null) return;

            const float playerPpu = 44f;
            Sprite[] idle     = SlicePlayerSheet("Assets/Art/Sprites/Player_Idle_10f_128x128.png", 128, 128, 10, playerPpu);
            Sprite[] walk     = SlicePlayerSheet("Assets/Art/Sprites/Player_Walk_24f_128x128.png", 128, 128, 24, playerPpu);
            Sprite[] run      = SlicePlayerSheet("Assets/Art/Sprites/Player_Run_12f_128x128.png", 128, 128, 12, playerPpu);
            Sprite[] runTrans = SlicePlayerSheet("Assets/Art/Sprites/Player_RunTransitions_8f_128x128.png", 128, 128, 8, playerPpu);
            Sprite[] jump     = SlicePlayerSheet("Assets/Art/Sprites/Player_Jump_6f_128x128.png", 128, 128, 6, playerPpu);
            Sprite[] crouch   = SlicePlayerSheet("Assets/Art/Sprites/Player_Crouch_6f_128x128.png", 128, 128, 6, playerPpu);
            Sprite[] fish     = SlicePlayerSheet("Assets/Art/Sprites/Player_FishCastReel_12f_128x128.png", 128, 128, 12, playerPpu);
            Sprite[] heal     = SlicePlayerSheet("Assets/Art/Sprites/Player_UpgradeHeal_8f_128x128.png", 128, 128, 8, playerPpu);

            SerializedObject soCtrl = new SerializedObject(playerCtrl);
            AssignSpriteArray(soCtrl, "idleFrames", idle);
            AssignSpriteArray(soCtrl, "walkFrames", walk);
            AssignSpriteArray(soCtrl, "runFrames", run);
            AssignSpriteArray(soCtrl, "runTransitionFrames", runTrans);
            AssignSpriteArray(soCtrl, "jumpFrames", jump);
            AssignSpriteArray(soCtrl, "crouchFrames", crouch);
            AssignSpriteArray(soCtrl, "fishCastReelFrames", fish);
            AssignSpriteArray(soCtrl, "upgradeHealFrames", heal);
            soCtrl.ApplyModifiedPropertiesWithoutUndo();

            SpriteRenderer sr = playerCtrl.GetComponent<SpriteRenderer>();
            if (sr != null && idle.Length > 0) sr.sprite = idle[0];

            PixelSpriteAnimator anim = playerCtrl.GetComponent<PixelSpriteAnimator>();
            if (anim != null && idle.Length > 0)
            {
                SerializedObject soAnim = new SerializedObject(anim);
                AssignSpriteArray(soAnim, "frames", idle);
                SerializedProperty fpsProp = soAnim.FindProperty("framesPerSecond");
                if (fpsProp != null) fpsProp.floatValue = 9f;
                soAnim.ApplyModifiedPropertiesWithoutUndo();
            }

            Debug.Log("[StrandedAngler] Applied detailed 10f Idle, 24f Walk, 8f Run, 6f Jump, 6f Crouch, 8f Fish & 8f Heal sheets to Player_Angler!");
        }

        private static Sprite[] SlicePlayerSheet(
            string assetPath,
            int cellW,
            int cellH,
            int count,
            float ppu,
            SpriteAlignment alignment = SpriteAlignment.BottomCenter,
            Vector2? customPivot = null)
        {
            if (!File.Exists(assetPath)) return System.Array.Empty<Sprite>();

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return System.Array.Empty<Sprite>();

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            Vector2 resolvedPivot = customPivot ?? new Vector2(0.5f, 0f);
            var rects = new List<SpriteRect>(count);
            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            for (int i = 0; i < count; i++)
            {
                rects.Add(new SpriteRect
                {
                    name = baseName + "_" + i,
                    spriteID = GUID.Generate(),
                    rect = new Rect(i * cellW, 0, cellW, cellH),
                    alignment = alignment,
                    pivot = resolvedPivot
                });
            }

            dataProvider.SetSpriteRects(rects.ToArray());
            var nameProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameProvider != null)
            {
                nameProvider.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            }
            dataProvider.Apply();
            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .ToArray();
        }

        private static void AssignSpriteArray(SerializedObject so, string propName, Sprite[] sprites)
        {
            if (sprites == null || sprites.Length == 0) return;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = sprites.Length;
                for (int i = 0; i < sprites.Length; i++)
                {
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
                }
            }
        }

        public static void ApplyCampfireAndVanProps(Transform worldRoot)
        {
            if (worldRoot == null) return;

            // 1. Detailed PPT Camper Van (Classic Cozy + Horror Lantern skin wired to CustomizationManager!)
            Sprite vanCozy   = EnsureSingleSprite("Assets/Art/Sprites/Prop_Van_Classic_Cozy.png", 44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite vanHorror = EnsureSingleSprite("Assets/Art/Sprites/Prop_Van_Horror_Skin.png",  44f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));

            Transform vanT = worldRoot.Find("CamperVan_Broken");
            if (vanT != null && vanCozy != null)
            {
                vanT.localPosition = new Vector3(-17.5f, -1.55f, 0f);
                vanT.localScale = Vector3.one; // Exact ~5.84 x 3.38 world units, tires resting on y = -1.52!
                SpriteRenderer vanSr = vanT.GetComponent<SpriteRenderer>();
                if (vanSr == null) vanSr = vanT.gameObject.AddComponent<SpriteRenderer>();
                vanSr.sprite = vanCozy;
                vanSr.color = Color.white;
                vanSr.sortingOrder = -1;

                if (vanT.GetComponent<BrokenVanSmoke2D>() == null)
                {
                    vanT.gameObject.AddComponent<BrokenVanSmoke2D>();
                }

                // 1b. Fallen Pine Tree Roadblock resting right behind the rear of the broken Camper Van (Story Mode!)
                Sprite fallenTreeSp = EnsureSingleSprite("Assets/Art/Sprites/Prop_FallenTree_Roadblock.png", 56f, 1024, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
                if (fallenTreeSp != null)
                {
                    Transform treeBlockT = EnsureChildObject(worldRoot, "Prop_FallenTree_Roadblock");
                    treeBlockT.localPosition = new Vector3(-23.0f, -1.58f, 0f);
                    treeBlockT.localScale = Vector3.one;
                    SpriteRenderer treeBlockSr = EnsureSpriteRenderer(treeBlockT.gameObject);
                    treeBlockSr.sprite = fallenTreeSp;
                    treeBlockSr.color = Color.white;
                    treeBlockSr.sortingOrder = 0;
                }

                CustomizationManager customizer = Object.FindAnyObjectByType<CustomizationManager>();
                if (customizer != null)
                {
                    SerializedObject soCm = new SerializedObject(customizer);
                    SerializedProperty bodyProp = soCm.FindProperty("vanBodyRenderer");
                    if (bodyProp != null) bodyProp.objectReferenceValue = vanSr;

                    var vanSkins = new List<Sprite> { vanCozy };
                    if (vanHorror != null) vanSkins.Add(vanHorror);
                    AssignSpriteArray(soCm, "vanSkinSprites", vanSkins.ToArray());
                    soCm.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 2. Realistic 6-frame animated pixel-art Campfire (replaces flat square placeholder logs & flames!)
            Sprite[] fireFrames = SlicePlayerSheet("Assets/Art/Sprites/Prop_Campfire_6f_128x128.png", 128, 128, 6, 68f);
            Transform fireT = worldRoot.Find("Campfire");
            if (fireT != null && fireFrames.Length > 0)
            {
                // Remove old boxy placeholder log & flame rectangles
                for (int i = fireT.childCount - 1; i >= 0; i--)
                {
                    Transform child = fireT.GetChild(i);
                    if (child.name.StartsWith("Log_") || child.name.StartsWith("Flame_"))
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                fireT.localPosition = new Vector3(-12.2f, -1.56f, 0f);
                fireT.localScale = Vector3.one;

                SpriteRenderer fireSr = fireT.GetComponent<SpriteRenderer>();
                if (fireSr == null) fireSr = fireT.gameObject.AddComponent<SpriteRenderer>();
                fireSr.sprite = fireFrames[0];
                fireSr.color = Color.white;
                fireSr.sortingOrder = 0;

                PixelSpriteAnimator fireAnim = fireT.GetComponent<PixelSpriteAnimator>();
                if (fireAnim == null) fireAnim = fireT.gameObject.AddComponent<PixelSpriteAnimator>();
                SerializedObject soAnim = new SerializedObject(fireAnim);
                AssignSpriteArray(soAnim, "frames", fireFrames);
                SerializedProperty fps = soAnim.FindProperty("framesPerSecond");
                if (fps != null) fps.floatValue = 10f;
                soAnim.ApplyModifiedPropertiesWithoutUndo();

                // Keep CampfireFlicker's soft warm pulsing radial glow behind the pixel-art fire!
                CampfireFlicker flicker = fireT.GetComponent<CampfireFlicker>();
                if (flicker != null)
                {
                    SerializedObject soFlick = new SerializedObject(flicker);
                    SerializedProperty flamesProp = soFlick.FindProperty("flames");
                    if (flamesProp != null && flamesProp.isArray) flamesProp.arraySize = 0;
                    SerializedProperty glowScaleProp = soFlick.FindProperty("glowScale");
                    if (glowScaleProp != null) glowScaleProp.floatValue = 4.2f;
                    SerializedProperty glowOffsetProp = soFlick.FindProperty("glowLocalOffset");
                    if (glowOffsetProp != null) glowOffsetProp.vector3Value = new Vector3(0f, 0.72f, 0f);
                    soFlick.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Lift "[E] Rest Until Next Day" prompt cleanly above the camper van roof
            foreach (ProximityPrompt2D prompt in Object.FindObjectsByType<ProximityPrompt2D>(FindObjectsInactive.Include))
            {
                if (prompt.gameObject.name == "Prompt_Campfire")
                {
                    SerializedObject soP = new SerializedObject(prompt);
                    SerializedProperty wp = soP.FindProperty("worldPosition");
                    SerializedProperty wo = soP.FindProperty("worldOffset");
                    if (wp != null) wp.vector3Value = new Vector3(-15.0f, -1.5f, 0f);
                    if (wo != null) wo.vector3Value = new Vector3(0f, 3.65f, 0f);
                    soP.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            Debug.Log("[StrandedAngler] Applied animated pixel-art Campfire and PPT Camper Van skins!");
        }

        [MenuItem("StrandedAngler/Apply Fishing Bobber & Bite Alert VFX")]
        public static void ApplyFishingBobberMenuItem()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool(SessionKey, false);
                EditorApplication.isPlaying = false;
                Debug.Log("[StrandedAngler] Stopping Play Mode so Fishing Bobber VFX can be saved to MainLakePrototype.unity...");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            bool isMainOpen = string.Equals(active.path, MainScenePath, System.StringComparison.OrdinalIgnoreCase);
            if (!isMainOpen && File.Exists(MainScenePath) && (Application.isBatchMode || (string.IsNullOrEmpty(active.path) && !active.isDirty)))
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            GameObject worldObj = GameObject.Find("World_2D_SideView");
            Transform worldRoot = worldObj != null ? worldObj.transform : null;

            MoveFishingCastZoneToDockEnd();
            ApplyDetailedPlayerSprites();
            ApplyFishingBobberVfx(worldRoot);
            ApplyUnderwaterIndonesianFishAndUiIcons(worldRoot);
            ApplyInventoryAndHotbarSystem();

            active = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(active);
            if (!string.IsNullOrEmpty(active.path))
            {
                EditorSceneManager.SaveScene(active);
            }
        }

        public static void ApplyFishingBobberVfx(Transform worldRoot)
        {
            // 1. Import 44-PPU Point-filtered pixel-art sprites matching the character texel scale
            Sprite bobberSprite = EnsureSingleSprite(
                FishingBobberPath,
                44f,
                256,
                SpriteAlignment.Custom,
                new Vector2(0.5f, 0.44f));

            Sprite biteAlertSprite = EnsureSingleSprite(
                BiteAlertBadgePath,
                44f,
                256,
                SpriteAlignment.Center,
                new Vector2(0.5f, 0.5f));

            Sprite[] waterSheet = SlicePlayerSheet(
                WaterSplashRipplePath,
                96,
                64,
                6,
                44f,
                SpriteAlignment.Custom,
                new Vector2(0.5f, 0.265f));

            Sprite[] splashFrames = waterSheet.Length >= 3
                ? waterSheet.Take(3).ToArray()
                : waterSheet;
            Sprite[] rippleFrames = waterSheet.Length >= 6
                ? waterSheet.Skip(3).Take(3).ToArray()
                : waterSheet;

            // 2. Find or create FishingBobberSystem_2D under World_2D_SideView
            GameObject bobberSys = GameObject.Find("FishingBobberSystem_2D");
            if (bobberSys == null)
            {
                bobberSys = new GameObject("FishingBobberSystem_2D");
            }

            if (worldRoot != null && bobberSys.transform.parent != worldRoot)
            {
                bobberSys.transform.SetParent(worldRoot, false);
            }
            bobberSys.transform.localPosition = Vector3.zero;
            bobberSys.transform.localRotation = Quaternion.identity;
            bobberSys.transform.localScale = Vector3.one;

            FishingBobberView2D bobberView = bobberSys.GetComponent<FishingBobberView2D>();
            if (bobberView == null)
            {
                bobberView = bobberSys.AddComponent<FishingBobberView2D>();
            }

            // 3. Wire runtime references & lake waterline geometry
            FishingMinigameController fishingCtrl = Object.FindAnyObjectByType<FishingMinigameController>();
            PlayerController2D playerCtrl = Object.FindAnyObjectByType<PlayerController2D>();
            SpriteRenderer playerSr = playerCtrl != null ? playerCtrl.GetComponent<SpriteRenderer>() : null;

            SerializedObject soView = new SerializedObject(bobberView);
            SerializedProperty propFishing = soView.FindProperty("fishingController");
            SerializedProperty propPlayer = soView.FindProperty("playerController");
            SerializedProperty propPlayerSr = soView.FindProperty("playerSpriteRenderer");
            SerializedProperty propBobberSpr = soView.FindProperty("bobberSprite");
            SerializedProperty propAlertSpr = soView.FindProperty("biteAlertSprite");
            SerializedProperty propWaterY = soView.FindProperty("waterSurfaceY");
            SerializedProperty propMinLandX = soView.FindProperty("minLandingWorldX");

            if (propFishing != null) propFishing.objectReferenceValue = fishingCtrl;
            if (propPlayer != null) propPlayer.objectReferenceValue = playerCtrl;
            if (propPlayerSr != null) propPlayerSr.objectReferenceValue = playerSr;
            if (propBobberSpr != null) propBobberSpr.objectReferenceValue = bobberSprite;
            if (propAlertSpr != null) propAlertSpr.objectReferenceValue = biteAlertSprite;
            AssignSpriteArray(soView, "splashFrames", splashFrames);
            AssignSpriteArray(soView, "rippleFrames", rippleFrames);
            if (propWaterY != null) propWaterY.floatValue = -2.25f;
            if (propMinLandX != null) propMinLandX.floatValue = 31.3f;
            soView.ApplyModifiedPropertiesWithoutUndo();

            Debug.Log("[StrandedAngler] Wired FishingBobberSystem_2D (Bobber, 6f Water Splash/Ripple, '!' Bite Alert & Catenary Line)!");
        }

        public static void ApplyUnderwaterIndonesianFishAndUiIcons(Transform worldRoot)
        {
            const float fishPpu = 44f;
            var fishAssets = new (string id, string path, int cellW, int cellH)[]
            {
                ("fish_nila_merah",           "Assets/Art/Sprites/Fish_NilaMerah_Swim_4f.png",          68,  48),
                ("fish_gabus_haruan",         "Assets/Art/Sprites/Fish_GabusHaruan_Swim_4f.png",        80,  48),
                ("fish_patin_sungai",         "Assets/Art/Sprites/Fish_PatinSungai_Swim_4f.png",        80,  48),
                ("fish_frost_char",           "Assets/Art/Sprites/Fish_FrostChar_Swim_4f.png",          80,  48),
                ("fish_belida_sumatera",      "Assets/Art/Sprites/Fish_Belida_Swim_4f.png",             88,  56),
                ("fish_arwana_super_red",     "Assets/Art/Sprites/Fish_ArwanaSuperRed_Swim_4f.png",     92,  56),
                ("fish_frost_sturgeon",       "Assets/Art/Sprites/Fish_FrostSturgeon_Swim_4f.png",     100,  56),
                ("fish_raja_laut_coelacanth", "Assets/Art/Sprites/Fish_RajaLautCoelacanth_Swim_4f.png", 100, 60),
                ("fish_mas_koi",              "Assets/Art/Sprites/Fish_MasKoi_Swim_4f.png",             80,  48),
                ("fish_lele_hitam",           "Assets/Art/Sprites/Fish_LeleHitam_Swim_4f.png",          80,  48),
                ("fish_gurame_batik",         "Assets/Art/Sprites/Fish_GurameBatik_Swim_4f.png",        76,  52),
                ("fish_salju_smelt",          "Assets/Art/Sprites/Fish_SaljuSmelt_Swim_4f.png",         72,  44),
                ("fish_baung_sungai",         "Assets/Art/Sprites/Fish_BaungSungai_Swim_4f.png",        80,  48),
                ("fish_cupang_raksasa",       "Assets/Art/Sprites/Fish_CupangHutan_Swim_4f.png",        76,  52),
                ("fish_kristal_trout",        "Assets/Art/Sprites/Fish_KristalTrout_Swim_4f.png",       80,  48),
                ("fish_toman_raja",           "Assets/Art/Sprites/Fish_TomanRaja_Swim_4f.png",          92,  52),
                ("fish_jelawat_emas",         "Assets/Art/Sprites/Fish_JelawatEmas_Swim_4f.png",        88,  52),
                ("fish_sidat_raksasa",        "Assets/Art/Sprites/Fish_SidatRaksasa_Swim_4f.png",      100,  48),
                ("fish_pelangi_papua",        "Assets/Art/Sprites/Fish_PelangiPapua_Swim_4f.png",       80,  52),
                ("fish_pari_kabut",           "Assets/Art/Sprites/Fish_PariKabut_Swim_4f.png",         104,  64),
            };

            AssetDatabase.ImportAsset("Assets/Data/fish_database.json", ImportAssetOptions.ForceSynchronousImport);
            TextAsset dbJson = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/fish_database.json");

            FishDatabase fishDb = Object.FindAnyObjectByType<FishDatabase>();
            if (fishDb != null)
            {
                SerializedObject soDb = new SerializedObject(fishDb);
                SerializedProperty jsonProp = soDb.FindProperty("fishDatabaseJson");
                if (jsonProp != null && dbJson != null) jsonProp.objectReferenceValue = dbJson;

                SerializedProperty entriesProp = soDb.FindProperty("speciesSprites");
                if (entriesProp != null && entriesProp.isArray)
                {
                    entriesProp.arraySize = fishAssets.Length;
                    for (int i = 0; i < fishAssets.Length; i++)
                    {
                        var spec = fishAssets[i];
                        Sprite[] frames = SlicePlayerSheet(
                            spec.path,
                            spec.cellW,
                            spec.cellH,
                            4,
                            fishPpu,
                            SpriteAlignment.Center,
                            new Vector2(0.5f, 0.5f));

                        SerializedProperty elem = entriesProp.GetArrayElementAtIndex(i);
                        SerializedProperty idProp = elem.FindPropertyRelative("speciesId");
                        SerializedProperty framesProp = elem.FindPropertyRelative("swimFrames");
                        if (idProp != null) idProp.stringValue = spec.id;
                        if (framesProp != null && framesProp.isArray)
                        {
                            framesProp.arraySize = frames.Length;
                            for (int f = 0; f < frames.Length; f++)
                            {
                                framesProp.GetArrayElementAtIndex(f).objectReferenceValue = frames[f];
                            }
                        }
                    }
                }
                soDb.ApplyModifiedPropertiesWithoutUndo();
            }

            // 2. Create or update UnderwaterFishSystem_2D under World_2D_SideView
            GameObject fishSys = GameObject.Find("UnderwaterFishSystem_2D");
            if (fishSys == null)
            {
                fishSys = new GameObject("UnderwaterFishSystem_2D");
            }
            if (worldRoot != null && fishSys.transform.parent != worldRoot)
            {
                fishSys.transform.SetParent(worldRoot, false);
            }
            fishSys.transform.localPosition = Vector3.zero;
            fishSys.transform.localRotation = Quaternion.identity;
            fishSys.transform.localScale = Vector3.one;

            UnderwaterFishSpawner2D spawner = fishSys.GetComponent<UnderwaterFishSpawner2D>();
            if (spawner == null)
            {
                spawner = fishSys.AddComponent<UnderwaterFishSpawner2D>();
            }

            SerializedObject soSp = new SerializedObject(spawner);
            SerializedProperty spDb = soSp.FindProperty("fishDatabase");
            SerializedProperty spWeather = soSp.FindProperty("dayWeatherFsm");
            SerializedProperty spEco = soSp.FindProperty("ecoHorrorManager");
            SerializedProperty spFishing = soSp.FindProperty("fishingController");
            SerializedProperty spBobber = soSp.FindProperty("bobberView");
            SerializedProperty spCount = soSp.FindProperty("activeFishCount");
            SerializedProperty spMinX = soSp.FindProperty("minSwimX");
            SerializedProperty spShallowY = soSp.FindProperty("shallowMinY");
            SerializedProperty spDeepY = soSp.FindProperty("deepMaxY");
            if (spDb != null) spDb.objectReferenceValue = fishDb;
            if (spWeather != null) spWeather.objectReferenceValue = Object.FindAnyObjectByType<DayWeatherFSM>();
            if (spEco != null) spEco.objectReferenceValue = Object.FindAnyObjectByType<EcoHorrorManager>();
            if (spFishing != null) spFishing.objectReferenceValue = Object.FindAnyObjectByType<FishingMinigameController>();
            if (spBobber != null) spBobber.objectReferenceValue = Object.FindAnyObjectByType<FishingBobberView2D>();
            if (spCount != null) spCount.intValue = 13;
            if (spMinX != null) spMinX.floatValue = 18.2f;
            if (spShallowY != null) spShallowY.floatValue = -2.58f;
            if (spDeepY != null) spDeepY.floatValue = -4.08f;
            soSp.ApplyModifiedPropertiesWithoutUndo();

            // 3. Ensure CatchDecisionPanel shows the crisp pixel-art icon of the caught Indonesian fish!
            GameHUDController hud = Object.FindAnyObjectByType<GameHUDController>();
            if (hud != null)
            {
                SerializedObject soHud = new SerializedObject(hud);
                SerializedProperty catchPanelProp = soHud.FindProperty("catchDecisionPanel");
                SerializedProperty iconProp = soHud.FindProperty("catchFishIconImage");
                GameObject catchPanel = catchPanelProp != null ? catchPanelProp.objectReferenceValue as GameObject : null;
                if (catchPanel != null && iconProp != null)
                {
                    RectTransform panelRt = catchPanel.GetComponent<RectTransform>();
                    if (panelRt != null && panelRt.sizeDelta.y < 395f)
                    {
                        panelRt.sizeDelta = new Vector2(660f, 405f);
                    }

                    Transform factsTr = catchPanel.transform.Find("CatchFacts");
                    if (factsTr != null)
                    {
                        RectTransform factsRt = factsTr.GetComponent<RectTransform>();
                        if (factsRt != null)
                        {
                            factsRt.anchorMin = new Vector2(0.5f, 0.43f);
                            factsRt.anchorMax = new Vector2(0.5f, 0.43f);
                            factsRt.anchoredPosition = Vector2.zero;
                        }
                    }

                    foreach (string btnName in new[] { "KeepBtn", "ReleaseBtn" })
                    {
                        Transform btnTr = catchPanel.transform.Find(btnName);
                        if (btnTr != null)
                        {
                            RectTransform btnRt = btnTr.GetComponent<RectTransform>();
                            if (btnRt != null)
                            {
                                btnRt.anchoredPosition = new Vector2(btnName == "KeepBtn" ? -145f : 145f, -152f);
                            }
                        }
                    }

                    Transform iconTr = catchPanel.transform.Find("CatchFishIcon");
                    if (iconTr == null)
                    {
                        GameObject iconGo = new GameObject("CatchFishIcon", typeof(RectTransform), typeof(Image));
                        iconGo.transform.SetParent(catchPanel.transform, false);
                        RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                        iconRt.anchorMin = new Vector2(0.5f, 1f);
                        iconRt.anchorMax = new Vector2(0.5f, 1f);
                        iconRt.anchoredPosition = new Vector2(0f, -108f);
                        iconRt.sizeDelta = new Vector2(180f, 92f);
                        iconTr = iconGo.transform;
                    }

                    Image iconImg = iconTr.GetComponent<Image>();
                    if (iconImg != null)
                    {
                        iconImg.preserveAspect = true;
                        iconProp.objectReferenceValue = iconImg;
                    }
                }
                soHud.ApplyModifiedPropertiesWithoutUndo();
            }

            Debug.Log("[StrandedAngler] Wired 8 Indonesian/Lake 4f Swim Sheets, Side-Offset Pier Prompt & UnderwaterFishSystem_2D!");
        }

        public static void ApplyAndRenderVerificationBatch()
        {
            AttachAndPolishMenuItem();

            Camera cam = Camera.main;
            if (cam == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Debug.Log("[StrandedAngler] Skipping GPU capture (Null graphics device).");
                return;
            }

            Vector3 origCamPos = cam.transform.position;
            WeatherPanoramaController pano = Object.FindAnyObjectByType<WeatherPanoramaController>();

            // Position camera across 3 key framings: pier entrance, forest floor, and snow panorama (the user's screenshot spots)
            var shots = new (string file, float camX, PanoramaThemeMode theme, float snow, float rim, float wet)[]
            {
                ("unity_check_pier_entrance.png", 13.6f, PanoramaThemeMode.Rainstorm, 0.0f, 0.0f, 0.9f),
                ("unity_check_forest_floor.png",  -3.0f, PanoramaThemeMode.Autumn,    0.0f, 0.9f, 0.0f),
                ("unity_check_snow_panorama.png", -16.0f, PanoramaThemeMode.Snow,     1.0f, 0.0f, 0.0f),
            };

            Shader.SetGlobalFloat("_WildDriftWindStrength", 0.38f);
            Shader.SetGlobalColor("_WildDriftSunRimColor", new Color(1.0f, 0.87f, 0.48f, 1f));
            Shader.SetGlobalFloat("_WildDriftWaterlineY", -2.22f);

            string outDir = Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
                @".gemini\antigravity\brain\9942a8fc-0168-4b32-87ef-50f5b29ccbce\scratch");
            Directory.CreateDirectory(outDir);

            foreach (var s in shots)
            {
                cam.transform.position = new Vector3(s.camX, 0.8f, origCamPos.z);
                if (pano != null) pano.SetThemeMode(s.theme);
                Shader.SetGlobalFloat("_WildDriftSnowAmount", s.snow);
                Shader.SetGlobalFloat("_WildDriftSunRimIntensity", s.rim);
                Shader.SetGlobalFloat("_WildDriftWetDarken", s.wet);

                RenderTexture rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                RenderTexture prevActive = RenderTexture.active;
                RenderTexture prevTarget = cam.targetTexture;

                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                Texture2D shot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                shot.Apply();

                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(rt);

                string outPath = Path.Combine(outDir, s.file);
                File.WriteAllBytes(outPath, shot.EncodeToPNG());
                Object.DestroyImmediate(shot);
                Debug.Log("[StrandedAngler] Saved live Unity GPU render check -> " + outPath);
            }

            // Restore camera & AutoFromWeather mode and re-save cleanly
            cam.transform.position = origCamPos;
            if (pano != null) pano.SetThemeMode(PanoramaThemeMode.AutoFromWeather);
            Shader.SetGlobalFloat("_WildDriftSnowAmount", 0f);
            Scene active = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(active.path))
            {
                EditorSceneManager.SaveScene(active);
            }
        }

        public static void ApplyInventoryAndHotbarSystem()
        {
            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            GameHUDController hudCtrl = Object.FindAnyObjectByType<GameHUDController>();
            GameController gameCtrl = Object.FindAnyObjectByType<GameController>();
            CustomizationManager customizer = Object.FindAnyObjectByType<CustomizationManager>();
            FishDatabase fishDb = Object.FindAnyObjectByType<FishDatabase>();
            PlayerController2D playerCtrl = Object.FindAnyObjectByType<PlayerController2D>();
            FishingMinigameController fishCtrl = Object.FindAnyObjectByType<FishingMinigameController>();

            if (canvas == null || hudCtrl == null) return;

            // 1. Import the 4 tier rod sprites + 4 cosmetic rod skin sprites (handle grip pivot 0.143, 0.50 @ 46 PPU)
            Vector2 handlePivot = new Vector2(0.143f, 0.50f);
            string[] tierPaths =
            {
                "Assets/Art/Sprites/Rods/Rod_driftwood.png",
                "Assets/Art/Sprites/Rods/Rod_willow.png",
                "Assets/Art/Sprites/Rods/Rod_ironwood.png",
                "Assets/Art/Sprites/Rods/Rod_abyssal.png"
            };
            Sprite[] tierSprites = new Sprite[tierPaths.Length];
            for (int i = 0; i < tierPaths.Length; i++)
            {
                tierSprites[i] = EnsureSingleSprite(tierPaths[i], 46f, 256, SpriteAlignment.Custom, handlePivot);
            }

            string[,] skinPaths =
            {
                { "skin_autumn_maple",    "Assets/Art/Sprites/Rods/RodSkin_autumn_maple.png" },
                { "skin_frost_crystal",   "Assets/Art/Sprites/Rods/RodSkin_frost_crystal.png" },
                { "skin_moonlit_spirit",  "Assets/Art/Sprites/Rods/RodSkin_moonlit_spirit.png" },
                { "skin_bloodmoon_charm", "Assets/Art/Sprites/Rods/RodSkin_bloodmoon_charm.png" }
            };

            if (customizer != null)
            {
                SerializedObject soCm = new SerializedObject(customizer);
                AssignSpriteArray(soCm, "rodSprites", tierSprites);
                soCm.ApplyModifiedPropertiesWithoutUndo();
            }

            // 2. Attach PlayerInventoryVisual2D + wire pixel-perfect in-hand Rod Swap shader & masks (zero duplicate rods!)
            Material rodSwapMat = EnsurePlayerRodSwapMaterial();
            FishingBobberView2D bobberView = Object.FindAnyObjectByType<FishingBobberView2D>();
            SpriteRenderer playerSr = playerCtrl != null ? playerCtrl.GetComponentInChildren<SpriteRenderer>() : null;

            string[,] rodMaskPairs =
            {
                { "Assets/Art/Sprites/Player_Idle_10f_128x128.png",           "Assets/Art/Sprites/RodMasks/RodMask_Player_Idle_10f_128x128.png" },
                { "Assets/Art/Sprites/Player_Walk_24f_128x128.png",           "Assets/Art/Sprites/RodMasks/RodMask_Player_Walk_24f_128x128.png" },
                { "Assets/Art/Sprites/Player_Run_12f_128x128.png",            "Assets/Art/Sprites/RodMasks/RodMask_Player_Run_12f_128x128.png" },
                { "Assets/Art/Sprites/Player_RunTransitions_8f_128x128.png",  "Assets/Art/Sprites/RodMasks/RodMask_Player_RunTransitions_8f_128x128.png" },
                { "Assets/Art/Sprites/Player_Jump_6f_128x128.png",            "Assets/Art/Sprites/RodMasks/RodMask_Player_Jump_6f_128x128.png" },
                { "Assets/Art/Sprites/Player_Crouch_6f_128x128.png",          "Assets/Art/Sprites/RodMasks/RodMask_Player_Crouch_6f_128x128.png" },
                { "Assets/Art/Sprites/Player_FishCastReel_12f_128x128.png",   "Assets/Art/Sprites/RodMasks/RodMask_Player_FishCastReel_12f_128x128.png" }
            };

            PlayerInventoryVisual2D invVisual = Object.FindAnyObjectByType<PlayerInventoryVisual2D>();
            if (invVisual == null)
            {
                GameObject host = GameObject.Find("--- MANAGERS ---") ?? (playerCtrl != null ? playerCtrl.gameObject : new GameObject("InventoryVisual"));
                invVisual = host.AddComponent<PlayerInventoryVisual2D>();
            }
            SerializedObject soVis = new SerializedObject(invVisual);
            soVis.FindProperty("playerController").objectReferenceValue = playerCtrl;
            SerializedProperty pSrProp = soVis.FindProperty("playerSpriteRenderer");
            if (pSrProp != null) pSrProp.objectReferenceValue = playerSr;
            soVis.FindProperty("fishingController").objectReferenceValue = fishCtrl;
            SerializedProperty bobProp = soVis.FindProperty("fishingBobberView");
            if (bobProp != null) bobProp.objectReferenceValue = bobberView;
            soVis.FindProperty("customizationManager").objectReferenceValue = customizer;
            soVis.FindProperty("fishDatabase").objectReferenceValue = fishDb;
            SerializedProperty matProp = soVis.FindProperty("playerRodSwapMaterial");
            if (matProp != null) matProp.objectReferenceValue = rodSwapMat;

            SerializedProperty masksProp = soVis.FindProperty("rodMaskEntries");
            if (masksProp != null && masksProp.isArray)
            {
                int mCount = rodMaskPairs.GetLength(0);
                masksProp.arraySize = mCount;
                for (int i = 0; i < mCount; i++)
                {
                    Texture2D srcTex = AssetDatabase.LoadAssetAtPath<Texture2D>(rodMaskPairs[i, 0]);
                    Texture2D maskTex = EnsureRodMaskTexture(rodMaskPairs[i, 1]);
                    SerializedProperty el = masksProp.GetArrayElementAtIndex(i);
                    el.FindPropertyRelative("sourceSheet").objectReferenceValue = srcTex;
                    el.FindPropertyRelative("rodMask").objectReferenceValue = maskTex;
                }
            }

            AssignSpriteArray(soVis, "tierRodSprites", tierSprites);
            SerializedProperty skinsProp = soVis.FindProperty("rodSkinSprites");
            if (skinsProp != null && skinsProp.isArray)
            {
                int count = skinPaths.GetLength(0);
                skinsProp.arraySize = count;
                for (int i = 0; i < count; i++)
                {
                    Sprite sp = EnsureSingleSprite(skinPaths[i, 1], 46f, 256, SpriteAlignment.Custom, handlePivot);
                    SerializedProperty el = skinsProp.GetArrayElementAtIndex(i);
                    el.FindPropertyRelative("skinId").stringValue = skinPaths[i, 0];
                    el.FindPropertyRelative("sprite").objectReferenceValue = sp;
                }
            }
            soVis.ApplyModifiedPropertiesWithoutUndo();

            if (gameCtrl != null)
            {
                SerializedObject soGc = new SerializedObject(gameCtrl);
                SerializedProperty gcVis = soGc.FindProperty("inventoryVisual");
                if (gcVis != null)
                {
                    gcVis.objectReferenceValue = invVisual;
                    soGc.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 3. Ensure FishInventoryModal exists on HUD_Canvas
            Transform existingModal = canvas.transform.Find("FishInventoryModal");
            GameObject modalObj = existingModal != null
                ? existingModal.gameObject
                : new GameObject("FishInventoryModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            if (existingModal == null) modalObj.transform.SetParent(canvas.transform, false);

            RectTransform mRt = modalObj.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0.5f, 0.5f);
            mRt.anchorMax = new Vector2(0.5f, 0.5f);
            mRt.anchoredPosition = Vector2.zero;
            mRt.sizeDelta = new Vector2(1060f, 620f);
            modalObj.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.20f, 0.98f);

            ModalPopAnimator modalAnim = modalObj.GetComponent<ModalPopAnimator>() ?? modalObj.AddComponent<ModalPopAnimator>();
            FishInventoryUI invUi = modalObj.GetComponent<FishInventoryUI>() ?? modalObj.AddComponent<FishInventoryUI>();

            SerializedObject soInv = new SerializedObject(invUi);
            soInv.FindProperty("modalAnimator").objectReferenceValue = modalAnim;
            soInv.FindProperty("gameController").objectReferenceValue = gameCtrl;
            soInv.FindProperty("customizationManager").objectReferenceValue = customizer;
            soInv.FindProperty("fishDatabase").objectReferenceValue = fishDb;
            soInv.FindProperty("inventoryVisual").objectReferenceValue = invVisual;
            soInv.FindProperty("hudController").objectReferenceValue = hudCtrl;
            soInv.ApplyModifiedPropertiesWithoutUndo();

            // 4. Ensure BottomHotbar_FishItStyle exists cleanly at bottom-center (behind fullscreen modals!)
            Transform existingBar = canvas.transform.Find("BottomHotbar_FishItStyle");
            GameObject hotbarObj = existingBar != null
                ? existingBar.gameObject
                : new GameObject("BottomHotbar_FishItStyle", typeof(RectTransform));
            if (existingBar == null)
            {
                hotbarObj.transform.SetParent(canvas.transform, false);
                hotbarObj.transform.SetSiblingIndex(Mathf.Min(2, canvas.transform.childCount - 1));
            }
            RectTransform hRt = hotbarObj.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 0f);
            hRt.anchorMax = new Vector2(0.5f, 0f);
            hRt.pivot = new Vector2(0.5f, 0f);
            hRt.anchoredPosition = new Vector2(0f, 14f);
            hRt.sizeDelta = new Vector2(616f, 84f);

            BottomHotbarUI hotbar = hotbarObj.GetComponent<BottomHotbarUI>() ?? hotbarObj.AddComponent<BottomHotbarUI>();
            SerializedObject soBar = new SerializedObject(hotbar);
            soBar.FindProperty("gameController").objectReferenceValue = gameCtrl;
            soBar.FindProperty("customizationManager").objectReferenceValue = customizer;
            soBar.FindProperty("fishDatabase").objectReferenceValue = fishDb;
            soBar.FindProperty("inventoryVisual").objectReferenceValue = invVisual;
            soBar.FindProperty("hudController").objectReferenceValue = hudCtrl;
            soBar.ApplyModifiedPropertiesWithoutUndo();

            // 5. Wire GameHUDController + lift BottomPromptText & FocusBarPanel neatly above the hotbar
            SerializedObject soHud = new SerializedObject(hudCtrl);
            soHud.FindProperty("fishInventoryUi").objectReferenceValue = invUi;
            soHud.FindProperty("bottomHotbarUi").objectReferenceValue = hotbar;

            TMP_Text promptTxt = soHud.FindProperty("bottomPromptText")?.objectReferenceValue as TMP_Text;
            if (promptTxt != null)
            {
                RectTransform pRt = promptTxt.rectTransform;
                pRt.anchorMin = new Vector2(0.5f, 0f);
                pRt.anchorMax = new Vector2(0.5f, 0f);
                pRt.anchoredPosition = new Vector2(0f, 114f);
            }
            GameObject focusObj = soHud.FindProperty("focusBarPanel")?.objectReferenceValue as GameObject;
            if (focusObj != null)
            {
                RectTransform fRt = focusObj.GetComponent<RectTransform>();
                if (fRt != null) fRt.anchoredPosition = new Vector2(0f, 156f);
            }
            soHud.ApplyModifiedPropertiesWithoutUndo();

            // 6. Add INVENTORY [I] button into Hamburger DropdownTray + relabel KeepBtn -> "Store in Inventory"
            Transform menuRoot = canvas.transform.Find("HamburgerMenu_FischStyle");
            Transform trayT = menuRoot != null ? menuRoot.Find("DropdownTray") : null;
            if (trayT != null)
            {
                RectTransform trayRt = trayT.GetComponent<RectTransform>();
                if (trayRt != null) trayRt.sizeDelta = new Vector2(228f, 242f);

                if (trayT.Find("MenuInventoryBtn") == null)
                {
                    GameObject btnObj = new GameObject("MenuInventoryBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                    btnObj.transform.SetParent(trayT, false);
                    btnObj.transform.SetAsFirstSibling();
                    RectTransform bRt = btnObj.GetComponent<RectTransform>();
                    bRt.anchorMin = new Vector2(0.5f, 0.5f);
                    bRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bRt.sizeDelta = new Vector2(204f, 46f);
                    btnObj.GetComponent<Image>().color = new Color(0.95f, 0.78f, 0.30f, 1f);

                    GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                    lblObj.transform.SetParent(btnObj.transform, false);
                    RectTransform lRt = lblObj.GetComponent<RectTransform>();
                    lRt.anchorMin = Vector2.zero;
                    lRt.anchorMax = Vector2.one;
                    lRt.offsetMin = Vector2.zero;
                    lRt.offsetMax = Vector2.zero;
                    TextMeshProUGUI tmp = lblObj.GetComponent<TextMeshProUGUI>();
                    TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                        "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                    if (font == null && TMP_Settings.instance != null) font = TMP_Settings.defaultFontAsset;
                    if (font != null) tmp.font = font;
                    tmp.text = "INVENTORY [I]";
                    tmp.fontSize = 19;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = new Color(0.05f, 0.06f, 0.14f, 1f);
                    tmp.raycastTarget = false;

                    UnityEventTools.AddPersistentListener(btnObj.GetComponent<Button>().onClick, hudCtrl.OnClickMenuOpenInventory);
                }

                SetInvMenuBtnY(trayT.Find("MenuInventoryBtn"), 84f);
                SetInvMenuBtnY(trayT.Find("MenuShopBtn"),      28f);
                SetInvMenuBtnY(trayT.Find("MenuJournalBtn"),  -28f);
                SetInvMenuBtnY(trayT.Find("MenuSettingsBtn"), -84f);

                SetMenuBtnText(trayT.Find("MenuShopBtn"),     "SHOP [P]");
                SetMenuBtnText(trayT.Find("MenuJournalBtn"),  "JOURNAL [J]");
                SetMenuBtnText(trayT.Find("MenuSettingsBtn"), "SETTINGS [O]");
            }

            Transform catchPanel = canvas.transform.Find("CatchDecisionPanel");
            Transform keepBtnT = catchPanel != null ? catchPanel.Find("KeepBtn") : null;
            if (keepBtnT != null)
            {
                TMP_Text keepLbl = keepBtnT.GetComponentInChildren<TMP_Text>();
                if (keepLbl != null) keepLbl.text = "Store in Inventory";
            }

            // 7. Ensure TitleDashboardModal exists on HUD_Canvas (Story Mode + Freeplay Mode dashboard on Play!)
            Transform existingTitle = canvas.transform.Find("TitleDashboardModal");
            GameObject titleObj = existingTitle != null
                ? existingTitle.gameObject
                : new GameObject("TitleDashboardModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            if (existingTitle == null) titleObj.transform.SetParent(canvas.transform, false);
            RectTransform tRt = titleObj.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            TitleDashboardUI titleUi = titleObj.GetComponent<TitleDashboardUI>() ?? titleObj.AddComponent<TitleDashboardUI>();
            Sprite heroKeyArt = EnsureSingleSprite("Assets/Art/Environment/BG_TitleDashboard_KeyArt.png", 100f, 2048, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
            if (heroKeyArt != null)
            {
                // Use Bilinear filtering on the smooth digital key-art illustration so it looks razor-smooth!
                TextureImporter ti = AssetImporter.GetAtPath("Assets/Art/Environment/BG_TitleDashboard_KeyArt.png") as TextureImporter;
                if (ti != null && ti.filterMode != FilterMode.Bilinear)
                {
                    ti.filterMode = FilterMode.Bilinear;
                    ti.SaveAndReimport();
                    heroKeyArt = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Environment/BG_TitleDashboard_KeyArt.png");
                }
            }

            SerializedObject soTitle = new SerializedObject(titleUi);
            soTitle.FindProperty("hudController").objectReferenceValue = hudCtrl;
            SerializedProperty illustProp = soTitle.FindProperty("heroIllustrationSprite");
            if (illustProp != null) illustProp.objectReferenceValue = heroKeyArt;
            soTitle.ApplyModifiedPropertiesWithoutUndo();
            // Keep inactive in Edit Mode so the Scene/Game view stays unobstructed; activates automatically on Play!
            titleObj.SetActive(false);

            SerializedObject soHudTitle = new SerializedObject(hudCtrl);
            SerializedProperty titleProp = soHudTitle.FindProperty("titleDashboardUi");
            if (titleProp != null)
            {
                titleProp.objectReferenceValue = titleUi;
                soHudTitle.ApplyModifiedPropertiesWithoutUndo();
            }

            // 8. Add "Back to Dashboard" button inside SettingsModal next to Close
            Transform settingsT = canvas.transform.Find("SettingsModal");
            if (settingsT != null)
            {
                Transform closeBtnT = settingsT.Find("CloseSettingsBtn");
                if (closeBtnT != null)
                {
                    RectTransform closeRt = closeBtnT.GetComponent<RectTransform>();
                    if (closeRt != null)
                    {
                        closeRt.anchoredPosition = new Vector2(138f, -198f);
                        closeRt.sizeDelta = new Vector2(210f, 44f);
                    }
                }

                Transform backBtnT = settingsT.Find("BackToDashboardBtn");
                Button backBtn;
                if (backBtnT == null)
                {
                    GameObject btnObj = new GameObject("BackToDashboardBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                    btnObj.transform.SetParent(settingsT, false);
                    RectTransform bRt = btnObj.GetComponent<RectTransform>();
                    bRt.anchorMin = new Vector2(0.5f, 0.5f);
                    bRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bRt.anchoredPosition = new Vector2(-132f, -198f);
                    bRt.sizeDelta = new Vector2(246f, 44f);
                    btnObj.GetComponent<Image>().color = new Color(0.22f, 0.34f, 0.54f, 1f);

                    GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                    lblObj.transform.SetParent(btnObj.transform, false);
                    RectTransform lRt = lblObj.GetComponent<RectTransform>();
                    lRt.anchorMin = Vector2.zero;
                    lRt.anchorMax = Vector2.one;
                    lRt.offsetMin = Vector2.zero;
                    lRt.offsetMax = Vector2.zero;
                    TextMeshProUGUI tmp = lblObj.GetComponent<TextMeshProUGUI>();
                    TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                        "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                    if (font == null && TMP_Settings.instance != null) font = TMP_Settings.defaultFontAsset;
                    if (font != null) tmp.font = font;
                    tmp.text = "Back to Dashboard";
                    tmp.fontSize = 18;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = new Color(0.96f, 0.94f, 0.90f, 1f);
                    tmp.raycastTarget = false;

                    backBtn = btnObj.GetComponent<Button>();
                    UnityEventTools.AddPersistentListener(backBtn.onClick, hudCtrl.OnClickReturnToDashboard);
                }
                else
                {
                    backBtn = backBtnT.GetComponent<Button>();
                    RectTransform bRt = backBtnT.GetComponent<RectTransform>();
                    if (bRt != null)
                    {
                        bRt.anchoredPosition = new Vector2(-132f, -198f);
                        bRt.sizeDelta = new Vector2(246f, 44f);
                    }
                }

                SettingsPanelUI settingsUi = settingsT.GetComponent<SettingsPanelUI>();
                if (settingsUi != null)
                {
                    SerializedObject soSettings = new SerializedObject(settingsUi);
                    SerializedProperty hudProp = soSettings.FindProperty("hudController");
                    if (hudProp != null) hudProp.objectReferenceValue = hudCtrl;
                    SerializedProperty backProp = soSettings.FindProperty("backToDashboardButton");
                    if (backProp != null) backProp.objectReferenceValue = backBtn;
                    soSettings.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 9. Ensure DaySummaryModal exists on HUD_Canvas (End-of-Day Summary shown after sleeping at Campfire/Van)
            Transform existingSummary = canvas.transform.Find("DaySummaryModal");
            GameObject summaryObj = existingSummary != null
                ? existingSummary.gameObject
                : new GameObject("DaySummaryModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            if (existingSummary == null) summaryObj.transform.SetParent(canvas.transform, false);
            RectTransform sRt = summaryObj.GetComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;
            DaySummaryModalUI summaryUi = summaryObj.GetComponent<DaySummaryModalUI>() ?? summaryObj.AddComponent<DaySummaryModalUI>();
            SerializedObject soSummary = new SerializedObject(summaryUi);
            soSummary.FindProperty("gameController").objectReferenceValue = gameCtrl;
            soSummary.FindProperty("fishDatabase").objectReferenceValue = fishDb;
            soSummary.ApplyModifiedPropertiesWithoutUndo();
            summaryObj.SetActive(false);

            SerializedObject soHudSummary = new SerializedObject(hudCtrl);
            SerializedProperty summaryProp = soHudSummary.FindProperty("daySummaryModalUi");
            if (summaryProp != null)
            {
                summaryProp.objectReferenceValue = summaryUi;
                soHudSummary.ApplyModifiedPropertiesWithoutUndo();
            }

            // 10. Ensure StoryPrologueModal exists on HUD_Canvas (First-person van forest drive prologue for Story Mode!)
            Sprite proTwilight = EnsureSingleSprite("Assets/Art/Prologue/BG_Prologue_Road_Twilight.png",  100f, 2048, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
            Sprite proDark     = EnsureSingleSprite("Assets/Art/Prologue/BG_Prologue_Road_DarkNight.png", 100f, 2048, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
            Sprite proCockpit  = EnsureSingleSprite("Assets/Art/Prologue/UI_Prologue_VanCockpit_FPV.png", 100f, 2048, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));

            Transform existingPrologue = canvas.transform.Find("StoryPrologueModal");
            GameObject prologueObj = existingPrologue != null
                ? existingPrologue.gameObject
                : new GameObject("StoryPrologueModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            if (existingPrologue == null) prologueObj.transform.SetParent(canvas.transform, false);
            RectTransform proRt = prologueObj.GetComponent<RectTransform>();
            proRt.anchorMin = Vector2.zero;
            proRt.anchorMax = Vector2.one;
            proRt.offsetMin = Vector2.zero;
            proRt.offsetMax = Vector2.zero;

            StoryPrologueUI prologueUi = prologueObj.GetComponent<StoryPrologueUI>() ?? prologueObj.AddComponent<StoryPrologueUI>();
            SerializedObject soPro = new SerializedObject(prologueUi);
            soPro.FindProperty("roadTwilightSprite").objectReferenceValue = proTwilight;
            soPro.FindProperty("roadDarkNightSprite").objectReferenceValue = proDark;
            soPro.FindProperty("vanCockpitSprite").objectReferenceValue = proCockpit;
            soPro.ApplyModifiedPropertiesWithoutUndo();
            prologueObj.SetActive(false);

            SerializedObject soHudPro = new SerializedObject(hudCtrl);
            SerializedProperty proProp = soHudPro.FindProperty("storyPrologueUi");
            if (proProp != null)
            {
                proProp.objectReferenceValue = prologueUi;
                soHudPro.ApplyModifiedPropertiesWithoutUndo();
            }

            // 11. Ensure StoryCampfireEncounterModal exists on HUD_Canvas (Third-person post-breakdown walk & Wanderer startle!)
            Transform existingEnc = canvas.transform.Find("StoryCampfireEncounterModal");
            GameObject encObj = existingEnc != null
                ? existingEnc.gameObject
                : new GameObject("StoryCampfireEncounterModal", typeof(RectTransform));
            if (existingEnc == null) encObj.transform.SetParent(canvas.transform, false);
            RectTransform encRt = encObj.GetComponent<RectTransform>();
            encRt.anchorMin = Vector2.zero;
            encRt.anchorMax = Vector2.one;
            encRt.offsetMin = Vector2.zero;
            encRt.offsetMax = Vector2.zero;

            StoryCampfireEncounterUI encUi = encObj.GetComponent<StoryCampfireEncounterUI>() ?? encObj.AddComponent<StoryCampfireEncounterUI>();
            WandererNpcController wandererNpc = Object.FindAnyObjectByType<WandererNpcController>();
            GameObject fallenTreeObj = GameObject.Find("Prop_FallenTree_Roadblock");
            SerializedObject soEnc = new SerializedObject(encUi);
            soEnc.FindProperty("playerController").objectReferenceValue = playerCtrl;
            soEnc.FindProperty("wandererNpc").objectReferenceValue = wandererNpc;
            soEnc.FindProperty("fallenTreeRoadblock").objectReferenceValue = fallenTreeObj;
            soEnc.ApplyModifiedPropertiesWithoutUndo();
            encObj.SetActive(false);

            SerializedObject soHudEnc = new SerializedObject(hudCtrl);
            SerializedProperty encProp = soHudEnc.FindProperty("storyEncounterUi");
            if (encProp != null)
            {
                encProp.objectReferenceValue = encUi;
                soHudEnc.ApplyModifiedPropertiesWithoutUndo();
            }

            // 12. Ensure FirstPlayTutorialModal exists on HUD_Canvas (Controls + Fishing tutorial & Post-First-Catch Upgrade Guide!)
            Transform existingTut = canvas.transform.Find("FirstPlayTutorialModal");
            GameObject tutObj = existingTut != null
                ? existingTut.gameObject
                : new GameObject("FirstPlayTutorialModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            if (existingTut == null) tutObj.transform.SetParent(canvas.transform, false);
            RectTransform tutRt = tutObj.GetComponent<RectTransform>();
            tutRt.anchorMin = Vector2.zero;
            tutRt.anchorMax = Vector2.one;
            tutRt.offsetMin = Vector2.zero;
            tutRt.offsetMax = Vector2.zero;

            FirstPlayTutorialUI tutUi = tutObj.GetComponent<FirstPlayTutorialUI>() ?? tutObj.AddComponent<FirstPlayTutorialUI>();
            tutObj.SetActive(false);

            SerializedObject soHudTut = new SerializedObject(hudCtrl);
            SerializedProperty tutProp = soHudTut.FindProperty("tutorialUi");
            if (tutProp != null)
            {
                tutProp.objectReferenceValue = tutUi;
                soHudTut.ApplyModifiedPropertiesWithoutUndo();
            }

            // 13. Wrap JournalModal's JournalBody inside a clipped ScrollRect so long species facts never overflow the box
            Transform journalModalT = canvas.transform.Find("JournalModal");
            if (journalModalT != null && journalModalT.Find("JournalScrollView") == null)
            {
                Transform bodyT = journalModalT.Find("JournalBody");
                TMP_Text bodyTmp = bodyT != null ? bodyT.GetComponent<TMP_Text>() : null;
                if (bodyTmp != null)
                {
                    GameObject scrollObj = new GameObject("JournalScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
                    scrollObj.transform.SetParent(journalModalT, false);
                    RectTransform srRt = scrollObj.GetComponent<RectTransform>();
                    srRt.anchorMin = new Vector2(0.5f, 0.5f);
                    srRt.anchorMax = new Vector2(0.5f, 0.5f);
                    srRt.anchoredPosition = new Vector2(0f, 6f);
                    srRt.sizeDelta = new Vector2(780f, 392f);
                    scrollObj.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.14f, 0.92f);

                    GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
                    viewport.transform.SetParent(scrollObj.transform, false);
                    RectTransform vpRt = viewport.GetComponent<RectTransform>();
                    vpRt.anchorMin = Vector2.zero;
                    vpRt.anchorMax = Vector2.one;
                    vpRt.offsetMin = new Vector2(14f, 10f);
                    vpRt.offsetMax = new Vector2(-14f, -10f);
                    viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);

                    bodyT.SetParent(viewport.transform, false);
                    RectTransform bRt = bodyTmp.rectTransform;
                    bRt.anchorMin = new Vector2(0f, 1f);
                    bRt.anchorMax = new Vector2(1f, 1f);
                    bRt.pivot = new Vector2(0.5f, 1f);
                    bRt.anchoredPosition = Vector2.zero;
                    bRt.sizeDelta = new Vector2(0f, 372f);

                    bodyTmp.fontSize = 15.5f;
                    bodyTmp.textWrappingMode = TextWrappingModes.Normal;
                    bodyTmp.overflowMode = TextOverflowModes.Overflow;
                    bodyTmp.alignment = TextAlignmentOptions.TopLeft;

                    ContentSizeFitter fitter = bodyT.GetComponent<ContentSizeFitter>() ?? bodyT.gameObject.AddComponent<ContentSizeFitter>();
                    fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                    fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                    ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
                    sr.viewport = vpRt;
                    sr.content = bRt;
                    sr.horizontal = false;
                    sr.vertical = true;
                    sr.movementType = ScrollRect.MovementType.Clamped;
                    sr.scrollSensitivity = 32f;

                    Transform closeBtnT = journalModalT.Find("CloseJournalBtn");
                    if (closeBtnT != null) closeBtnT.SetAsLastSibling();
                }
            }

            // 14. Ensure StoryMutantDoubtModal exists on HUD_Canvas (First-person POV cutscene after first mutated fish in Story Mode!)
            Sprite mutPovBg = EnsureSingleSprite("Assets/Art/Prologue/BG_Story_MutantInspection_FPV.png", 100f, 2048, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
            Transform existingMut = canvas.transform.Find("StoryMutantDoubtModal");
            GameObject mutObj = existingMut != null
                ? existingMut.gameObject
                : new GameObject("StoryMutantDoubtModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            if (existingMut == null) mutObj.transform.SetParent(canvas.transform, false);
            RectTransform mutRt = mutObj.GetComponent<RectTransform>();
            mutRt.anchorMin = Vector2.zero;
            mutRt.anchorMax = Vector2.one;
            mutRt.offsetMin = Vector2.zero;
            mutRt.offsetMax = Vector2.zero;

            StoryMutantDoubtUI mutUi = mutObj.GetComponent<StoryMutantDoubtUI>() ?? mutObj.AddComponent<StoryMutantDoubtUI>();
            SerializedObject soMut = new SerializedObject(mutUi);
            soMut.FindProperty("povBackgroundSprite").objectReferenceValue = mutPovBg;
            soMut.FindProperty("fishDatabase").objectReferenceValue = fishDb;
            soMut.ApplyModifiedPropertiesWithoutUndo();
            mutObj.SetActive(false);

            SerializedObject soHudMut = new SerializedObject(hudCtrl);
            SerializedProperty mutProp = soHudMut.FindProperty("storyMutantDoubtUi");
            if (mutProp != null)
            {
                mutProp.objectReferenceValue = mutUi;
                soHudMut.ApplyModifiedPropertiesWithoutUndo();
            }

            // 15. Ensure dynamic LakeHazeFogOverlay sits behind HUD/modals (sibling 0) so fog thickens visibly with Lake Haze!
            EcoHorrorManager ecoMgr = Object.FindAnyObjectByType<EcoHorrorManager>();
            Transform existingFog = canvas.transform.Find("LakeHazeFogOverlay");
            GameObject fogObj = existingFog != null
                ? existingFog.gameObject
                : new GameObject("LakeHazeFogOverlay", typeof(RectTransform));
            if (existingFog == null) fogObj.transform.SetParent(canvas.transform, false);
            fogObj.transform.SetSiblingIndex(0);
            RectTransform fogRt = fogObj.GetComponent<RectTransform>();
            fogRt.anchorMin = Vector2.zero;
            fogRt.anchorMax = Vector2.one;
            fogRt.offsetMin = Vector2.zero;
            fogRt.offsetMax = Vector2.zero;

            LakeHazeFogOverlayUI fogUi = fogObj.GetComponent<LakeHazeFogOverlayUI>() ?? fogObj.AddComponent<LakeHazeFogOverlayUI>();
            SerializedObject soFog = new SerializedObject(fogUi);
            soFog.FindProperty("ecoHorrorManager").objectReferenceValue = ecoMgr;
            soFog.ApplyModifiedPropertiesWithoutUndo();
            fogObj.SetActive(true);

            SerializedObject soHudFog = new SerializedObject(hudCtrl);
            SerializedProperty fogProp = soHudFog.FindProperty("lakeHazeFogOverlay");
            if (fogProp != null)
            {
                fogProp.objectReferenceValue = fogUi;
                soHudFog.ApplyModifiedPropertiesWithoutUndo();
            }

            // 16. Ensure StoryEndingModal exists on HUD_Canvas with all 3 ending illustrations (Good, ??? Choice, Bad)!
            Sprite endGood   = EnsureBilinearIllustrationSprite("Assets/Art/Endings/BG_Ending_Good_Rescue.png");
            Sprite endSecret = EnsureBilinearIllustrationSprite("Assets/Art/Endings/BG_Ending_Secret_Choice.png");
            Sprite endBad    = EnsureBilinearIllustrationSprite("Assets/Art/Endings/BG_Ending_Bad_Fog.png");

            Transform existingEnd = canvas.transform.Find("StoryEndingModal");
            GameObject endObj = existingEnd != null
                ? existingEnd.gameObject
                : new GameObject("StoryEndingModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            if (existingEnd == null) endObj.transform.SetParent(canvas.transform, false);
            RectTransform endRt = endObj.GetComponent<RectTransform>();
            endRt.anchorMin = Vector2.zero;
            endRt.anchorMax = Vector2.one;
            endRt.offsetMin = Vector2.zero;
            endRt.offsetMax = Vector2.zero;

            StoryEndingUI endUi = endObj.GetComponent<StoryEndingUI>() ?? endObj.AddComponent<StoryEndingUI>();
            SerializedObject soEnd = new SerializedObject(endUi);
            soEnd.FindProperty("goodEndingSprite").objectReferenceValue = endGood;
            soEnd.FindProperty("secretEndingSprite").objectReferenceValue = endSecret;
            soEnd.FindProperty("badEndingSprite").objectReferenceValue = endBad;
            soEnd.ApplyModifiedPropertiesWithoutUndo();
            endObj.SetActive(false);

            SerializedObject soHudEnd = new SerializedObject(hudCtrl);
            SerializedProperty endProp = soHudEnd.FindProperty("storyEndingUi");
            if (endProp != null)
            {
                endProp.objectReferenceValue = endUi;
                soHudEnd.ApplyModifiedPropertiesWithoutUndo();
            }

            // 17. Import & configure 9-slice borders on all handcrafted Dialog / Narrative / Instruction UI frames & Character Bust Portraits!
            EnsureNineSliceUiSprite("Assets/Resources/UI/UI_Frame_Traveler.png",       new Vector4(24, 24, 24, 24));
            EnsureNineSliceUiSprite("Assets/Resources/UI/UI_Frame_Wanderer.png",       new Vector4(24, 24, 24, 24));
            EnsureNineSliceUiSprite("Assets/Resources/UI/UI_Frame_Narrative.png",      new Vector4(24, 24, 24, 24));
            EnsureNineSliceUiSprite("Assets/Resources/UI/UI_Frame_Instruction.png",    new Vector4(24, 24, 24, 24));
            Sprite promptFrameSp = EnsureNineSliceUiSprite("Assets/Resources/UI/UI_Frame_Prompt.png", new Vector4(24, 24, 24, 24));
            EnsureNineSliceUiSprite("Assets/Resources/UI/UI_Btn_Crafted.png",          new Vector4(12, 12, 12, 12));
            EnsureNineSliceUiSprite("Assets/Resources/UI/UI_Bubble_Tail_Wanderer.png", Vector4.zero);

            Sprite roundedBubbleSp = EnsureBilinearUiSprite("Assets/Resources/UI/UI_SpeechBubble_Black.png", new Vector4(24, 24, 24, 24));
            EnsureBilinearUiSprite("Assets/Resources/UI/UI_ChoiceRow_Selected.png",    new Vector4(16, 16, 16, 16));
            EnsureBilinearUiSprite("Assets/Resources/UI/UI_ChoiceRow_Normal.png",      new Vector4(8, 8, 8, 8));
            EnsureBilinearUiSprite("Assets/Resources/UI/UI_Caret_Down.png",            Vector4.zero);
            EnsureBilinearUiSprite("Assets/Resources/UI/Portrait_Traveler_Bust.png",   Vector4.zero);
            EnsureBilinearUiSprite("Assets/Resources/UI/Portrait_Wanderer_Bust.png",   Vector4.zero);

            // Skin existing Edit-Mode WandererSpeechBubble cleanly to rounded matte-black
            Transform bubbleT = canvas.transform.Find("WandererSpeechBubble");
            if (bubbleT != null)
            {
                Image bImg = bubbleT.GetComponent<Image>();
                if (bImg != null && roundedBubbleSp != null)
                {
                    bImg.sprite = roundedBubbleSp;
                    bImg.type = Image.Type.Sliced;
                    bImg.color = Color.white;
                }
                Transform innerT = bubbleT.Find("BubbleInner");
                if (innerT != null) innerT.gameObject.SetActive(false);
                Transform tailT = bubbleT.Find("BubbleTail");
                if (tailT != null) tailT.gameObject.SetActive(false);
            }

            // Skin existing Edit-Mode floating [E] world prompts with carved wood & brass plaques
            Transform promptsLayer = canvas.transform.Find("ProximityPrompts_Layer");
            if (promptsLayer != null && promptFrameSp != null)
            {
                for (int i = 0; i < promptsLayer.childCount; i++)
                {
                    Transform prT = promptsLayer.GetChild(i);
                    Image prImg = prT.GetComponent<Image>();
                    if (prImg != null) { prImg.sprite = promptFrameSp; prImg.type = Image.Type.Sliced; prImg.color = Color.white; }
                    Transform accent = prT.Find("AccentBar");
                    if (accent != null) accent.gameObject.SetActive(false);
                }
            }

            // 18. Slow down Day->Night cycle to 10 minutes (600s) and enforce sleep-in-van to advance to next day!
            DayWeatherFSM fsmToTune = Object.FindAnyObjectByType<DayWeatherFSM>();
            if (fsmToTune != null)
            {
                SerializedObject soFsm = new SerializedObject(fsmToTune);
                SerializedProperty secProp = soFsm.FindProperty("secondsPerInGameDay");
                SerializedProperty sleepProp = soFsm.FindProperty("requireSleepForNextDay");
                SerializedProperty autoProp = soFsm.FindProperty("autoAdvanceDays");
                if (secProp != null) secProp.floatValue = 600f;
                if (sleepProp != null) sleepProp.boolValue = true;
                if (autoProp != null) autoProp.boolValue = true;
                soFsm.ApplyModifiedPropertiesWithoutUndo();
            }

            WeatherPanoramaController panoToTune = Object.FindAnyObjectByType<WeatherPanoramaController>();
            if (panoToTune != null)
            {
                SerializedObject soPano = new SerializedObject(panoToTune);
                SerializedProperty duskProp = soPano.FindProperty("duskStartProgress");
                SerializedProperty nightProp = soPano.FindProperty("nightStartProgress");
                if (duskProp != null) duskProp.floatValue = 0.60f;
                if (nightProp != null) nightProp.floatValue = 0.84f;
                soPano.ApplyModifiedPropertiesWithoutUndo();
            }

            // 19. Ensure AchievementsModal exists on HUD_Canvas with Ending thumbnail art & wired to TitleDashboard + HUD!
            Transform existingAch = canvas.transform.Find("AchievementsModal");
            GameObject achObj = existingAch != null
                ? existingAch.gameObject
                : new GameObject("AchievementsModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            if (existingAch == null) achObj.transform.SetParent(canvas.transform, false);
            RectTransform achRt = achObj.GetComponent<RectTransform>();
            achRt.anchorMin = Vector2.zero;
            achRt.anchorMax = Vector2.one;
            achRt.offsetMin = Vector2.zero;
            achRt.offsetMax = Vector2.zero;

            AchievementsModalUI achUi = achObj.GetComponent<AchievementsModalUI>() ?? achObj.AddComponent<AchievementsModalUI>();
            SerializedObject soAch = new SerializedObject(achUi);
            soAch.FindProperty("goodEndingSprite").objectReferenceValue = endGood;
            soAch.FindProperty("badEndingSprite").objectReferenceValue = endBad;
            soAch.FindProperty("secretEndingSprite").objectReferenceValue = endSecret;
            soAch.ApplyModifiedPropertiesWithoutUndo();
            achObj.SetActive(false);

            SerializedObject soHudAch = new SerializedObject(hudCtrl);
            SerializedProperty achHudProp = soHudAch.FindProperty("achievementsModalUi");
            if (achHudProp != null)
            {
                achHudProp.objectReferenceValue = achUi;
                soHudAch.ApplyModifiedPropertiesWithoutUndo();
            }

            if (titleUi != null)
            {
                SerializedObject soTitleAch = new SerializedObject(titleUi);
                SerializedProperty achTitleProp = soTitleAch.FindProperty("achievementsModalUi");
                if (achTitleProp != null)
                {
                    achTitleProp.objectReferenceValue = achUi;
                    soTitleAch.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            Debug.Log("[StrandedAngler] Wired Achievements & Endings Gallery Modal + Completed-Story Dashboard (New Game only)!");
        }

        private static Sprite EnsureBilinearUiSprite(string assetPath, Vector4 border)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool changed =
                    ti.textureType != TextureImporterType.Sprite ||
                    ti.spriteImportMode != SpriteImportMode.Single ||
                    ti.filterMode != FilterMode.Bilinear ||
                    ti.textureCompression != TextureImporterCompression.Uncompressed ||
                    ti.mipmapEnabled ||
                    Vector4.Distance(ti.spriteBorder, border) > 0.1f;

                if (changed)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = 100f;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.mipmapEnabled = false;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.maxTextureSize = 1024;
                    ti.alphaIsTransparency = true;
                    ti.spriteBorder = border;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite EnsureNineSliceUiSprite(string assetPath, Vector4 border)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool changed =
                    ti.textureType != TextureImporterType.Sprite ||
                    ti.spriteImportMode != SpriteImportMode.Single ||
                    ti.filterMode != FilterMode.Point ||
                    ti.textureCompression != TextureImporterCompression.Uncompressed ||
                    ti.mipmapEnabled ||
                    Vector4.Distance(ti.spriteBorder, border) > 0.1f;

                if (changed)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = 100f;
                    ti.filterMode = FilterMode.Point;
                    ti.mipmapEnabled = false;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.alphaIsTransparency = true;
                    ti.spriteBorder = border;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void ApplySceneCraftedBtn(Transform btnT, Sprite btnSp, Color tint, Color txtCol)
        {
            if (btnT == null) return;
            Image img = btnT.GetComponent<Image>();
            if (img != null)
            {
                if (btnSp != null) { img.sprite = btnSp; img.type = Image.Type.Sliced; }
                img.color = tint;
            }
            TMP_Text lbl = btnT.GetComponentInChildren<TMP_Text>();
            if (lbl != null) lbl.color = txtCol;
        }

        private static Sprite EnsureBilinearIllustrationSprite(string assetPath)
        {
            Sprite spr = EnsureSingleSprite(assetPath, 100f, 2048, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
            if (spr != null)
            {
                TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti != null && ti.filterMode != FilterMode.Bilinear)
                {
                    ti.filterMode = FilterMode.Bilinear;
                    ti.SaveAndReimport();
                    spr = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                }
            }
            return spr;
        }

        private static Material EnsurePlayerRodSwapMaterial()
        {
            const string shaderPath = "Assets/Shaders/WildDrift_PlayerRodSwap2D.shader";
            const string matPath = "Assets/Art/Materials/Mat_PlayerRodSwap.mat";

            Shader sh = Shader.Find("WildDrift/URP2D_PlayerRodSwap");
            if (sh == null && File.Exists(shaderPath))
            {
                AssetDatabase.ImportAsset(shaderPath, ImportAssetOptions.ForceSynchronousImport);
                sh = Shader.Find("WildDrift/URP2D_PlayerRodSwap");
            }
            if (sh == null) return null;

            string dir = Path.GetDirectoryName(matPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D EnsureRodMaskTexture(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning("[StrandedAngler] Missing rod mask texture: " + assetPath);
                return null;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool needsReimport =
                    importer.textureType != TextureImporterType.Default ||
                    importer.sRGBTexture ||
                    importer.filterMode != FilterMode.Point ||
                    importer.mipmapEnabled ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.maxTextureSize < 4096 ||
                    importer.npotScale != TextureImporterNPOTScale.None ||
                    importer.wrapMode != TextureWrapMode.Clamp ||
                    importer.alphaIsTransparency;

                if (needsReimport)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = false;
                    importer.filterMode = FilterMode.Point;
                    importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.maxTextureSize = 4096;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.alphaIsTransparency = false;
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void SetMenuBtnText(Transform t, string text)
        {
            if (t == null) return;
            TMP_Text lbl = t.GetComponentInChildren<TMP_Text>();
            if (lbl != null) lbl.text = text;
        }

        private static void SetInvMenuBtnY(Transform t, float y)
        {
            if (t == null) return;
            RectTransform rt = t.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = new Vector2(0f, y);
        }
    }
}