using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using StrandedAngler.Core;
using StrandedAngler.Customization;
using StrandedAngler.Data;
using StrandedAngler.Fishing;
using StrandedAngler.NPC;
using StrandedAngler.Player;
using StrandedAngler.UI;
using StrandedAngler.Visuals;
using StrandedAngler.World;
using Object = UnityEngine.Object;

namespace StrandedAngler.EditorTools
{
    /// <summary>
    /// One-click scene & sprite setup for Stranded Angler: Wild Drift.
    /// Slices all transparent pixel sprite sheets (PPU=32, Point filter, Bottom-Center pivot),
    /// builds the wide 2D lakeside world with parallax forest & flickering campfire,
    /// and wires the Fisch-inspired 3-Line Hamburger Dropdown (Shop, Journal, Settings),
    /// animated proximity prompts, and overhead NPC Speech Bubble chat.
    /// </summary>
    public static class WildDriftSceneSetup
    {
        private const float UniversalPpu = 32f;

        [MenuItem("StrandedAngler/Setup Playable Prototype Scene")]
        public static void SetupPlayableScene()
        {
            EnsureTmpEssentials();

            // 1. Auto-slice all transparent pixel sprite sheets cleanly (PPU=32, Point filter, Bottom-Center)
            Sprite[] playerIdle = SliceSpriteGrid("Assets/Art/Sprites/Player_Idle_10f_128x128.png", 128, 128, 10, 44f);
            Sprite[] playerWalk = SliceSpriteGrid("Assets/Art/Sprites/Player_Walk_24f_128x128.png", 128, 128, 24, 44f);
            Sprite[] playerRun = SliceSpriteGrid("Assets/Art/Sprites/Player_Run_12f_128x128.png", 128, 128, 12, 44f);
            Sprite[] playerRunTrans = SliceSpriteGrid("Assets/Art/Sprites/Player_RunTransitions_8f_128x128.png", 128, 128, 8, 44f);
            Sprite[] playerCrouch = SliceSpriteGrid("Assets/Art/Sprites/Player_Crouch_6f_128x128.png", 128, 128, 6, 44f);
            Sprite[] playerJump = SliceSpriteGrid("Assets/Art/Sprites/Player_Jump_6f_128x128.png", 128, 128, 6, 44f);
            Sprite[] playerUpgradeHeal = SliceSpriteGrid("Assets/Art/Sprites/Player_UpgradeHeal_8f_128x128.png", 128, 128, 8, 44f);
            Sprite[] playerFishCastReel = SliceSpriteGrid("Assets/Art/Sprites/Player_FishCastReel_12f_128x128.png", 128, 128, 12, 44f);
            Sprite[] npcIdle = SliceSpriteGrid("Assets/Art/Sprites/NPC_Wanderer_Idle_8f_160x160.png", 160, 160, 8);
            Sprite[] treeBreeze = SliceSpriteGrid("Assets/Art/Sprites/Prop_PineTree_Breeze_6f_192x256.png", 192, 256, 6);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            CameraFollow2D camFollow = null;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 5.4f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.075f, 0.082f, 0.22f, 1f); // #131538 Midnight Navy
                cam.transform.position = new Vector3(-6f, 1.2f, -10f);
                camFollow = cam.gameObject.AddComponent<CameraFollow2D>();
            }

            // 2. Root Managers
            GameObject managers = new GameObject("--- MANAGERS ---");
            FishDatabase fishDb = managers.AddComponent<FishDatabase>();
            RodDatabase rodDb = managers.AddComponent<RodDatabase>();
            DayWeatherFSM weatherFsm = managers.AddComponent<DayWeatherFSM>();
            EcoHorrorManager ecoHorror = managers.AddComponent<EcoHorrorManager>();
            CustomizationManager customizer = managers.AddComponent<CustomizationManager>();
            FishingMinigameController fishing = managers.AddComponent<FishingMinigameController>();
            GameController gameController = managers.AddComponent<GameController>();

            AssignTextAsset(fishDb, "fishDatabaseJson", "Assets/Data/fish_database.json");
            AssignTextAsset(rodDb, "rodDatabaseJson", "Assets/Data/rod_database.json");
            AssignTextAsset(ecoHorror, "dialogueTreeJson", "Assets/Data/wanderer_dialogues.json");
            SetField(customizer, "rodDatabase", rodDb);

            // 3. World Environment (ground top aligned at y = -1.5f)
            Sprite sharedBox = EnsurePlaceholderSprite();
            GameObject world = new GameObject("World_2D_SideView");

            CreateBoxSprite(world.transform, "Ground_AutumnShore", sharedBox, new Vector3(-14f, -3.5f, 0f), new Vector3(60f, 4.0f, 1f), new Color(0.36f, 0.24f, 0.18f), -5);
            CreateBoxSprite(world.transform, "Ground_TopMoss", sharedBox, new Vector3(-14f, -1.52f, 0f), new Vector3(60f, 0.14f, 1f), new Color(0.75f, 0.42f, 0.18f), -4);
            CreateBoxSprite(world.transform, "Pier_Wood", sharedBox, new Vector3(22f, -1.62f, 0f), new Vector3(16f, 0.28f, 1f), new Color(0.45f, 0.30f, 0.21f), -3);
            CreateBoxSprite(world.transform, "Lake_Water", sharedBox, new Vector3(30f, -3.55f, 1f), new Vector3(36f, 3.8f, 1f), new Color(0.08f, 0.22f, 0.44f, 0.88f), -6);
            CreateBoxSprite(world.transform, "Lake_Surface", sharedBox, new Vector3(30f, -1.70f, 1f), new Vector3(36f, 0.12f, 1f), new Color(0.29f, 0.50f, 0.75f, 0.75f), -5);

            // 3b. Layered forest & lake fog
            GameObject fogParallax = BuildVegetation(world.transform, treeBreeze, sharedBox);

            // 3b-2. Stylized 16-bit daytime sky & mountain backdrop + harmonized daytime tree tints
            DayBackgroundSceneApplier.AddOrUpdateDayBackground(world.transform, cam);
            DayBackgroundSceneApplier.ApplyNaturalDockAndVegetationPolish(world.transform);

