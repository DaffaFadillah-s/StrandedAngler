using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.U2D.Sprites;
using StrandedAngler.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using StrandedAngler.Core;
using StrandedAngler.Customization;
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

        private const string MainScenePath = "Assets/Scenes/MainLakePrototype.unity";
        private const string SessionKey    = "StrandedAngler_BrokenVanHood_v10";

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
            if (string.IsNullOrEmpty(active.path) && !active.isDirty && File.Exists(MainScenePath))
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

        public static Sprite EnsureSingleSprite(string assetPath, float ppu, int maxSize, SpriteAlignment alignment, Vector2 pivot)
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

                bool needsReimport =
                    importer.textureType != TextureImporterType.Sprite ||
                    importer.spriteImportMode != SpriteImportMode.Single ||
                    Mathf.Abs(importer.spritePixelsPerUnit - ppu) > 0.01f ||
                    importer.filterMode != FilterMode.Point ||
                    importer.mipmapEnabled ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.maxTextureSize < maxSize ||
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

                    importer.ReadTextureSettings(settings);
                    settings.spriteAlignment = (int)alignment;
                    settings.spritePivot = pivot;
                    importer.SetTextureSettings(settings);

                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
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

            // 1. Replace flat brown box Pier_Wood with detailed weathered wooden fishing dock!
            // Deck top sits at y=136/192 from bottom (0.70833f) so placing Pier_Wood at y=-1.50 aligns deck flush with shore!
            Sprite pierSprite = EnsureSingleSprite(WoodenPierPath, 32f, 1024, SpriteAlignment.Custom, new Vector2(0.5f, 136f / 192f));
            Transform pierT = worldRoot.Find("Pier_Wood");
            if (pierT != null && pierSprite != null)
            {
                pierT.localPosition = new Vector3(22f, -1.50f, 0f);
                pierT.localScale = Vector3.one; // Exact 16 x 6 world units at 32 PPU!
                SpriteRenderer pierSr = pierT.GetComponent<SpriteRenderer>();
                if (pierSr == null) pierSr = pierT.gameObject.AddComponent<SpriteRenderer>();
                pierSr.sprite = pierSprite;
                pierSr.color = Color.white;
                pierSr.sortingOrder = -3;
            }

            // Lower lake surface slightly so the wooden dock sits naturally above the water with pilings & cross-braces visible!
            Transform lakeWater = worldRoot.Find("Lake_Water");
            if (lakeWater != null)
            {
                lakeWater.localPosition = new Vector3(31f, -4.15f, 1f);
                lakeWater.localScale = new Vector3(36f, 3.8f, 1f);
                SpriteRenderer sr = lakeWater.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = new Color(0.08f, 0.24f, 0.44f, 0.78f);
            }

            Transform lakeSurface = worldRoot.Find("Lake_Surface");
            if (lakeSurface != null)
            {
                lakeSurface.localPosition = new Vector3(31f, -2.25f, 1f);
                lakeSurface.localScale = new Vector3(36f, 0.14f, 1f);
                SpriteRenderer sr = lakeSurface.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = new Color(0.38f, 0.62f, 0.84f, 0.72f);
            }

            // Trim shore right edge cleanly to x = +15.0 so the mossy shore meets the left end of the pier at x = +14.0
            Transform shore = worldRoot.Find("Ground_AutumnShore");
            if (shore != null)
            {
                shore.localPosition = new Vector3(-15f, -3.5f, 0f);
                shore.localScale = new Vector3(60f, 4.0f, 1f); // -45 to +15
            }
            Transform topMoss = worldRoot.Find("Ground_TopMoss");
            if (topMoss != null)
            {
                topMoss.localPosition = new Vector3(-15f, -1.52f, 0f);
                topMoss.localScale = new Vector3(60f, 0.14f, 1f);
            }

            // 2. Load natural woodland bush sprites (Bottom-Center pivot, 32 PPU)
            Sprite bushRegular = EnsureSingleSprite(BushRegularPath, 32f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));
            Sprite bushWide    = EnsureSingleSprite(BushWidePath,    32f, 512, SpriteAlignment.BottomCenter, new Vector2(0.5f, 0f));

            // 3. Delete ALL floating trees over the lake in Far & Mid parallax layers!
            PruneChildrenPastX(worldRoot.Find("Parallax_Far_Forest"), -2.5f);
            PruneChildrenPastX(worldRoot.Find("Parallax_Mid_Forest"), 7.5f);

            // 4. Clean Near_Forest: remove any trees over water (x > 11.5) and convert mini trees (scaleY < 0.72) into natural bushes!
            Transform nearForest = worldRoot.Find("Near_Forest");
            if (nearForest != null)
            {
                PruneChildrenPastX(nearForest, 11.5f);
                ConvertMiniTreesToBushes(nearForest, bushRegular, bushWide, maxMiniScaleY: 0.72f, baseY: -1.53f, minBushScale: 0.36f, maxBushScale: 0.58f, isForeground: false);

                // Add two natural shoreline bushes framing the transition from forest bank onto the wooden dock
                EnsureShoreBush(nearForest, "Bush_Shore_Left",  bushWide,    new Vector3(12.2f, -1.54f, 0f), new Vector3(0.52f, 0.48f, 1f), -2, false);
                EnsureShoreBush(nearForest, "Bush_Shore_Edge",  bushRegular, new Vector3(13.5f, -1.54f, 0f), new Vector3(0.42f, 0.40f, 1f), -2, true);
            }

            // 4b. Move "[E] Cast Fishing Line" prompt & fishing zone to the far end of the wooden dock (x = 24.5..28.0)
            MoveFishingCastZoneToDockEnd();
            ApplyCampfireAndVanProps(worldRoot);

            // 5. Clean Parallax_Foreground: delete EVERY floating tree in the lake (x > 13.0) and convert ALL foreground mini trees into bushes!
            Transform foreLayer = worldRoot.Find("Parallax_Foreground");
            if (foreLayer != null)
            {
                PruneChildrenPastX(foreLayer, 13.0f);
                ConvertMiniTreesToBushes(foreLayer, bushRegular, bushWide, maxMiniScaleY: 99f, baseY: -1.78f, minBushScale: 0.46f, maxBushScale: 0.74f, isForeground: true);
                PruneChildrenInRangeX(foreLayer, -22.5f, -8.5f);
            }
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

        private static void ConvertMiniTreesToBushes(Transform layer, Sprite bushRegular, Sprite bushWide,
            float maxMiniScaleY, float baseY, float minBushScale, float maxBushScale, bool isForeground)
        {
            if (layer == null || bushRegular == null) return;
            var rng = new System.Random(isForeground ? 202699 : 202677);

            for (int i = 0; i < layer.childCount; i++)
            {
                Transform child = layer.GetChild(i);
                if (child.name.StartsWith("Bush_Shore_")) continue;

                bool alreadyBush = child.name.StartsWith("Bush_");
                bool isMiniTree = child.localScale.y < maxMiniScaleY;
                if (!alreadyBush && !isMiniTree) continue;

                // Remove PixelSpriteAnimator so Play Mode does NOT revert the bush back into a pine tree frame!
                PixelSpriteAnimator anim = child.GetComponent<PixelSpriteAnimator>();
                if (anim != null) Object.DestroyImmediate(anim);

                SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
                if (sr == null) continue;

                bool useWide = (i % 2 == 0) && bushWide != null;
                sr.sprite = useWide ? bushWide : bushRegular;
                sr.flipX = rng.NextDouble() < 0.5;

                float scaleH = Mathf.Lerp(minBushScale, maxBushScale, (float)rng.NextDouble());
                float scaleW = scaleH * Mathf.Lerp(0.92f, 1.18f, (float)rng.NextDouble());
                float yJitter = ((float)rng.NextDouble() - 0.5f) * 0.06f;

                Vector3 pos = child.localPosition;
                pos.y = baseY + yJitter;
                child.localPosition = pos;
                child.localScale = new Vector3(scaleW, scaleH, 1f);
                child.name = (isForeground ? "Bush_Fore_" : "Bush_Near_") + i.ToString("00");
            }
        }

        private static void EnsureShoreBush(Transform parent, string name, Sprite spr, Vector3 pos, Vector3 scale, int sortOrder, bool flipX)
        {
            if (parent == null || spr == null) return;
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name);
            if (existing == null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;

            PixelSpriteAnimator anim = go.GetComponent<PixelSpriteAnimator>();
            if (anim != null) Object.DestroyImmediate(anim);

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.flipX = flipX;
            sr.color = Color.white;
            sr.sortingOrder = sortOrder;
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
                    if (wp != null) wp.vector3Value = new Vector3(27.8f, -1.5f, 0f);
                    if (minX != null) minX.floatValue = 25.0f;
                    if (maxX != null) maxX.floatValue = 32f;
                    soP.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        public static void ApplyDetailedPlayerSprites()
        {
            PlayerController2D playerCtrl = Object.FindAnyObjectByType<PlayerController2D>();
            if (playerCtrl == null) return;

            const float playerPpu = 44f;
            Sprite[] idle  = SlicePlayerSheet("Assets/Art/Sprites/Player_Idle_10f_128x128.png", 128, 128, 10, playerPpu);
            Sprite[] walk  = SlicePlayerSheet("Assets/Art/Sprites/Player_Walk_24f_128x128.png", 128, 128, 24, playerPpu);
            Sprite[] run   = SlicePlayerSheet("Assets/Art/Sprites/Player_Run_8f_128x128.png", 128, 128, 8, playerPpu);
            Sprite[] jump  = SlicePlayerSheet("Assets/Art/Sprites/Player_Jump_6f_128x128.png", 128, 128, 6, playerPpu);
            Sprite[] crouch = SlicePlayerSheet("Assets/Art/Sprites/Player_Crouch_6f_128x128.png", 128, 128, 6, playerPpu);
            Sprite[] fish  = SlicePlayerSheet("Assets/Art/Sprites/Player_FishCastReel_8f_128x128.png", 128, 128, 8, playerPpu);
            Sprite[] heal  = SlicePlayerSheet("Assets/Art/Sprites/Player_UpgradeHeal_8f_128x128.png", 128, 128, 8, playerPpu);

            SerializedObject soCtrl = new SerializedObject(playerCtrl);
            AssignSpriteArray(soCtrl, "idleFrames", idle);
            AssignSpriteArray(soCtrl, "walkFrames", walk);
            AssignSpriteArray(soCtrl, "runFrames", run);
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

        private static Sprite[] SlicePlayerSheet(string assetPath, int cellW, int cellH, int count, float ppu)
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

            var rects = new List<SpriteRect>(count);
            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            for (int i = 0; i < count; i++)
            {
                rects.Add(new SpriteRect
                {
                    name = baseName + "_" + i,
                    spriteID = GUID.Generate(),
                    rect = new Rect(i * cellW, 0, cellW, cellH),
                    alignment = SpriteAlignment.BottomCenter,
                    pivot = new Vector2(0.5f, 0f)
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
    }
}