            // 3c. Camper Van & animated Campfire
            GameObject vanObj = CreateBoxSprite(world.transform, "CamperVan_Broken", sharedBox, new Vector3(-17f, -0.65f, 0f), new Vector3(3.6f, 1.7f, 1f), new Color(0.91f, 0.51f, 0.23f), -1);
            BuildCampfire(world.transform, sharedBox, -12.5f);

            // 4. NPC Mysterious Wanderer (Idle + Talking state controller)
            GameObject wandererObj = new GameObject("NPC_MysteriousWanderer");
            wandererObj.transform.SetParent(world.transform);
            wandererObj.transform.localPosition = new Vector3(5f, -1.5f, 0f);
            SpriteRenderer wandererSr = wandererObj.AddComponent<SpriteRenderer>();
            wandererSr.sortingOrder = 1;
            PixelSpriteAnimator npcAnim = wandererObj.AddComponent<PixelSpriteAnimator>();
            if (npcIdle.Length > 0)
            {
                wandererSr.sprite = npcIdle[0];
                SetSpriteArrayField(npcAnim, "frames", npcIdle);
                SetFloatField(npcAnim, "framesPerSecond", 6f);
            }
            else
            {
                wandererSr.sprite = sharedBox;
                wandererSr.color = new Color(0.18f, 0.25f, 0.32f);
            }
            WandererNpcController npcCtrl = wandererObj.AddComponent<WandererNpcController>();
            SetSpriteArrayField(npcCtrl, "idleFrames", npcIdle);

            // 5. Player Angler (Ozzbit-inspired animated sprite sheets)
            GameObject playerObj = new GameObject("Player_Angler");
            playerObj.transform.position = new Vector3(-6f, -1.5f, -0.2f);
            SpriteRenderer playerSr = playerObj.AddComponent<SpriteRenderer>();
            playerSr.sortingOrder = 3;
            if (playerIdle.Length > 0)
            {
                playerSr.sprite = playerIdle[0];
            }
            else
            {
                playerSr.sprite = sharedBox;
                playerSr.color = new Color(0.91f, 0.51f, 0.23f);
            }

            Rigidbody2D rb = playerObj.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            PixelSpriteAnimator playerPixAnim = playerObj.AddComponent<PixelSpriteAnimator>();
            PlayerMotionVfx2D playerMotionVfx = playerObj.AddComponent<PlayerMotionVfx2D>();
            PlayerController2D playerCtrl = playerObj.AddComponent<PlayerController2D>();

            SetField(playerCtrl, "spriteRenderer", playerSr);
            SetField(playerCtrl, "pixelAnimator", playerPixAnim);
            SetField(playerCtrl, "motionVfx", playerMotionVfx);
            SetSpriteArrayField(playerCtrl, "idleFrames", playerIdle);
            SetSpriteArrayField(playerCtrl, "walkFrames", playerWalk);
            SetSpriteArrayField(playerCtrl, "runFrames", playerRun);
            SetSpriteArrayField(playerCtrl, "runTransitionFrames", playerRunTrans);
            SetSpriteArrayField(playerCtrl, "crouchFrames", playerCrouch);
            SetSpriteArrayField(playerCtrl, "jumpFrames", playerJump);
            SetSpriteArrayField(playerCtrl, "upgradeHealFrames", playerUpgradeHeal);
            SetSpriteArrayField(playerCtrl, "fishCastReelFrames", playerFishCastReel);
            if (playerIdle.Length > 0)
            {
                SetSpriteArrayField(playerPixAnim, "frames", playerIdle);
                SetFloatField(playerPixAnim, "framesPerSecond", 8f);
            }

            SetField(customizer, "vanBodyRenderer", vanObj.GetComponent<SpriteRenderer>());

            // 5b. Camera follow
            if (camFollow != null)
            {
                SetField(camFollow, "target", playerObj.transform);
                SetFloatField(camFollow, "minX", -30f);
                SetFloatField(camFollow, "maxX", 30f);
                SetFloatField(camFollow, "fixedY", 1.2f);
            }

            // 6. EventSystem (Input System compatible)
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }

            // 7. Canvas HUD
            GameObject canvasObj = new GameObject("HUD_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasObj.AddComponent<GraphicRaycaster>();

            GameHUDController hud = canvasObj.AddComponent<GameHUDController>();

            // 7a. Animated World Proximity Prompts (rendered underneath modals & dropdown)
            GameObject promptsRoot = CreateStretchContainer(canvasObj.transform, "ProximityPrompts_Layer");
            BuildProximityPrompt(promptsRoot.transform, "Prompt_Campfire", null, new Vector3(-14.5f, -1.5f, 0f), new Vector3(0f, 2.4f, 0f), -22f, -9f,
                "[E] Rest Until Next Day", new Color(0.91f, 0.51f, 0.23f, 1f));
            BuildProximityPrompt(promptsRoot.transform, "Prompt_Wanderer", wandererObj.transform, Vector3.zero, new Vector3(0f, 3.65f, 0f), 2f, 8f,
                "[E] Talk & Sell Fish", new Color(0.29f, 0.89f, 0.60f, 1f));
            BuildProximityPrompt(promptsRoot.transform, "Prompt_Pier", null, new Vector3(27.8f, -1.5f, 0f), new Vector3(0f, 1.9f, 0f), 25.0f, 32f,
                "[E] Cast Fishing Line", new Color(0.49f, 0.78f, 1f, 1f));

            // 7b. Overhead NPC Speech Bubble Chat (Sell Fish & Lore only)
            NpcSpeechBubbleUI speechBubble = BuildWandererSpeechBubble(canvasObj.transform, wandererObj.transform, hud);

            // 7c. Top HUD Texts (offset cleanly to the right of the 3-Line Hamburger button)
            TMP_Text topLeft = CreateText(canvasObj.transform, "DayWeatherText", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98, -32), new Vector2(780, 40), "Day 1 | Autumn | Lake Haze: 0%", 25, TextAlignmentOptions.Left);
            TMP_Text statsHud = CreateText(canvasObj.transform, "StatsHudText", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98, -68), new Vector2(860, 32), "Rod: Driftwood Rod | Luck 10% | Focus Bar 18%", 19, TextAlignmentOptions.Left);
            TMP_Text topRight = CreateText(canvasObj.transform, "CoinsBucketText", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36, -32), new Vector2(760, 40), "Coins: 0g | Bucket: 0 | Journal: 0/20", 25, TextAlignmentOptions.Right);
            TMP_Text bottomPrompt = CreateText(canvasObj.transform, "BottomPromptText", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 36), new Vector2(1400, 40), "Move: [A/D]   Run: [Shift]   Crouch: [S]   Hop: [Space]   Interact: [E]   Top-Left [Menu]: Shop & Settings", 21, TextAlignmentOptions.Center);
            PlaceCornerText(topLeft, 0f, new Vector2(98, -32));
            PlaceCornerText(statsHud, 0f, new Vector2(98, -68));
            PlaceCornerText(topRight, 1f, new Vector2(-36, -32));

            // 7d. Fisch-Style Top-Left 3-Line Hamburger Button & Slide-Down Tray
            HamburgerDropdownUI hamburgerMenu = BuildHamburgerMenu(canvasObj.transform, hud);

            // 7e. Fishing Focus Bar Panel
            GameObject focusPanel = CreatePanel(canvasObj.transform, "FocusBarPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 120), new Vector2(640, 74), new Color(0.07f, 0.08f, 0.20f, 0.94f));
            GameObject trackObj = CreatePanel(focusPanel.transform, "BarTrack", new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(580, 26), new Color(0.04f, 0.05f, 0.12f, 1f));
            GameObject zoneObj = CreatePanel(trackObj.transform, "FocusZone", new Vector2(0.4f, 0f), new Vector2(0.6f, 1f), Vector2.zero, Vector2.zero, new Color(0.29f, 0.89f, 0.60f, 0.78f));
            GameObject fishMarker = CreatePanel(trackObj.transform, "FishMarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 24), new Color(0.91f, 0.51f, 0.23f, 1f));

            GameObject progressBg = CreatePanel(focusPanel.transform, "ProgressBg", new Vector2(0.5f, 0.22f), new Vector2(0.5f, 0.22f), Vector2.zero, new Vector2(580, 12), new Color(0.15f, 0.16f, 0.28f, 1f));
            GameObject progressFillObj = CreatePanel(progressBg.transform, "ProgressFill", new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Color(0.49f, 0.78f, 1f, 1f));
            Image progressImg = progressFillObj.GetComponent<Image>();
            progressImg.type = Image.Type.Filled;
            progressImg.fillMethod = Image.FillMethod.Horizontal;

            // 7f. Catch Decision Card
            GameObject catchPanel = CreatePanel(canvasObj.transform, "CatchDecisionPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 330), new Color(0.07f, 0.08f, 0.20f, 0.97f));
            TMP_Text catchTitle = CreateText(catchPanel.transform, "CatchTitle", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(580, 44), "Caught Fish!", 28, TextAlignmentOptions.Center);
            TMP_Text catchFacts = CreateText(catchPanel.transform, "CatchFacts", new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(580, 145), "Facts...", 20, TextAlignmentOptions.Center);
            Button btnKeep = CreateButton(catchPanel.transform, "KeepBtn", new Vector2(-145, -112), new Vector2(230, 48), "Keep (Sell to Wanderer)", new Color(0.91f, 0.51f, 0.23f));
            Button btnRelease = CreateButton(catchPanel.transform, "ReleaseBtn", new Vector2(145, -112), new Vector2(230, 48), "Catch & Release (+Eco)", new Color(0.29f, 0.89f, 0.60f));
            UnityEventTools.AddPersistentListener(btnKeep.onClick, hud.OnClickKeepFish);
            UnityEventTools.AddPersistentListener(btnRelease.onClick, hud.OnClickReleaseFish);

            // 7g. Standalone Shop & Upgrades Modal (opened from Hamburger Menu)
            ModalPopAnimator shopModal = BuildShopModal(canvasObj.transform, hud, out TMP_Text shopStatsText, out TMP_Text shopFeedbackText);

            // 7h. Standalone Field Journal Modal (opened from Hamburger Menu or [J])
            ModalPopAnimator journalModal = BuildJournalModal(canvasObj.transform, hud, out TMP_Text journalBody);

            // 7i. Standalone Settings Modal (opened from Hamburger Menu)
            ModalPopAnimator settingsModal = BuildSettingsModal(canvasObj.transform, hud, gameController, weatherFsm, fogParallax, out SettingsPanelUI settingsUi);

            // 8. Wire HUD & GameController references
            SetField(hud, "gameController", gameController);
            SetField(hud, "fishingController", fishing);
            SetField(hud, "dayWeatherFsm", weatherFsm);
            SetField(hud, "fishDatabase", fishDb);
            SetField(hud, "customizationManager", customizer);
            SetField(hud, "ecoHorrorManager", ecoHorror);
            SetField(hud, "dayWeatherText", topLeft);
            SetField(hud, "coinsBucketText", topRight);
            SetField(hud, "statsHudText", statsHud);
            SetField(hud, "bottomPromptText", bottomPrompt);
            SetField(hud, "hamburgerDropdown", hamburgerMenu);
            SetField(hud, "shopModal", shopModal);
            SetField(hud, "shopStatsText", shopStatsText);
            SetField(hud, "shopFeedbackText", shopFeedbackText);
            SetField(hud, "journalModal", journalModal);
            SetField(hud, "journalBodyText", journalBody);
            SetField(hud, "settingsModal", settingsModal);
            SetField(hud, "settingsPanelUi", settingsUi);
            SetField(hud, "wandererSpeechBubble", speechBubble);
            SetField(hud, "focusBarPanel", focusPanel);
            SetField(hud, "focusZoneRect", zoneObj.GetComponent<RectTransform>());
            SetField(hud, "fishMarkerRect", fishMarker.GetComponent<RectTransform>());
            SetField(hud, "catchProgressFill", progressImg);
            SetField(hud, "catchDecisionPanel", catchPanel);
            SetField(hud, "catchTitleText", catchTitle);
            SetField(hud, "catchFactsText", catchFacts);

            SetField(gameController, "playerController", playerCtrl);
            SetField(gameController, "fishingController", fishing);
            SetField(gameController, "fishDatabase", fishDb);
            SetField(gameController, "dayWeatherFsm", weatherFsm);
            SetField(gameController, "ecoHorrorManager", ecoHorror);
            SetField(gameController, "customizationManager", customizer);
            SetField(gameController, "hudController", hud);

            // Apply detailed Campfire/Van props, 4-phase Fishing Bobber VFX, Side-Offset Pier Prompt & Underwater Indonesian Fish
            DayBackgroundSceneApplier.ApplyCampfireAndVanProps(world.transform);
            DayBackgroundSceneApplier.ApplyFishingBobberVfx(world.transform);
            DayBackgroundSceneApplier.ApplyUnderwaterIndonesianFishAndUiIcons(world.transform);

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Scenes"));
            const string scenePath = "Assets/Scenes/MainLakePrototype.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            Debug.Log("[WildDriftSceneSetup] ALL SETUP & SLICING SUCCEEDED: " + scenePath);
        }

        // ---------------------------------------------------------------------------------
        // UI Builders (Proximity Prompts, Speech Bubble, Hamburger Dropdown, Shop, Settings)
        // ---------------------------------------------------------------------------------

        private static GameObject CreateStretchContainer(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private static ProximityPrompt2D BuildProximityPrompt(Transform parent, string name, Transform target,
            Vector3 worldPos, Vector3 worldOffset, float minX, float maxX, string label, Color accentColor)
        {
            GameObject card = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(270, 44), new Color(0.06f, 0.07f, 0.19f, 0.94f));
            card.AddComponent<CanvasGroup>();

            CreatePanel(card.transform, "AccentBar", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(4f, 0f), new Vector2(8f, 0f), accentColor);

            TMP_Text txt = CreateText(card.transform, "PromptText", Vector2.zero, Vector2.one,
                new Vector2(6f, 0f), new Vector2(-16f, 0f), label, 19, TextAlignmentOptions.Center);
            txt.fontStyle = FontStyles.Bold;

            ProximityPrompt2D prompt = card.AddComponent<ProximityPrompt2D>();
            if (target != null) SetField(prompt, "targetTransform", target);
            SetVector3Field(prompt, "worldPosition", worldPos);
            SetVector3Field(prompt, "worldOffset", worldOffset);
            SetFloatField(prompt, "triggerMinX", minX);
            SetFloatField(prompt, "triggerMaxX", maxX);
            SetField(prompt, "labelText", txt);
            return prompt;
        }

        private static NpcSpeechBubbleUI BuildWandererSpeechBubble(Transform parent, Transform npcTransform, GameHUDController hud)
        {
            GameObject border = CreatePanel(parent, "WandererSpeechBubble", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(600, 246), new Color(0.29f, 0.89f, 0.60f, 0.45f));
            RectTransform borderRt = border.GetComponent<RectTransform>();
            borderRt.pivot = new Vector2(0.5f, 0f);
            border.AddComponent<CanvasGroup>();

            // Pointer diamond tail pointing down toward the Ghost's hood
            GameObject tail = CreatePanel(border.transform, "BubbleTail", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, -6f), new Vector2(18f, 18f), new Color(0.06f, 0.08f, 0.20f, 0.98f));
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            GameObject inner = CreatePanel(border.transform, "BubbleInner", Vector2.zero, Vector2.one,
                Vector2.zero, new Vector2(-6f, -6f), new Color(0.06f, 0.08f, 0.20f, 0.97f));

            TMP_Text speaker = CreateText(inner.transform, "SpeakerText", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -22f), new Vector2(320f, 30f), "The Mysterious Wanderer", 20, TextAlignmentOptions.Left);
            PlaceCornerText(speaker, 0f, new Vector2(18f, -22f));
            speaker.color = new Color(0.29f, 0.89f, 0.60f, 1f);
            speaker.fontStyle = FontStyles.Bold;

            TMP_Text bucketBadge = CreateText(inner.transform, "BucketBadgeText", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, -22f), new Vector2(240f, 30f), "Bucket: Empty (0g)", 18, TextAlignmentOptions.Right);
            PlaceCornerText(bucketBadge, 1f, new Vector2(-18f, -22f));
            bucketBadge.color = new Color(0.91f, 0.51f, 0.23f, 1f);

            TMP_Text line = CreateText(inner.transform, "SpeechLineText", new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f),
                Vector2.zero, new Vector2(552f, 110f), "...", 19, TextAlignmentOptions.TopLeft);

            Button btnSell = CreateButton(inner.transform, "SellAllBtn", new Vector2(-182f, -88f), new Vector2(186f, 40f),
                "Sell All Fish", new Color(0.29f, 0.89f, 0.60f, 1f));
            Button btnLore = CreateButton(inner.transform, "AskFogBtn", new Vector2(12f, -88f), new Vector2(176f, 40f),
                "Ask About Fog", new Color(0.49f, 0.78f, 1f, 1f));
            Button btnLeave = CreateLightTextButton(inner.transform, "LeaveBtn", new Vector2(198f, -88f), new Vector2(160f, 40f),
                "Leave", new Color(0.26f, 0.28f, 0.40f, 1f));

            UnityEventTools.AddPersistentListener(btnSell.onClick, hud.OnClickSellBucket);
            UnityEventTools.AddPersistentListener(btnLore.onClick, hud.OnClickAskWandererLore);
            UnityEventTools.AddPersistentListener(btnLeave.onClick, hud.OnClickCloseWanderer);

            NpcSpeechBubbleUI bubbleUi = border.AddComponent<NpcSpeechBubbleUI>();
            SetField(bubbleUi, "npcTarget", npcTransform);
            SetVector3Field(bubbleUi, "headWorldOffset", new Vector3(0f, 3.75f, 0f));
            SetField(bubbleUi, "speakerText", speaker);
            SetField(bubbleUi, "bucketBadgeText", bucketBadge);
            SetField(bubbleUi, "speechLineText", line);
            return bubbleUi;
        }

        private static HamburgerDropdownUI BuildHamburgerMenu(Transform parent, GameHUDController hud)
        {
            GameObject root = new GameObject("HamburgerMenu_FischStyle", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 1f);
            rootRt.anchorMax = new Vector2(0f, 1f);
            rootRt.pivot = new Vector2(0f, 1f);
            rootRt.anchoredPosition = Vector2.zero;
            rootRt.sizeDelta = Vector2.zero;

            // 3-Line Hamburger Icon Button (Top-Left corner)
            GameObject btnFrame = CreatePanel(root.transform, "HamburgerBtn", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -20f), new Vector2(56f, 56f), new Color(0.08f, 0.10f, 0.24f, 0.96f));
            RectTransform btnRt = btnFrame.GetComponent<RectTransform>();
            btnRt.pivot = new Vector2(0f, 1f);
            Button toggleBtn = btnFrame.AddComponent<Button>();

            Image bar1 = CreatePanel(btnFrame.transform, "Bar_1", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 11f), new Vector2(30f, 4f), new Color(0.96f, 0.94f, 0.90f, 1f)).GetComponent<Image>();
            Image bar2 = CreatePanel(btnFrame.transform, "Bar_2", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(30f, 4f), new Color(0.96f, 0.94f, 0.90f, 1f)).GetComponent<Image>();
            Image bar3 = CreatePanel(btnFrame.transform, "Bar_3", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -11f), new Vector2(30f, 4f), new Color(0.96f, 0.94f, 0.90f, 1f)).GetComponent<Image>();

            // Downward Sliding Dropdown Tray
            GameObject tray = CreatePanel(root.transform, "DropdownTray", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -84f), new Vector2(228f, 186f), new Color(0.06f, 0.08f, 0.20f, 0.97f));
            RectTransform trayRt = tray.GetComponent<RectTransform>();
            trayRt.pivot = new Vector2(0f, 1f);
            CanvasGroup trayCg = tray.AddComponent<CanvasGroup>();

            Button btnShop = CreateButton(tray.transform, "MenuShopBtn", new Vector2(0f, 56f), new Vector2(204f, 46f),
                "SHOP", new Color(0.91f, 0.51f, 0.23f, 1f));
            Button btnJournal = CreateButton(tray.transform, "MenuJournalBtn", Vector2.zero, new Vector2(204f, 46f),
                "JOURNAL", new Color(0.29f, 0.89f, 0.60f, 1f));
            Button btnSettings = CreateButton(tray.transform, "MenuSettingsBtn", new Vector2(0f, -56f), new Vector2(204f, 46f),
                "SETTINGS", new Color(0.49f, 0.78f, 1f, 1f));

            UnityEventTools.AddPersistentListener(toggleBtn.onClick, hud.OnClickToggleHamburgerMenu);
            UnityEventTools.AddPersistentListener(btnShop.onClick, hud.OnClickMenuOpenShop);
            UnityEventTools.AddPersistentListener(btnJournal.onClick, hud.OnClickMenuOpenJournal);
            UnityEventTools.AddPersistentListener(btnSettings.onClick, hud.OnClickMenuOpenSettings);

            HamburgerDropdownUI dropdown = root.AddComponent<HamburgerDropdownUI>();
            SetField(dropdown, "dropdownTray", trayRt);
            SetField(dropdown, "dropdownCanvasGroup", trayCg);
            SetFloatField(dropdown, "openAnchoredY", -84f);
            SetFloatField(dropdown, "closedAnchoredY", -52f);
            SetObjectArrayField(dropdown, "iconBars", new Object[] { bar1, bar2, bar3 });
            return dropdown;
        }

        private static ModalPopAnimator BuildShopModal(Transform parent, GameHUDController hud,
            out TMP_Text shopStatsText, out TMP_Text shopFeedbackText)
        {
            GameObject panel = CreatePanel(parent, "ShopModal", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(960f, 560f), new Color(0.06f, 0.08f, 0.20f, 0.98f));
            panel.AddComponent<CanvasGroup>();
            ModalPopAnimator anim = panel.AddComponent<ModalPopAnimator>();

            TMP_Text header = CreateText(panel.transform, "ShopHeader", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(880f, 42f), "ANGLER SHOP & CHARACTER UPGRADES", 27, TextAlignmentOptions.Center);
            header.fontStyle = FontStyles.Bold;
            header.color = new Color(0.91f, 0.51f, 0.23f, 1f);

            shopStatsText = CreateText(panel.transform, "ShopStatsBody", new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f),
                Vector2.zero, new Vector2(890f, 320f), "", 19, TextAlignmentOptions.TopLeft);

            shopFeedbackText = CreateText(panel.transform, "ShopFeedbackText", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 114f), new Vector2(880f, 32f), "Select an upgrade below.", 18, TextAlignmentOptions.Center);

            Button btnRod = CreateButton(panel.transform, "UpgradeRodBtn", new Vector2(-345f, -225f), new Vector2(165f, 48f),
                "Upgrade Rod", new Color(0.91f, 0.51f, 0.23f, 1f));
            Button btnLuck = CreateButton(panel.transform, "UpgradeLuckBtn", new Vector2(-172f, -225f), new Vector2(165f, 48f),
                "Luck +", new Color(0.96f, 0.90f, 0.45f, 1f));
            Button btnFocus = CreateButton(panel.transform, "UpgradeFocusBtn", new Vector2(0f, -225f), new Vector2(165f, 48f),
                "Focus Control +", new Color(0.49f, 0.78f, 1f, 1f));
            Button btnVan = CreateButton(panel.transform, "PaintVanBtn", new Vector2(172f, -225f), new Vector2(165f, 48f),
                "Paint Van", new Color(0.29f, 0.89f, 0.60f, 1f));
            Button btnClose = CreateLightTextButton(panel.transform, "CloseShopBtn", new Vector2(345f, -225f), new Vector2(165f, 48f),
                "Close", new Color(0.26f, 0.28f, 0.40f, 1f));

            UnityEventTools.AddPersistentListener(btnRod.onClick, hud.OnClickUpgradeRod);
            UnityEventTools.AddPersistentListener(btnLuck.onClick, hud.OnClickUpgradeLuck);
            UnityEventTools.AddPersistentListener(btnFocus.onClick, hud.OnClickUpgradeFocusControl);
            UnityEventTools.AddPersistentListener(btnVan.onClick, hud.OnClickSwitchVanSkin);
            UnityEventTools.AddPersistentListener(btnClose.onClick, hud.CloseAllModals);

            return anim;
        }

        private static ModalPopAnimator BuildJournalModal(Transform parent, GameHUDController hud, out TMP_Text journalBody)
        {
            GameObject panel = CreatePanel(parent, "JournalModal", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(840f, 560f), new Color(0.06f, 0.08f, 0.20f, 0.98f));
            panel.AddComponent<CanvasGroup>();
            ModalPopAnimator anim = panel.AddComponent<ModalPopAnimator>();

            TMP_Text header = CreateText(panel.transform, "JournalHeader", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(760f, 44f), "IUCN WILDLIFE & FISH FIELD JOURNAL", 26, TextAlignmentOptions.Center);
            header.fontStyle = FontStyles.Bold;
            header.color = new Color(0.29f, 0.89f, 0.60f, 1f);

            journalBody = CreateText(panel.transform, "JournalBody", new Vector2(0.5f, 0.50f), new Vector2(0.5f, 0.50f),
                Vector2.zero, new Vector2(760f, 395f), "", 18, TextAlignmentOptions.TopLeft);

            Button btnClose = CreateLightTextButton(panel.transform, "CloseJournalBtn", new Vector2(0f, -236f), new Vector2(200f, 44f),
                "Close [J / Esc]", new Color(0.26f, 0.28f, 0.40f, 1f));
            UnityEventTools.AddPersistentListener(btnClose.onClick, hud.CloseAllModals);

            return anim;
        }

        private static ModalPopAnimator BuildSettingsModal(Transform parent, GameHUDController hud,
            GameController gameController, DayWeatherFSM weatherFsm, GameObject fogParallax, out SettingsPanelUI settingsUi)
        {
            GameObject panel = CreatePanel(parent, "SettingsModal", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(680f, 480f), new Color(0.06f, 0.08f, 0.20f, 0.98f));
            panel.AddComponent<CanvasGroup>();
            ModalPopAnimator anim = panel.AddComponent<ModalPopAnimator>();
            settingsUi = panel.AddComponent<SettingsPanelUI>();

            TMP_Text header = CreateText(panel.transform, "SettingsHeader", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(600f, 42f), "GAME SETTINGS", 27, TextAlignmentOptions.Center);
            header.fontStyle = FontStyles.Bold;
            header.color = new Color(0.49f, 0.78f, 1f, 1f);

            TMP_Text volLabel = CreateText(panel.transform, "VolumeValueText", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 132f), new Vector2(540f, 32f), "Master Volume: 85%", 20, TextAlignmentOptions.Left);
            Slider volSlider = BuildUiSlider(panel.transform, "MasterVolumeSlider", new Vector2(0f, 92f), new Vector2(540f, 26f), 0.85f);

            Button btnAtmos = CreateButton(panel.transform, "AtmosphereToggleBtn", new Vector2(0f, 30f), new Vector2(540f, 46f),
                "Atmosphere & Fog FX: ON", new Color(0.49f, 0.78f, 1f, 1f));
            TMP_Text atmosLabel = btnAtmos.GetComponentInChildren<TMP_Text>();

            Button btnAutoDay = CreateButton(panel.transform, "AutoDayToggleBtn", new Vector2(0f, -28f), new Vector2(540f, 46f),
                "Auto Day-Cycle: ON", new Color(0.29f, 0.89f, 0.60f, 1f));
            TMP_Text autoDayLabel = btnAutoDay.GetComponentInChildren<TMP_Text>();

            Button btnReset = CreateLightTextButton(panel.transform, "ResetSaveBtn", new Vector2(0f, -88f), new Vector2(540f, 46f),
                "Reset Save Data", new Color(0.58f, 0.28f, 0.24f, 1f));
            TMP_Text resetLabel = btnReset.GetComponentInChildren<TMP_Text>();
            Image resetBg = btnReset.GetComponent<Image>();

            TMP_Text statusText = CreateText(panel.transform, "SettingsStatusText", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -144f), new Vector2(580f, 46f), "Adjust audio, atmosphere, or reset test progress safely.", 17, TextAlignmentOptions.Center);

            Button btnBackDash = CreateLightTextButton(panel.transform, "BackToDashboardBtn", new Vector2(-132f, -198f), new Vector2(246f, 44f),
                "Back to Dashboard", new Color(0.22f, 0.34f, 0.54f, 1f));

            Button btnClose = CreateLightTextButton(panel.transform, "CloseSettingsBtn", new Vector2(138f, -198f), new Vector2(210f, 44f),
                "Close", new Color(0.26f, 0.28f, 0.40f, 1f));

            UnityEventTools.AddPersistentListener(btnAtmos.onClick, settingsUi.OnClickToggleAtmosphere);
            UnityEventTools.AddPersistentListener(btnAutoDay.onClick, settingsUi.OnClickToggleAutoDay);
            UnityEventTools.AddPersistentListener(btnReset.onClick, settingsUi.OnClickResetSaveData);
            UnityEventTools.AddPersistentListener(btnBackDash.onClick, hud.OnClickReturnToDashboard);
            UnityEventTools.AddPersistentListener(btnClose.onClick, hud.CloseAllModals);

            SetField(settingsUi, "gameController", gameController);
            SetField(settingsUi, "dayWeatherFsm", weatherFsm);
            SetField(settingsUi, "fogParallaxRoot", fogParallax);
            SetField(settingsUi, "hudController", hud);
            SetField(settingsUi, "volumeSlider", volSlider);
            SetField(settingsUi, "volumeValueText", volLabel);
            SetField(settingsUi, "atmosphereBtnLabel", atmosLabel);
            SetField(settingsUi, "autoDayBtnLabel", autoDayLabel);
            SetField(settingsUi, "resetSaveButtonBg", resetBg);
            SetField(settingsUi, "resetSaveBtnLabel", resetLabel);
            SetField(settingsUi, "settingsStatusText", statusText);
            SetField(settingsUi, "backToDashboardButton", btnBackDash);

            return anim;
        }

        private static Slider BuildUiSlider(Transform parent, string name, Vector2 pos, Vector2 size, float initialVal)
        {
            GameObject root = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                pos, size, new Color(0.14f, 0.16f, 0.28f, 1f));

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = Vector2.zero;
            fillAreaRt.anchorMax = Vector2.one;
            fillAreaRt.offsetMin = new Vector2(6f, 5f);
            fillAreaRt.offsetMax = new Vector2(-6f, -5f);

            GameObject fill = CreatePanel(fillArea.transform, "Fill", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Color(0.29f, 0.89f, 0.60f, 1f));

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(root.transform, false);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            GameObject handle = CreatePanel(handleArea.transform, "Handle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(18f, size.y + 8f), new Color(0.96f, 0.94f, 0.90f, 1f));

            Slider slider = root.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.value = initialVal;
            return slider;
        }

        // ---------------------------------------------------------------------------------
        // Forest / vegetation builders
        // ---------------------------------------------------------------------------------

        private static GameObject BuildVegetation(Transform worldRoot, Sprite[] treeFrames, Sprite box)
        {
            var rng = new System.Random(20260612);

            GameObject fog = CreateParallaxLayer(worldRoot, "Parallax_Fog", 0.45f);
            CreateBoxSprite(fog.transform, "Fog_Band_Low", box, new Vector3(0f, -0.2f, 0f), new Vector3(70f, 2.6f, 1f), new Color(0.55f, 0.72f, 0.90f, 0.07f), -22);
            CreateBoxSprite(fog.transform, "Fog_Band_High", box, new Vector3(4f, 1.6f, 0f), new Vector3(70f, 1.8f, 1f), new Color(0.55f, 0.72f, 0.90f, 0.045f), -21);

            if (treeFrames == null || treeFrames.Length == 0) return fog;

            GameObject far = CreateParallaxLayer(worldRoot, "Parallax_Far_Forest", 0.6f);
            ScatterTrees(far.transform, treeFrames, rng, -26f, 26f, 1.4f, 2.6f, 0.45f, 0.85f, -1.35f,
                new Color(0.17f, 0.23f, 0.40f, 1f), new Color(0.25f, 0.32f, 0.50f, 1f), -30, null);

            GameObject mid = CreateParallaxLayer(worldRoot, "Parallax_Mid_Forest", 0.3f);
            ScatterTrees(mid.transform, treeFrames, rng, -34f, 34f, 1.8f, 3.4f, 0.65f, 1.05f, -1.4f,
                new Color(0.38f, 0.44f, 0.60f, 1f), new Color(0.52f, 0.56f, 0.70f, 1f), -15, null);

            GameObject near = new GameObject("Near_Forest");
            near.transform.SetParent(worldRoot, false);
            var blocked = new List<Vector2>
            {
                new Vector2(-20.5f, -10.5f),
                new Vector2(1f, 9f)
            };
            ScatterTrees(near.transform, treeFrames, rng, -42f, 12f, 2.0f, 4.2f, 0.38f, 1.2f, -1.5f,
                new Color(0.80f, 0.80f, 0.86f, 1f), new Color(1f, 1f, 1f, 1f), -3, blocked);

            GameObject fore = CreateParallaxLayer(worldRoot, "Parallax_Foreground", -0.15f);
            ScatterTrees(fore.transform, treeFrames, rng, -44f, 44f, 5f, 9f, 0.22f, 0.4f, -1.95f,
                new Color(0.06f, 0.08f, 0.17f, 1f), new Color(0.12f, 0.14f, 0.26f, 1f), 6, null);

            return fog;
        }

        private static GameObject CreateParallaxLayer(Transform parent, string name, float factor)
        {
            GameObject layer = new GameObject(name);
            layer.transform.SetParent(parent, false);
            ParallaxLayer p = layer.AddComponent<ParallaxLayer>();
            SetFloatField(p, "factor", factor);
            return layer;
        }

        private static void ScatterTrees(Transform parent, Sprite[] frames, System.Random rng,
            float startX, float endX, float minGap, float maxGap, float minScale, float maxScale,
            float baseY, Color tintA, Color tintB, int sortBase, List<Vector2> blocked)
        {
            float x = startX;
            int index = 0;
            while (x <= endX)
            {
                x += Mathf.Lerp(minGap, maxGap, (float)rng.NextDouble());
                if (IsBlocked(x, blocked)) continue;

                float t = (float)rng.NextDouble();
                float height = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                float width = height * Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble());
                bool flip = rng.NextDouble() < 0.5;
                float yJitter = ((float)rng.NextDouble() - 0.5f) * 0.12f;

                GameObject tree = new GameObject($"Tree_{index:00}");
                tree.transform.SetParent(parent, false);
                tree.transform.localPosition = new Vector3(x, baseY + yJitter, 0f);
                tree.transform.localScale = new Vector3(width, height, 1f);

                SpriteRenderer sr = tree.AddComponent<SpriteRenderer>();
                sr.sprite = frames[0];
                sr.flipX = flip;
                sr.color = Color.Lerp(tintA, tintB, t);
                sr.sortingOrder = sortBase + (index % 4);

                PixelSpriteAnimator anim = tree.AddComponent<PixelSpriteAnimator>();
                SetSpriteArrayField(anim, "frames", frames);
                SetFloatField(anim, "framesPerSecond", Mathf.Lerp(3.8f, 6.8f, (float)rng.NextDouble()));
                SetIntField(anim, "startFrameOffset", rng.Next(0, frames.Length));

                index++;
            }
        }

        private static bool IsBlocked(float x, List<Vector2> blocked)
        {
            if (blocked == null) return false;
            foreach (Vector2 range in blocked)
            {
                if (x >= range.x && x <= range.y) return true;
            }
            return false;
        }

        private static void BuildCampfire(Transform parent, Sprite box, float x)
        {
            GameObject fire = new GameObject("Campfire");
            fire.transform.SetParent(parent, false);
            fire.transform.localPosition = new Vector3(x, -1.5f, 0f);

            GameObject logA = CreateBoxSprite(fire.transform, "Log_A", box, new Vector3(-0.1f, 0.09f, 0f), new Vector3(0.95f, 0.17f, 1f), new Color(0.36f, 0.24f, 0.18f), 0);
            GameObject logB = CreateBoxSprite(fire.transform, "Log_B", box, new Vector3(0.1f, 0.09f, 0f), new Vector3(0.95f, 0.17f, 1f), new Color(0.30f, 0.20f, 0.15f), 0);
            logA.transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
            logB.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);

            GameObject outer = CreateBoxSprite(fire.transform, "Flame_Outer", box, new Vector3(0f, 0.12f + 0.375f, 0f), new Vector3(0.5f, 0.75f, 1f), new Color(0.91f, 0.40f, 0.12f, 0.95f), 1);
            GameObject middle = CreateBoxSprite(fire.transform, "Flame_Mid", box, new Vector3(0f, 0.12f + 0.275f, 0f), new Vector3(0.34f, 0.55f, 1f), new Color(0.96f, 0.62f, 0.20f, 1f), 2);
            GameObject inner = CreateBoxSprite(fire.transform, "Flame_Inner", box, new Vector3(0f, 0.12f + 0.17f, 0f), new Vector3(0.18f, 0.34f, 1f), new Color(1f, 0.88f, 0.50f, 1f), 3);

            CampfireFlicker flicker = fire.AddComponent<CampfireFlicker>();
            SetTransformArrayField(flicker, "flames", new[] { outer.transform, middle.transform, inner.transform });
        }

        // ---------------------------------------------------------------------------------
        // Low-level Sprite / UI / Serialization Helpers
        // ---------------------------------------------------------------------------------

        private static Sprite[] SliceSpriteGrid(string assetPath, int cellW, int cellH, int count, float ppu = UniversalPpu)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[WildDriftSceneSetup] Missing sprite sheet: {assetPath}");
                return Array.Empty<Sprite>();
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return Array.Empty<Sprite>();

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = ppu;
            importer.maxTextureSize = 4096;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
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
                    name = $"{baseName}_{i}",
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

        private static Sprite EnsurePlaceholderSprite()
        {
            const string assetPath = "Assets/Art/PlaceholderWhite.png";
            string fullPath = Path.Combine(Application.dataPath, "Art", "PlaceholderWhite.png");
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            if (!File.Exists(fullPath))
            {
                Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 4f;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static GameObject CreateBoxSprite(Transform parent, string name, Sprite spr, Vector3 pos, Vector3 scale, Color color, int sortOrder)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.color = color;
            sr.sortingOrder = sortOrder;
            return go;
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static void EnsureTmpEssentials()
        {
            string tmpDir = Path.Combine(Application.dataPath, "TextMesh Pro");
            if (Directory.Exists(tmpDir)) return;

            var pkgInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Settings).Assembly);
            string resolved = pkgInfo != null ? pkgInfo.resolvedPath : string.Empty;
            string pkgPath = string.IsNullOrEmpty(resolved)
                ? string.Empty
                : Path.Combine(resolved, "Package Resources", "TMP Essential Resources.unitypackage");

            if (!string.IsNullOrEmpty(pkgPath) && File.Exists(pkgPath))
            {
                UnityEditor.AssetPackage.Package.Import(pkgPath, false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static TMP_Text CreateText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, string content, float fontSize, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (font == null && TMP_Settings.instance != null)
                font = TMP_Settings.defaultFontAsset;
            if (font != null) tmp.font = font;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = new Color(0.96f, 0.94f, 0.90f, 1f);
            return tmp;
        }

        private static Button CreateButton(Transform parent, string name, Vector2 pos, Vector2 size, string label, Color bgColor)
        {
            GameObject go = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, bgColor);
            Button btn = go.AddComponent<Button>();
            TMP_Text txt = CreateText(go.transform, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, label, 18, TextAlignmentOptions.Center);
            txt.color = new Color(0.05f, 0.06f, 0.14f, 1f);
            txt.fontStyle = FontStyles.Bold;
            return btn;
        }

        private static Button CreateLightTextButton(Transform parent, string name, Vector2 pos, Vector2 size, string label, Color bgColor)
        {
            Button btn = CreateButton(parent, name, pos, size, label, bgColor);
            TMP_Text txt = btn.GetComponentInChildren<TMP_Text>();
            if (txt != null) txt.color = new Color(0.96f, 0.94f, 0.90f, 1f);
            return btn;
        }

        private static void PlaceCornerText(TMP_Text text, float anchorX, Vector2 pos)
        {
            RectTransform rt = text.rectTransform;
            rt.pivot = new Vector2(anchorX, 0.5f);
            rt.anchoredPosition = pos;
        }

        private static void SetField(Object target, string propName, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetFloatField(Object target, string propName, float value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.floatValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetIntField(Object target, string propName, int value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.intValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetVector3Field(Object target, string propName, Vector3 value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.vector3Value = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetObjectArrayField(Object target, string propName, Object[] values)
        {
            if (values == null) return;
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                {
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetTransformArrayField(Object target, string propName, Transform[] values)
        {
            if (values == null) return;
            SetObjectArrayField(target, propName, values.Cast<Object>().ToArray());
        }

        private static void SetSpriteArrayField(Object target, string propName, Sprite[] values)
        {
            if (values == null) return;
            SetObjectArrayField(target, propName, values.Cast<Object>().ToArray());
        }

        private static void AssignTextAsset(Object target, string propName, string assetPath)
        {
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
            if (asset != null) SetField(target, propName, asset);
        }
    }
}
