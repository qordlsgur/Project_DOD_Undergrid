using System;
using System.Collections.Generic;
using System.IO;
using Prohect_DOD_Undergird.Player;
using Prohect_DOD_Undergird.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Prohect_DOD_Undergird.EditorTools
{
    /// <summary>Main 씬에 편집 가능한 인벤토리 UI를 최초 구성하고 기존 에셋은 보존합니다.</summary>
    public static class InventoryUISetupTool
    {
        private const string MainScenePath = "Assets/Scenes/Main.unity";
        private const string SlotPrefabPath = "Assets/Prefabs/UI/InventorySlot.prefab";
        private const string RecipeRowPrefabPath = "Assets/Prefabs/UI/InventoryRecipeRow.prefab";
        private const string SlotSpritePath = "Assets/Art/UI/InventorySlotBackground.png";
        private const string CanvasName = "Undergrid Inventory Canvas";
        private const float SlotSize = 48f;
        private const float SlotSpacing = 6f;
        private const int HotbarCount = 10;
        private const int StorageColumnCount = 10;
        private const int StorageRowCount = 4;
        private const float HotbarWidth = HotbarCount * SlotSize + (HotbarCount - 1) * SlotSpacing;
        private const float StorageWidth = StorageColumnCount * SlotSize + (StorageColumnCount - 1) * SlotSpacing;
        private const float StorageHeight = StorageRowCount * SlotSize + (StorageRowCount - 1) * SlotSpacing;

        private static readonly Color PanelColor = new Color(0.055f, 0.065f, 0.085f, 0.96f);
        private static readonly Color SectionColor = new Color(0.09f, 0.105f, 0.13f, 1f);

        /// <summary>슬롯 컨테이너의 기존 인스턴스와 필요한 개수를 사전 검증할 때 사용합니다.</summary>
        private sealed class SlotContainer
        {
            public RectTransform root;
            public string displayName;
            public string namePrefix;
            public int requiredCount;
            public InventorySlotView[] existingSlots;
        }

        /// <summary>필요한 Prefab을 만들고 활성 Main 씬에 UI를 한 번만 구성합니다.</summary>
        [MenuItem("Tools/Undergrid/Setup Inventory UI")]
        private static void SetupInventoryUI()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (!ValidateActiveScene(scene, out PlayerInventoryUI playerUi))
            {
                return;
            }

            if (!TryGetConfiguredView(scene, playerUi, out InventoryCanvasView existingView, out bool alreadyConfigured))
            {
                return;
            }

            if (alreadyConfigured)
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 UI",
                    "기존 Scene View는 유지했습니다. Edit Mode 슬롯이 아직 없다면 Populate Inventory Slots 메뉴를 실행해 주세요.",
                    "확인");
                return;
            }

            if (!ValidateRequiredFont(out TMP_FontAsset tmpFont))
            {
                return;
            }

            List<string> createdAssets = new List<string>();
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Undergrid Inventory UI");

            try
            {
                if (existingView != null)
                {
                    ConnectPlayerView(playerUi, existingView);
                    if (!TryGetSlotContainers(existingView, out SlotContainer[] existingContainers, out string existingSlotError))
                    {
                        throw new InvalidOperationException(existingSlotError);
                    }

                    PopulateMissingSlots(existingView.SlotPrefab, existingContainers);
                    MoveQuickbarToOpenDockForEditing(existingView);
                    EditorSceneManager.MarkSceneDirty(scene);
                    Undo.CollapseUndoOperations(undoGroup);
                    EditorUtility.DisplayDialog(
                        "인벤토리 UI 연결 완료",
                        "기존 Canvas View를 재사용하고 누락된 슬롯만 추가했습니다. 기존 디자인과 Grid 설정은 보존했습니다. 씬을 저장해 주세요.",
                        "확인");
                    return;
                }

                EnsureFolder("Assets/Prefabs");
                EnsureFolder("Assets/Prefabs/UI");
                EnsureFolder("Assets/Art");
                EnsureFolder("Assets/Art/UI");

                Sprite slotSprite = LoadOrCreateSlotSprite(createdAssets);
                InventorySlotView slotPrefab = LoadOrCreateSlotPrefab(slotSprite, tmpFont, createdAssets);
                InventoryRecipeRowView recipePrefab = LoadOrCreateRecipeRowPrefab(tmpFont, createdAssets);

                InventoryCanvasView view = CreateSceneCanvas(scene, slotPrefab, recipePrefab, tmpFont);
                if (!TryGetSlotContainers(view, out SlotContainer[] newViewContainers, out string newViewSlotError))
                {
                    throw new InvalidOperationException(newViewSlotError);
                }

                PopulateMissingSlots(view.SlotPrefab, newViewContainers);
                MoveQuickbarToOpenDockForEditing(view);
                ConnectPlayerView(playerUi, view);
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undoGroup);

                EditorUtility.DisplayDialog(
                    "인벤토리 UI 구성 완료",
                    "Main 씬에 Canvas를 구성하고 슬롯 Prefab 인스턴스를 배치했습니다. 씬을 저장한 뒤 Play Mode에서 기능을 확인해 주세요.",
                    "확인");
                Debug.Log("인벤토리 UI Scene 및 Prefab 초기 구성을 완료했습니다. Main 씬 저장은 사용자 확인 후 진행해 주세요.");
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                DeleteAssetsCreatedByThisRun(createdAssets);
                AssetDatabase.Refresh();
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "인벤토리 UI 구성 실패",
                    "오류가 발생하여 이번 실행에서 만든 씬 객체를 되돌리고 새로 만든 Prefab/Sprite 에셋만 정리했습니다. 기존 에셋은 변경하지 않았습니다. 자세한 내용은 Console을 확인해 주세요.",
                    "확인");
            }
        }

        /// <summary>누락된 슬롯만 기존 Grid 컨테이너에 추가하는 에디터 작업입니다.</summary>
        [MenuItem("Tools/Undergrid/Populate Inventory Slots")]
        private static void PopulateInventorySlots()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (!ValidateActiveScene(scene, out _))
            {
                return;
            }

            InventoryCanvasView view = FindSceneView(scene);
            if (view == null || !view.IsConfigured)
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 슬롯 배치",
                    "Main 씬의 기존 InventoryCanvasView와 슬롯 Prefab 구성을 확인해 주세요.",
                    "확인");
                return;
            }

            if (!TryGetSlotContainers(view, out SlotContainer[] containers, out string error))
            {
                EditorUtility.DisplayDialog("인벤토리 슬롯 배치", error, "확인");
                return;
            }

            int missingCount = 0;
            for (int i = 0; i < containers.Length; i++)
            {
                missingCount += containers[i].requiredCount - containers[i].existingSlots.Length;
            }

            bool needsEditPreviewParent = view.QuickbarContainer.parent == view.ClosedQuickbarDock;
            if (missingCount == 0 && !needsEditPreviewParent)
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 슬롯 배치",
                    "퀵슬롯 10개, 보관함 40개, 장비 슬롯 6개가 이미 배치되어 있습니다. Scene을 변경하지 않았습니다.",
                    "확인");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Populate Inventory Slots");
            try
            {
                PopulateMissingSlots(view.SlotPrefab, containers);
                MoveQuickbarToOpenDockForEditing(view);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undoGroup);
                EditorUtility.DisplayDialog(
                    "인벤토리 슬롯 배치 완료",
                    $"빠진 슬롯 {missingCount}개만 기존 Prefab에서 추가했습니다. 기존 슬롯과 Grid Layout Group, RectTransform은 변경하지 않았습니다. Scene을 저장해 주세요.",
                    "확인");
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "인벤토리 슬롯 배치 실패",
                    "이번 실행에서 추가한 Prefab 인스턴스를 Undo로 되돌렸습니다. 기존 Scene과 Prefab은 보존했습니다. Console을 확인해 주세요.",
                    "확인");
            }
        }

        /// <summary>네 슬롯 루트의 Grid와 기존 직계 Prefab 인스턴스를 변경 전에 검증합니다.</summary>
        private static bool TryGetSlotContainers(
            InventoryCanvasView view,
            out SlotContainer[] containers,
            out string error)
        {
            containers = new[]
            {
                new SlotContainer
                {
                    root = view.QuickbarContainer,
                    displayName = "퀵슬롯",
                    namePrefix = "Hotbar Slot",
                    requiredCount = PlayerInventory.QuickSlotCount
                },
                new SlotContainer
                {
                    root = view.StorageGridRoot,
                    displayName = "보관함",
                    namePrefix = "Storage Slot",
                    requiredCount = PlayerInventory.StorageSlotCount
                },
                new SlotContainer
                {
                    root = view.ArmorSlotsRoot,
                    displayName = "방어구",
                    namePrefix = "Armor Slot",
                    requiredCount = 3
                },
                new SlotContainer
                {
                    root = view.AccessorySlotsRoot,
                    displayName = "장신구",
                    namePrefix = "Accessory Slot",
                    requiredCount = 3
                }
            };

            error = string.Empty;
            if (view.SlotPrefab == null || !view.SlotPrefab.IsConfigured)
            {
                error = "공통 InventorySlot Prefab의 필수 참조가 연결되지 않았습니다.";
                return false;
            }

            for (int i = 0; i < containers.Length; i++)
            {
                SlotContainer container = containers[i];
                if (container.root == null || container.root.GetComponent<GridLayoutGroup>() == null)
                {
                    error = $"{container.displayName} 컨테이너 또는 Grid Layout Group이 없습니다. Scene을 변경하지 않았습니다.";
                    return false;
                }

                InventorySlotView[] foundSlots = container.root.GetComponentsInChildren<InventorySlotView>(true);
                List<InventorySlotView> directSlots = new List<InventorySlotView>(foundSlots.Length);
                for (int slotIndex = 0; slotIndex < foundSlots.Length; slotIndex++)
                {
                    InventorySlotView slot = foundSlots[slotIndex];
                    if (slot.transform.parent != container.root)
                    {
                        error = $"{container.displayName} 아래에 직접 자식이 아닌 슬롯이 있습니다. 중복 배치를 막기 위해 중단했습니다.";
                        return false;
                    }

                    if (!slot.IsConfigured)
                    {
                        error = $"{container.displayName}의 기존 슬롯 참조가 불완전합니다. 기존 Scene을 보존하고 중단했습니다.";
                        return false;
                    }

                    directSlots.Add(slot);
                }

                if (directSlots.Count > container.requiredCount)
                {
                    error = $"{container.displayName}에 슬롯이 {directSlots.Count}개 있어 필요한 {container.requiredCount}개보다 많습니다. 삭제 없이 중단했습니다.";
                    return false;
                }

                if (container.root.childCount != directSlots.Count)
                {
                    error = $"{container.displayName} 컨테이너에 슬롯 외의 직계 자식이 있습니다. Grid Layout Group 동작을 보존하기 위해 중단했습니다.";
                    return false;
                }

                container.existingSlots = directSlots.ToArray();
            }

            return true;
        }

        /// <summary>사전 검증된 각 컨테이너의 누락분만 공통 Prefab 인스턴스로 채웁니다.</summary>
        private static void PopulateMissingSlots(InventorySlotView prefab, SlotContainer[] containers)
        {
            for (int i = 0; i < containers.Length; i++)
            {
                SlotContainer container = containers[i];
                for (int slotIndex = container.existingSlots.Length; slotIndex < container.requiredCount; slotIndex++)
                {
                    GameObject instance = PrefabUtility.InstantiatePrefab(prefab.gameObject, container.root) as GameObject;
                    if (instance == null)
                    {
                        throw new InvalidOperationException($"{container.displayName} 슬롯 Prefab 인스턴스를 생성하지 못했습니다.");
                    }

                    Undo.RegisterCreatedObjectUndo(instance, "Create Inventory Slot");
                    instance.name = $"{container.namePrefix} {slotIndex + 1}";
                }
            }
        }

        /// <summary>Edit Mode에서는 퀵슬롯을 인벤토리 첫 줄에 보여 주고 저장된 RectTransform 값은 유지합니다.</summary>
        private static bool MoveQuickbarToOpenDockForEditing(InventoryCanvasView view)
        {
            RectTransform quickbar = view.QuickbarContainer;
            if (quickbar.parent != view.ClosedQuickbarDock)
            {
                return false;
            }

            Vector2 anchorMin = quickbar.anchorMin;
            Vector2 anchorMax = quickbar.anchorMax;
            Vector2 pivot = quickbar.pivot;
            Vector2 sizeDelta = quickbar.sizeDelta;
            Vector2 anchoredPosition = quickbar.anchoredPosition;
            Vector3 localScale = quickbar.localScale;
            Quaternion localRotation = quickbar.localRotation;

            Undo.RecordObject(quickbar, "Preserve Quickbar Layout");
            Undo.SetTransformParent(quickbar, view.OpenQuickbarDock, "Show Quickbar In Inventory Preview");
            quickbar.anchorMin = anchorMin;
            quickbar.anchorMax = anchorMax;
            quickbar.pivot = pivot;
            quickbar.sizeDelta = sizeDelta;
            quickbar.anchoredPosition = anchoredPosition;
            quickbar.localScale = localScale;
            quickbar.localRotation = localRotation;
            EditorUtility.SetDirty(quickbar);
            return true;
        }

        /// <summary>기존 레이아웃과 색상은 보존하고 글자 가독성과 슬롯 영역만 선택적으로 보정합니다.</summary>
        [MenuItem("Tools/Undergrid/Refresh Inventory UI Readability")]
        private static void RefreshInventoryUIReadability()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (!ValidateActiveScene(scene, out _))
            {
                return;
            }

            InventoryCanvasView view = FindSceneView(scene);
            if (view == null || !view.IsConfigured)
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 UI 가독성 갱신",
                    "TMP 업그레이드가 끝난 InventoryCanvasView를 찾지 못했습니다. 먼저 Upgrade Inventory UI Text To TMP를 실행해 주세요.",
                    "확인");
                return;
            }

            if (!HasValidAppearancePrefabs())
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 UI 가독성 갱신",
                    "공통 슬롯 또는 제작 행 Prefab이 없거나 불완전하여 아무것도 변경하지 않았습니다. Setup Inventory UI 실행 여부와 Prefab 구성을 확인해 주세요.",
                    "확인");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "인벤토리 UI 가독성 갱신",
                "글자 가독성만 갱신합니다. 패널과 슬롯 영역의 위치·크기, Grid Layout Group 설정, 색상 및 Sprite는 보존합니다. 계속하시겠습니까?",
                "가독성 갱신",
                "취소");
            if (!confirmed)
            {
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Refresh Inventory UI Readability");
            try
            {
                RefreshSceneTypography(view.transform);
                RefreshSlotPrefabTypography();
                RefreshRecipePrefabTypography();

                // Canvas 배율이 이미 유효하면 사용자 값을 유지하고, 잘못된 모드일 때만 표준 기준을 복구합니다.
                CanvasScaler scaler = view.Canvas.GetComponent<CanvasScaler>();
                if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize ||
                    scaler.referenceResolution.x <= 0f || scaler.referenceResolution.y <= 0f)
                {
                    Undo.RecordObject(scaler, "Repair Inventory Canvas Scaler");
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = 0.5f;
                    EditorUtility.SetDirty(scaler);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undoGroup);
                EditorUtility.DisplayDialog(
                    "인벤토리 UI 가독성 갱신",
                    "글자 가독성을 갱신했습니다. 레이아웃 및 디자인 설정은 보존했습니다. Main 씬을 저장한 뒤 Game 뷰에서 확인해 주세요.",
                    "확인");
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "인벤토리 UI 가독성 갱신 실패",
                    "갱신 중 오류가 발생했습니다. Undo로 이번 실행의 Scene 변경을 되돌렸습니다. Console을 확인해 주세요.",
                    "확인");
            }
        }

        /// <summary>기존 인벤토리 Scene과 Prefab의 Legacy Text를 TMP로 바꾸며 표시 설정을 옮깁니다.</summary>
        [MenuItem("Tools/Undergrid/Upgrade Inventory UI Text To TMP")]
        private static void UpgradeInventoryUITextToTmp()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (!ValidateActiveScene(scene, out _))
            {
                return;
            }

            if (!ValidateRequiredFont(out TMP_FontAsset font))
            {
                return;
            }

            InventoryCanvasView view = FindSceneView(scene);
            GameObject slotAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath);
            GameObject rowAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RecipeRowPrefabPath);
            if (view == null && slotAsset == null && rowAsset == null)
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 UI TMP 업그레이드",
                    "변환할 인벤토리 Canvas View 또는 Prefab이 없습니다. 먼저 Setup Inventory UI를 실행해 주세요.",
                    "확인");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "인벤토리 UI TMP 업그레이드",
                "기존 UI Text 컴포넌트를 TextMeshProUGUI로 교체합니다. RectTransform, 문구, 색상, 정렬과 기존 UI 배치는 가능한 한 보존하고, 글꼴 및 최소 가독성만 보정합니다. 계속하시겠습니까?",
                "TMP로 업그레이드",
                "취소");
            if (!confirmed)
            {
                return;
            }

            if (view != null && scene.isDirty)
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 UI TMP 업그레이드",
                    "현재 Main 씬에 저장되지 않은 변경이 있습니다. 먼저 씬을 저장한 뒤 다시 실행해 주세요. 저장된 원본과 사용자의 미저장 변경을 혼동하지 않도록 변환을 중단했습니다.",
                    "확인");
                return;
            }

            Dictionary<string, string> backupFiles;
            string backupDirectory;
            try
            {
                backupFiles = CreateInventoryUiBackups(view != null, slotAsset != null, rowAsset != null, out backupDirectory);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "인벤토리 UI TMP 업그레이드",
                    "변환 전 백업을 만들지 못해 작업을 시작하지 않았습니다. Console에서 원인을 확인해 주세요.",
                    "확인");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Upgrade Inventory UI Text To TMP");
            try
            {
                bool changed = false;
                if (slotAsset != null)
                {
                    changed |= UpgradeSlotPrefab(font);
                }

                if (rowAsset != null)
                {
                    changed |= UpgradeRecipePrefab(font);
                }

                if (view != null)
                {
                    bool sceneChanged = UpgradeSceneView(view, font);
                    changed |= sceneChanged;
                    if (sceneChanged)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                    }
                }

                if (changed)
                {
                    AssetDatabase.SaveAssets();
                }

                Undo.CollapseUndoOperations(undoGroup);
                EditorUtility.DisplayDialog(
                    "인벤토리 UI TMP 업그레이드",
                    !changed
                        ? "대상 UI가 이미 TMP로 변환되어 기존 컴포넌트와 Inspector 설정을 변경하지 않았습니다. 백업 위치: " + backupDirectory
                        : view == null
                            ? "기존 슬롯·레시피 Prefab을 TMP로 갱신했습니다. Main 씬에 Canvas View가 없어 Setup Inventory UI 실행 후 씬을 저장해 주세요. 백업 위치: " + backupDirectory
                            : "기존 Prefab과 Scene 텍스트를 TMP로 갱신했습니다. Main 씬을 저장하고 Play Mode에서 확인해 주세요. 백업 위치: " + backupDirectory,
                    "확인");
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Debug.LogException(exception);
                string restoreError = RestoreInventoryUiBackups(backupFiles);
                EditorUtility.DisplayDialog(
                    "인벤토리 UI TMP 업그레이드 실패",
                    restoreError == null
                        ? "변환 중 오류가 발생해 Scene 변경을 되돌리고 Prefab·Scene 원본을 백업에서 복구했습니다. 백업 위치: " + backupDirectory
                        : "변환 중 오류가 발생했고 원본 복구도 완료되지 않았습니다. 백업 위치: " + backupDirectory + "\n복구 오류: " + restoreError,
                    "확인");
            }
        }

        /// <summary>슬롯 Prefab의 텍스트를 변환하고 View 참조를 새 TMP 컴포넌트로 다시 연결합니다.</summary>
        private static bool UpgradeSlotPrefab(TMP_FontAsset font)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(SlotPrefabPath);
            try
            {
                bool changed = UpgradeLegacyTexts(root.transform, font, false);
                InventorySlotView slot = root.GetComponent<InventorySlotView>();
                if (slot == null)
                {
                    throw new InvalidOperationException("InventorySlot Prefab에서 InventorySlotView를 찾지 못했습니다.");
                }

                SerializedObject serialized = new SerializedObject(slot);
                changed |= SetObjectReference(serialized, "amountText", FindTmpText(root.transform, "Amount"));
                changed |= SetObjectReference(serialized, "quickAmountText", FindTmpText(root.transform, "Quick Amount"));
                changed |= SetObjectReference(serialized, "keyText", FindTmpText(root.transform, "Key Label"));
                if (changed)
                {
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                if (!slot.IsConfigured)
                {
                    throw new InvalidOperationException("InventorySlot Prefab TMP 참조 검증에 실패했습니다.");
                }

                if (changed)
                {
                    EditorUtility.SetDirty(root);
                    if (PrefabUtility.SaveAsPrefabAsset(root, SlotPrefabPath) == null)
                    {
                        throw new InvalidOperationException("InventorySlot Prefab 저장에 실패했습니다.");
                    }
                }

                return changed;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>레시피 행 Prefab의 제목 컴포넌트와 직렬화 참조를 TMP로 교체합니다.</summary>
        private static bool UpgradeRecipePrefab(TMP_FontAsset font)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(RecipeRowPrefabPath);
            try
            {
                bool changed = UpgradeLegacyTexts(root.transform, font, false);
                InventoryRecipeRowView row = root.GetComponent<InventoryRecipeRowView>();
                if (row == null)
                {
                    throw new InvalidOperationException("InventoryRecipeRow Prefab에서 View 컴포넌트를 찾지 못했습니다.");
                }

                SerializedObject serialized = new SerializedObject(row);
                changed |= SetObjectReference(serialized, "titleText", FindTmpText(root.transform, "Name"));
                if (changed)
                {
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                if (!row.IsConfigured)
                {
                    throw new InvalidOperationException("InventoryRecipeRow Prefab TMP 참조 검증에 실패했습니다.");
                }

                if (changed)
                {
                    EditorUtility.SetDirty(root);
                    if (PrefabUtility.SaveAsPrefabAsset(root, RecipeRowPrefabPath) == null)
                    {
                        throw new InvalidOperationException("InventoryRecipeRow Prefab 저장에 실패했습니다.");
                    }
                }

                return changed;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Scene 계층의 Legacy Text를 바꾸고 Canvas View의 표시 필드를 새 컴포넌트에 연결합니다.</summary>
        private static bool UpgradeSceneView(InventoryCanvasView view, TMP_FontAsset font)
        {
            bool changed = UpgradeLegacyTexts(view.transform, font, true);
            SerializedObject serialized = new SerializedObject(view);
            changed |= SetSceneTextReference(serialized, "tooltipText", view.transform, "Inventory Tooltip/Text");
            changed |= SetSceneTextReference(serialized, "carriedItemAmount", view.transform, "Carried Inventory Item/Amount");
            changed |= SetSceneTextReference(serialized, "craftingResultName", view.transform, "Inventory Panel/Crafting Panel/Crafting Result Name");
            changed |= SetSceneTextReference(serialized, "craftingMaterialsText", view.transform, "Inventory Panel/Crafting Panel/Crafting Materials");
            changed |= SetSceneTextReference(serialized, "craftButtonLabel", view.transform, "Inventory Panel/Crafting Panel/Craft Button/Label");
            if (changed)
            {
                Undo.RecordObject(view, "Reconnect Inventory TMP References");
                serialized.ApplyModifiedProperties();
            }

            if (!view.IsConfigured)
            {
                throw new InvalidOperationException("Scene InventoryCanvasView의 TMP 참조 검증에 실패했습니다.");
            }

            return changed;
        }

        /// <summary>대상 계층의 기존 Unity UI Text를 같은 GameObject의 TMP 컴포넌트로 교체합니다.</summary>
        private static bool UpgradeLegacyTexts(Transform root, TMP_FontAsset font, bool recordUndo)
        {
            Text[] legacyTexts = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < legacyTexts.Length; i++)
            {
                ReplaceLegacyText(legacyTexts[i], font, recordUndo);
            }

            // 이미 TMP인 요소는 재설정하지 않아 반복 실행 시 Inspector 값을 보존합니다.
            return legacyTexts.Length > 0;
        }

        /// <summary>기존 Text 설정을 읽어 같은 RectTransform을 가진 TextMeshProUGUI로 옮깁니다.</summary>
        private static TextMeshProUGUI ReplaceLegacyText(Text legacy, TMP_FontAsset font, bool recordUndo)
        {
            if (legacy == null)
            {
                return null;
            }

            GameObject target = legacy.gameObject;
            TextMeshProUGUI existingTmp = target.GetComponent<TextMeshProUGUI>();
            if (existingTmp != null)
            {
                // 이전 실행에서 TMP가 만들어졌다면 기존 TMP 사용자 설정을 그대로 둡니다.
                RemoveLegacyText(legacy, recordUndo);
                return existingTmp;
            }

            TextAnchor oldAlignment = legacy.alignment;
            FontStyle oldStyle = legacy.fontStyle;
            float size = legacy.fontSize;
            Color color = legacy.color;
            string content = legacy.text;
            bool raycastTarget = legacy.raycastTarget;
            bool wraps = legacy.horizontalOverflow == HorizontalWrapMode.Wrap;
            bool allowsOverflow = legacy.verticalOverflow == VerticalWrapMode.Overflow;
            bool autoSize = legacy.resizeTextForBestFit;
            float minimumSize = legacy.resizeTextMinSize;
            float maximumSize = legacy.resizeTextMaxSize;
            bool richText = legacy.supportRichText;

            ValidateTmpDefaultsArguments(font);
            Graphic[] graphics = target.GetComponents<Graphic>();
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != legacy)
                {
                    throw new InvalidOperationException(
                        $"'{target.name}'에 {graphics[i].GetType().Name}이 이미 있습니다. TMP 텍스트는 별도의 자식 오브젝트에 배치해 주세요.");
                }
            }

            if (recordUndo)
            {
                Undo.RecordObject(target, "Upgrade Inventory Text To TMP");
            }

            // 두 UI Graphic이 같은 오브젝트에 겹치지 않도록 Legacy Text를 먼저 제거합니다.
            RemoveLegacyText(legacy, recordUndo);

            TextMeshProUGUI tmp;
            try
            {
                tmp = recordUndo
                    ? Undo.AddComponent<TextMeshProUGUI>(target)
                    : target.AddComponent<TextMeshProUGUI>();
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"'{target.name}'에서 Legacy Text 제거 후 TextMeshProUGUI 생성에 실패했습니다.", exception);
            }

            if (tmp == null)
            {
                throw new InvalidOperationException($"'{target.name}'에 TextMeshProUGUI를 생성하지 못했습니다.");
            }

            ApplyTmpDefaults(tmp, font, size);
            tmp.alignment = ConvertAlignment(oldAlignment);
            tmp.fontStyle = ConvertFontStyle(oldStyle);
            tmp.color = color;
            tmp.text = content;
            tmp.raycastTarget = raycastTarget;
            tmp.enableWordWrapping = wraps;
            tmp.overflowMode = allowsOverflow ? TextOverflowModes.Overflow : TextOverflowModes.Truncate;
            tmp.richText = richText;
            tmp.enableAutoSizing = autoSize;
            if (autoSize)
            {
                tmp.fontSizeMin = Mathf.Max(1f, minimumSize);
                tmp.fontSizeMax = Mathf.Max(tmp.fontSizeMin, maximumSize);
            }

            ValidateGeneratedTmp(tmp, font, target.name);
            return tmp;
        }

        /// <summary>TMP 컴포넌트에 공통 폰트와 읽을 수 있는 자동 크기 범위를 적용합니다.</summary>
        private static void ApplyTmpDefaults(TMP_Text text, TMP_FontAsset font, float size)
        {
            ValidateTmpDefaultsArguments(text, font);
            text.font = font;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Min(size, Mathf.Max(1f, size - 3f));
            text.fontSizeMax = Mathf.Max(text.fontSizeMin, size);
            text.raycastTarget = false;
            ValidateGeneratedTmp(text, font, text.gameObject.name);
        }

        /// <summary>TMP 교체에 필요한 Font Asset과 렌더링 Material이 유효한지 확인합니다.</summary>
        private static void ValidateTmpDefaultsArguments(TMP_FontAsset font)
        {
            if (font == null || font.material == null)
            {
                throw new InvalidOperationException("TMP Font Asset 또는 Font Material이 없어 텍스트를 변환할 수 없습니다.");
            }
        }

        /// <summary>기본 설정을 적용할 TMP 컴포넌트와 Font Asset을 검증합니다.</summary>
        private static void ValidateTmpDefaultsArguments(TMP_Text text, TMP_FontAsset font)
        {
            if (text == null)
            {
                throw new InvalidOperationException("TextMeshPro 컴포넌트 생성에 실패했습니다.");
            }

            ValidateTmpDefaultsArguments(font);
        }

        /// <summary>새 TMP 컴포넌트에 Font Asset과 실제 표시 Material이 연결됐는지 확인합니다.</summary>
        private static void ValidateGeneratedTmp(TMP_Text text, TMP_FontAsset font, string objectName)
        {
            ValidateTmpDefaultsArguments(text, font);
            if (text.font == null || text.fontSharedMaterial == null)
            {
                throw new InvalidOperationException($"'{objectName}'의 TMP Font 또는 Material 연결이 유효하지 않습니다.");
            }
        }

        /// <summary>Scene에는 Undo를 남기고 임시 Prefab 계층은 즉시 폐기할 수 있도록 Legacy Text를 제거합니다.</summary>
        private static void RemoveLegacyText(Text legacy, bool recordUndo)
        {
            if (recordUndo)
            {
                Undo.DestroyObjectImmediate(legacy);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(legacy);
            }
        }

        /// <summary>Legacy TextAnchor를 시각적 위치가 같은 TMP 정렬 값으로 변환합니다.</summary>
        private static TextAlignmentOptions ConvertAlignment(TextAnchor alignment)
        {
            switch (alignment)
            {
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
                case TextAnchor.MiddleCenter: return TextAlignmentOptions.Midline;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.TopLeft;
            }
        }

        /// <summary>Legacy 글꼴 굵기를 대응하는 TMP 글꼴 스타일로 변환합니다.</summary>
        private static FontStyles ConvertFontStyle(FontStyle style)
        {
            switch (style)
            {
                case FontStyle.Bold: return FontStyles.Bold;
                case FontStyle.Italic: return FontStyles.Italic;
                case FontStyle.BoldAndItalic: return FontStyles.Bold | FontStyles.Italic;
                default: return FontStyles.Normal;
            }
        }

        /// <summary>이름이 지정된 자식의 TMP 컴포넌트를 조회하고 누락된 참조는 업그레이드를 중단합니다.</summary>
        private static TextMeshProUGUI FindTmpText(Transform root, string childName)
        {
            Transform child = root.Find(childName);
            TextMeshProUGUI text = child != null ? child.GetComponent<TextMeshProUGUI>() : null;
            if (text == null)
            {
                throw new InvalidOperationException($"TMP 텍스트를 찾지 못했습니다: {childName}");
            }

            return text;
        }

        /// <summary>Scene 자식의 TMP 컴포넌트를 View 직렬화 참조에 기록합니다.</summary>
        private static bool SetSceneTextReference(
            SerializedObject serialized,
            string propertyName,
            Transform root,
            string childPath)
        {
            Transform child = root.Find(childPath);
            TextMeshProUGUI text = child != null ? child.GetComponent<TextMeshProUGUI>() : null;
            if (text == null)
            {
                throw new InvalidOperationException($"Scene TMP 텍스트를 찾지 못했습니다: {childPath}");
            }

            return SetObjectReference(serialized, propertyName, text);
        }

        /// <summary>Scene View가 보유한 계층에서 이름이 지정된 텍스트만 가독성 규격으로 조정합니다.</summary>
        private static void RefreshSceneTypography(Transform canvasRoot)
        {
            RefreshTmpText(canvasRoot, "Inventory Panel/Inventory Title", 36, TextAlignmentOptions.MidlineLeft, true);
            RefreshTmpText(canvasRoot, "Inventory Panel/Equipment Panel/Armor Header", 24, TextAlignmentOptions.MidlineLeft, true);
            RefreshTmpText(canvasRoot, "Inventory Panel/Equipment Panel/Helmet Label", 18, TextAlignmentOptions.MidlineRight, false);
            RefreshTmpText(canvasRoot, "Inventory Panel/Equipment Panel/Chest Label", 18, TextAlignmentOptions.MidlineRight, false);
            RefreshTmpText(canvasRoot, "Inventory Panel/Equipment Panel/Legs Label", 18, TextAlignmentOptions.MidlineRight, false);
            RefreshTmpText(canvasRoot, "Inventory Panel/Equipment Panel/Accessories Header", 23, TextAlignmentOptions.MidlineLeft, true);
            RefreshTmpText(canvasRoot, "Inventory Panel/Crafting Panel/Crafting Title", 30, TextAlignmentOptions.MidlineLeft, true);
            RefreshTmpText(canvasRoot, "Inventory Panel/Crafting Panel/Crafting Result Name", 24, TextAlignmentOptions.MidlineLeft, false);
            RefreshTmpText(canvasRoot, "Inventory Panel/Crafting Panel/Crafting Materials", 19, TextAlignmentOptions.TopLeft, false);
            RefreshTmpText(canvasRoot, "Inventory Panel/Crafting Panel/Craft Button/Label", 22, TextAlignmentOptions.Midline, true);
            RefreshTmpText(canvasRoot, "Inventory Tooltip/Text", 24, TextAlignmentOptions.MidlineLeft, false);
            RefreshTmpText(canvasRoot, "Carried Inventory Item/Amount", 22, TextAlignmentOptions.MidlineRight, true);
        }

        /// <summary>슬롯 Prefab의 수량 표시를 키우고 세 자리 수량을 담을 너비를 확보합니다.</summary>
        private static void RefreshSlotPrefabTypography()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(SlotPrefabPath);
            try
            {
                InventorySlotView slot = root.GetComponent<InventorySlotView>();
                if (slot == null || !slot.IsConfigured)
                {
                    throw new InvalidOperationException("InventorySlot Prefab 구성이 불완전하여 갱신하지 않았습니다.");
                }

                RefreshTmpText(slot.Amount, 20f, TextAlignmentOptions.BottomRight);
                RefreshTmpText(slot.QuickAmount, 20f, TextAlignmentOptions.BottomRight);
                RefreshTmpText(slot.KeyLabel, 19f, TextAlignmentOptions.TopLeft);
                SetTextBounds(slot.Amount.rectTransform, new Vector2(0.16f, 0.01f), new Vector2(0.98f, 0.38f));
                SetTextBounds(slot.QuickAmount.rectTransform, new Vector2(0.16f, 0.01f), new Vector2(0.98f, 0.38f));
                EditorUtility.SetDirty(root);
                if (PrefabUtility.SaveAsPrefabAsset(root, SlotPrefabPath) == null)
                {
                    throw new InvalidOperationException("InventorySlot Prefab 가독성 설정을 저장하지 못했습니다.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>레시피 행 Prefab 글자를 키우되 행의 색상과 배치는 유지합니다.</summary>
        private static void RefreshRecipePrefabTypography()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(RecipeRowPrefabPath);
            try
            {
                InventoryRecipeRowView row = root.GetComponent<InventoryRecipeRowView>();
                if (row == null || !row.IsConfigured)
                {
                    throw new InvalidOperationException("InventoryRecipeRow Prefab 구성이 불완전하여 갱신하지 않았습니다.");
                }

                RefreshTmpText(row.Title, 22f, TextAlignmentOptions.MidlineLeft);
                EditorUtility.SetDirty(root);
                if (PrefabUtility.SaveAsPrefabAsset(root, RecipeRowPrefabPath) == null)
                {
                    throw new InvalidOperationException("InventoryRecipeRow Prefab 가독성 설정을 저장하지 못했습니다.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>TMP 글자 크기 범위를 넓혀 슬롯 키와 수량의 자동 축소를 제한합니다.</summary>
        private static void RefreshTmpText(
            Transform root,
            string childPath,
            float fontSize,
            TextAlignmentOptions alignment,
            bool bold)
        {
            Transform child = root.Find(childPath);
            if (child != null && child.TryGetComponent(out TextMeshProUGUI text))
            {
                RefreshTmpText(text, fontSize, alignment);
                if (!bold)
                {
                    text.fontStyle = FontStyles.Normal;
                }
            }
        }

        /// <summary>TMP 글꼴 크기와 자동 축소 범위를 설정하면서 색상과 위치는 보존합니다.</summary>
        private static void RefreshTmpText(TMP_Text text, float fontSize, TextAlignmentOptions alignment)
        {
            Undo.RecordObject(text, "Refresh Inventory TMP Readability");
            text.fontSize = Mathf.Max(text.fontSize, fontSize);
            text.alignment = alignment;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Max(15f, text.fontSize - 3f);
            text.fontSizeMax = text.fontSize;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Truncate;
            text.fontStyle = FontStyles.Bold;
            EditorUtility.SetDirty(text);
        }

        /// <summary>Text 영역의 기준점을 넓혀 아이콘과 겹치지 않으면서 수량을 읽기 쉽게 합니다.</summary>
        private static void SetTextBounds(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
        {
            Undo.RecordObject(rect, "Resize Inventory Amount Label");
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            EditorUtility.SetDirty(rect);
        }

        /// <summary>가독성 갱신 대상 Canvas View를 활성 Scene에서 하나만 선택합니다.</summary>
        private static InventoryCanvasView FindSceneView(Scene scene)
        {
            InventoryCanvasView found = null;
            InventoryCanvasView[] views = UnityEngine.Object.FindObjectsByType<InventoryCanvasView>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i].gameObject.scene != scene)
                {
                    continue;
                }

                if (found != null)
                {
                    return null;
                }

                found = views[i];
            }

            return found;
        }

        /// <summary>Scene과 Prefab을 수정하기 전에 두 Prefab의 표시 참조가 모두 유효한지 확인합니다.</summary>
        private static bool HasValidAppearancePrefabs()
        {
            InventorySlotView slot = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath)
                ?.GetComponent<InventorySlotView>();
            InventoryRecipeRowView row = AssetDatabase.LoadAssetAtPath<GameObject>(RecipeRowPrefabPath)
                ?.GetComponent<InventoryRecipeRowView>();
            return slot != null && slot.IsConfigured && row != null && row.IsConfigured;
        }

        /// <summary>대상 씬과 플레이어 UI가 단일하고 안전한 수정 조건인지 확인합니다.</summary>
        private static bool ValidateActiveScene(Scene scene, out PlayerInventoryUI playerUi)
        {
            playerUi = null;
            if (!scene.IsValid() || scene.path != MainScenePath)
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 UI 구성",
                    "Main 씬을 열고 활성화한 뒤 메뉴를 실행해 주세요. 다른 씬은 수정하지 않았습니다.",
                    "확인");
                return false;
            }

            PlayerInventoryUI[] candidates = UnityEngine.Object.FindObjectsByType<PlayerInventoryUI>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i].gameObject.scene == scene)
                {
                    if (playerUi != null)
                    {
                        EditorUtility.DisplayDialog("인벤토리 UI 구성", "Main 씬에 PlayerInventoryUI가 둘 이상 있어 중단했습니다.", "확인");
                        playerUi = null;
                        return false;
                    }

                    playerUi = candidates[i];
                }
            }

            if (playerUi == null)
            {
                EditorUtility.DisplayDialog("인벤토리 UI 구성", "Main 씬에서 PlayerInventoryUI를 찾지 못했습니다.", "확인");
                return false;
            }

            return true;
        }

        /// <summary>기존 View가 유효하면 재사용하고 불완전하거나 충돌하는 상태는 수정 전에 거부합니다.</summary>
        private static bool TryGetConfiguredView(
            Scene scene,
            PlayerInventoryUI playerUi,
            out InventoryCanvasView view,
            out bool alreadyConfigured)
        {
            view = null;
            alreadyConfigured = false;
            InventoryCanvasView[] views = UnityEngine.Object.FindObjectsByType<InventoryCanvasView>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i].gameObject.scene != scene)
                {
                    continue;
                }

                if (view != null)
                {
                    EditorUtility.DisplayDialog("인벤토리 UI 구성", "Main 씬에 InventoryCanvasView가 둘 이상 있어 중단했습니다.", "확인");
                    return false;
                }

                view = views[i];
            }

            SerializedObject playerSerialized = new SerializedObject(playerUi);
            SerializedProperty viewProperty = playerSerialized.FindProperty("sceneView");
            if (viewProperty == null)
            {
                EditorUtility.DisplayDialog("인벤토리 UI 구성", "PlayerInventoryUI.sceneView 직렬화 필드를 찾지 못했습니다.", "확인");
                return false;
            }

            InventoryCanvasView assignedView = viewProperty.objectReferenceValue as InventoryCanvasView;
            if (view != null)
            {
                if (!view.IsConfigured || (assignedView != null && assignedView != view))
                {
                    EditorUtility.DisplayDialog(
                        "인벤토리 UI 구성",
                        "기존 InventoryCanvasView가 불완전하거나 이전 Text 참조를 사용합니다. Upgrade Inventory UI Text To TMP를 먼저 실행해 주세요.",
                        "확인");
                    return false;
                }

                alreadyConfigured = assignedView == view;
                return true;
            }

            if (assignedView != null || FindSceneObject(scene, CanvasName) != null)
            {
                EditorUtility.DisplayDialog(
                    "인벤토리 UI 구성",
                    "기존 View 참조 또는 같은 이름의 Canvas가 있으나 완전한 구성으로 확인되지 않았습니다. 중복 생성 방지를 위해 중단했습니다.",
                    "확인");
                return false;
            }

            return true;
        }

        /// <summary>필수 폰트가 프로젝트에서 로드되는지 Prefab 생성 전에 검사합니다.</summary>
        private static bool ValidateRequiredFont(out TMP_FontAsset tmpFont)
        {
            // TMP Settings가 프로젝트에 없을 수 있으므로 폰트 기본값을 읽기 전에 리소스를 확인합니다.
            TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
            tmpFont = settings != null ? TMP_Settings.defaultFontAsset : null;
            if (tmpFont == null)
            {
                tmpFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            }

            if (tmpFont != null && tmpFont.material != null)
            {
                return true;
            }

            EditorUtility.DisplayDialog(
                "인벤토리 UI 구성",
                "TextMeshPro 기본 Font Asset이 로드되지 않았습니다. TMP Essential Resources와 TMP Settings를 확인한 뒤 다시 실행해 주세요. 에셋은 변경하지 않았습니다.",
                "확인");
            return false;
        }

        /// <summary>공통 슬롯 Sprite 에셋이 없을 때만 1×1 흰색 Sprite를 저장합니다.</summary>
        private static Sprite LoadOrCreateSlotSprite(List<string> createdAssets)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SlotSpritePath);
            if (sprite != null)
            {
                ValidateAssetGuid(SlotSpritePath);
                return sprite;
            }

            if (File.Exists(SlotSpritePath))
            {
                throw new InvalidOperationException($"같은 경로에 Sprite가 아닌 에셋이 있습니다: {SlotSpritePath}");
            }

            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            File.WriteAllBytes(SlotSpritePath, png);
            createdAssets.Add(SlotSpritePath);
            AssetDatabase.ImportAsset(SlotSpritePath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(SlotSpritePath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("생성한 슬롯 배경 TextureImporter를 찾지 못했습니다.");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SlotSpritePath);
            if (sprite == null)
            {
                throw new InvalidOperationException("생성한 슬롯 배경을 Sprite로 불러오지 못했습니다.");
            }

            ValidateAssetGuid(SlotSpritePath);
            return sprite;
        }

        /// <summary>기존 공통 슬롯 Prefab을 검증하거나 새 Prefab을 생성합니다.</summary>
        private static InventorySlotView LoadOrCreateSlotPrefab(
            Sprite slotSprite,
            TMP_FontAsset tmpFont,
            List<string> createdAssets)
        {
            GameObject existingAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath);
            InventorySlotView existing = existingAsset != null ? existingAsset.GetComponent<InventorySlotView>() : null;
            if (existing != null)
            {
                ValidateAssetGuid(SlotPrefabPath);
                if (!existing.IsConfigured)
                {
                    throw new InvalidOperationException($"기존 슬롯 Prefab이 TMP 참조를 갖추지 않았습니다. Upgrade Inventory UI Text To TMP를 먼저 실행해 주세요: {SlotPrefabPath}");
                }

                return existing;
            }

            if (File.Exists(SlotPrefabPath))
            {
                throw new InvalidOperationException($"같은 경로에 InventorySlotView가 없는 에셋이 있습니다: {SlotPrefabPath}");
            }

            GameObject root = CreateRectObject("Inventory Slot", null);
            try
            {
                Image background = root.AddComponent<Image>();
                background.sprite = slotSprite;
                background.color = new Color(0.12f, 0.13f, 0.16f, 1f);
                background.raycastTarget = true;
                Outline outline = root.AddComponent<Outline>();
                outline.effectColor = new Color(1f, 0.78f, 0.24f, 1f);
                outline.effectDistance = new Vector2(3f, 3f);
                outline.enabled = false;

                Image icon = CreateImageChild("Icon", root.transform, slotSprite, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.72f, 0.72f));
                icon.preserveAspect = true;
                icon.raycastTarget = false;

                TextMeshProUGUI amount = CreateTmpUiText("Amount", root.transform, tmpFont, 20, TextAlignmentOptions.MidlineRight,
                    new Vector2(0.16f, 0.01f), new Vector2(0.98f, 0.38f));
                amount.color = new Color(1f, 0.9f, 0.55f, 1f);
                amount.fontStyle = FontStyles.Bold;
                Outline amountOutline = amount.gameObject.AddComponent<Outline>();
                amountOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
                amountOutline.effectDistance = new Vector2(1f, -1f);

                TextMeshProUGUI quickAmount = CreateTmpText("Quick Amount", root.transform, tmpFont, 20f,
                    TextAlignmentOptions.BottomRight, new Vector2(0.16f, 0.01f), new Vector2(0.98f, 0.38f));
                quickAmount.color = new Color(1f, 0.9f, 0.55f, 1f);
                quickAmount.fontStyle = FontStyles.Bold;
                CreateTmpText("Key Label", root.transform, tmpFont, 19f, TextAlignmentOptions.TopLeft,
                    new Vector2(0.04f, 0.72f), new Vector2(0.42f, 0.98f));

                InventorySlotView slotView = root.AddComponent<InventorySlotView>();
                SerializedObject serialized = new SerializedObject(slotView);
                SetObjectReference(serialized, "slotRect", root.transform);
                SetObjectReference(serialized, "backgroundImage", background);
                SetObjectReference(serialized, "iconImage", icon);
                SetObjectReference(serialized, "iconPlaceholderSprite", slotSprite);
                SetObjectReference(serialized, "amountText", amount);
                SetObjectReference(serialized, "quickAmountText", quickAmount);
                SetObjectReference(serialized, "keyText", quickAmount.transform.parent.Find("Key Label").GetComponent<TMP_Text>());
                SetObjectReference(serialized, "selectionOutline", outline);
                serialized.FindProperty("emptyColor").colorValue = new Color(0.12f, 0.13f, 0.16f, 1f);
                serialized.FindProperty("occupiedColor").colorValue = new Color(0.2f, 0.22f, 0.26f, 1f);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                InventorySlotView prefab = SavePrefab(root, SlotPrefabPath, createdAssets).GetComponent<InventorySlotView>();
                ValidateAssetGuid(SlotPrefabPath);
                if (prefab == null || !prefab.IsConfigured)
                {
                    throw new InvalidOperationException("저장한 InventorySlot Prefab의 참조 검증에 실패했습니다.");
                }

                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>기존 레시피 행 Prefab을 검증하거나 새 Prefab을 생성합니다.</summary>
        private static InventoryRecipeRowView LoadOrCreateRecipeRowPrefab(TMP_FontAsset tmpFont, List<string> createdAssets)
        {
            GameObject existingAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RecipeRowPrefabPath);
            InventoryRecipeRowView existing = existingAsset != null
                ? existingAsset.GetComponent<InventoryRecipeRowView>()
                : null;
            if (existing != null)
            {
                ValidateAssetGuid(RecipeRowPrefabPath);
                if (!existing.IsConfigured)
                {
                    throw new InvalidOperationException($"기존 레시피 Prefab이 TMP 참조를 갖추지 않았습니다. Upgrade Inventory UI Text To TMP를 먼저 실행해 주세요: {RecipeRowPrefabPath}");
                }

                return existing;
            }

            if (File.Exists(RecipeRowPrefabPath))
            {
                throw new InvalidOperationException($"같은 경로에 InventoryRecipeRowView가 없는 에셋이 있습니다: {RecipeRowPrefabPath}");
            }

            GameObject root = CreateRectObject("Inventory Recipe Row", null);
            try
            {
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 52f);
                Image background = root.AddComponent<Image>();
                background.color = new Color(0.15f, 0.17f, 0.2f, 1f);
                background.raycastTarget = false;
                LayoutElement layoutElement = root.AddComponent<LayoutElement>();
                layoutElement.minHeight = 52f;
                layoutElement.preferredHeight = 52f;

                TextMeshProUGUI title = CreateTmpUiText("Name", root.transform, tmpFont, 22, TextAlignmentOptions.MidlineLeft,
                    new Vector2(0.05f, 0f), new Vector2(0.95f, 1f));
                InventoryRecipeRowView rowView = root.AddComponent<InventoryRecipeRowView>();
                SerializedObject serialized = new SerializedObject(rowView);
                SetObjectReference(serialized, "rowRect", root.transform);
                SetObjectReference(serialized, "backgroundImage", background);
                SetObjectReference(serialized, "titleText", title);
                serialized.FindProperty("selectedColor").colorValue = new Color(0.28f, 0.34f, 0.4f, 1f);
                serialized.FindProperty("normalColor").colorValue = new Color(0.15f, 0.17f, 0.2f, 1f);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                InventoryRecipeRowView prefab = SavePrefab(root, RecipeRowPrefabPath, createdAssets)
                    .GetComponent<InventoryRecipeRowView>();
                ValidateAssetGuid(RecipeRowPrefabPath);
                if (prefab == null || !prefab.IsConfigured)
                {
                    throw new InvalidOperationException("저장한 InventoryRecipeRow Prefab의 참조 검증에 실패했습니다.");
                }

                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>Inspector에서 모든 표시 요소를 편집할 수 있는 Canvas와 영역 계층을 생성합니다.</summary>
        private static InventoryCanvasView CreateSceneCanvas(
            Scene scene,
            InventorySlotView slotPrefab,
            InventoryRecipeRowView recipePrefab,
            TMP_FontAsset tmpFont)
        {
            GameObject canvasRoot = new GameObject(
                CanvasName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasRoot, "Create Inventory Canvas");
            SceneManager.MoveGameObjectToScene(canvasRoot, scene);

            Canvas canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject closedDock = CreateRectObject("Closed Quickbar Dock", canvasRoot.transform);
            SetAnchors(closedDock.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(HotbarWidth, SlotSize), new Vector2(0f, 22f));
            GameObject quickbar = CreateRectObject("Quickbar Container", closedDock.transform);
            ConfigureGrid(quickbar.AddComponent<GridLayoutGroup>(), GridLayoutGroup.Constraint.FixedColumnCount, HotbarCount,
                GridLayoutGroup.Axis.Horizontal, new Vector2(SlotSize, SlotSize), new Vector2(SlotSpacing, SlotSpacing));

            GameObject inventoryPanel = CreateRectObject("Inventory Panel", canvasRoot.transform);
            SetAnchors(inventoryPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(1220f, 570f), Vector2.zero);
            Image panelImage = inventoryPanel.AddComponent<Image>();
            panelImage.color = PanelColor;
            panelImage.raycastTarget = true;
            CreateTmpUiText("Inventory Title", inventoryPanel.transform, tmpFont, 36, TextAlignmentOptions.MidlineLeft,
                new Vector2(0.025f, 0.91f), new Vector2(0.45f, 0.99f), "Inventory");

            GameObject openDock = CreateRectObject("Open Quickbar Dock", inventoryPanel.transform);
            SetAnchors(openDock.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(HotbarWidth, SlotSize), new Vector2(24f, -44f));

            GameObject storageGrid = CreateRectObject("Storage Grid", inventoryPanel.transform);
            SetAnchors(storageGrid.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(StorageWidth, StorageHeight), new Vector2(24f, -112f));
            GridLayoutGroup storageLayout = storageGrid.AddComponent<GridLayoutGroup>();
            ConfigureGrid(storageLayout, GridLayoutGroup.Constraint.FixedColumnCount, StorageColumnCount,
                GridLayoutGroup.Axis.Horizontal, new Vector2(SlotSize, SlotSize), new Vector2(SlotSpacing, SlotSpacing));

            GameObject equipmentPanel = CreateRectObject("Equipment Panel", inventoryPanel.transform);
            SetAnchors(equipmentPanel.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(190f, 272f), new Vector2(584f, -54f));
            equipmentPanel.AddComponent<Image>().color = SectionColor;
            CreateTmpUiText("Armor Header", equipmentPanel.transform, tmpFont, 24, TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0.91f), new Vector2(1f, 1f), "Armor");
            GameObject armorRoot = CreateRectObject("Armor Slots", equipmentPanel.transform);
            SetAnchors(armorRoot.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(54f, 162f), new Vector2(86f, -26f));
            GridLayoutGroup armorLayout = armorRoot.AddComponent<GridLayoutGroup>();
            ConfigureGrid(armorLayout, GridLayoutGroup.Constraint.FixedColumnCount, 1, GridLayoutGroup.Axis.Vertical,
                new Vector2(SlotSize, SlotSize), new Vector2(SlotSpacing, SlotSpacing));
            CreateTmpUiText("Helmet Label", equipmentPanel.transform, tmpFont, 18, TextAlignmentOptions.MidlineRight,
                new Vector2(0f, 0.72f), new Vector2(0.44f, 0.88f), "Helmet");
            CreateTmpUiText("Chest Label", equipmentPanel.transform, tmpFont, 18, TextAlignmentOptions.MidlineRight,
                new Vector2(0f, 0.51f), new Vector2(0.44f, 0.67f), "Chest");
            CreateTmpUiText("Legs Label", equipmentPanel.transform, tmpFont, 18, TextAlignmentOptions.MidlineRight,
                new Vector2(0f, 0.30f), new Vector2(0.44f, 0.46f), "Legs");
            CreateTmpUiText("Accessories Header", equipmentPanel.transform, tmpFont, 23, TextAlignmentOptions.MidlineLeft,
                new Vector2(0.04f, 0.19f), new Vector2(0.96f, 0.28f), "Accessories");
            GameObject accessoryRoot = CreateRectObject("Accessory Slots", equipmentPanel.transform);
            SetAnchors(accessoryRoot.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(162f, SlotSize), new Vector2(14f, 14f));
            GridLayoutGroup accessoryLayout = accessoryRoot.AddComponent<GridLayoutGroup>();
            ConfigureGrid(accessoryLayout, GridLayoutGroup.Constraint.FixedColumnCount, 3, GridLayoutGroup.Axis.Horizontal,
                new Vector2(SlotSize, SlotSize), new Vector2(SlotSpacing, SlotSpacing));

            GameObject craftingPanel = CreateRectObject("Crafting Panel", inventoryPanel.transform);
            SetAnchors(craftingPanel.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(350f, 500f), new Vector2(-24f, -42f));
            craftingPanel.AddComponent<Image>().color = SectionColor;
            CreateTmpUiText("Crafting Title", craftingPanel.transform, tmpFont, 30, TextAlignmentOptions.MidlineLeft,
                new Vector2(0.06f, 0.91f), new Vector2(0.94f, 0.99f), "Crafting");
            GameObject recipeList = CreateRectObject("Crafting Recipe List", craftingPanel.transform);
            SetAnchors(recipeList.GetComponent<RectTransform>(), new Vector2(0.06f, 0.48f), new Vector2(0.94f, 0.88f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            VerticalLayoutGroup recipeLayout = recipeList.AddComponent<VerticalLayoutGroup>();
            recipeLayout.spacing = 4f;
            recipeLayout.childControlWidth = true;
            recipeLayout.childControlHeight = true;
            recipeLayout.childForceExpandWidth = true;
            recipeLayout.childForceExpandHeight = false;
            recipeLayout.padding = new RectOffset(2, 2, 2, 2);

            Image resultIcon = CreateImageChild("Crafting Result Icon", craftingPanel.transform, slotPrefab.IconPlaceholderSprite,
                new Vector2(0.06f, 0.36f), new Vector2(0.22f, 0.46f), Vector2.zero);
            resultIcon.preserveAspect = true;
            resultIcon.raycastTarget = false;
            CreateTmpUiText("Crafting Result Name", craftingPanel.transform, tmpFont, 24, TextAlignmentOptions.MidlineLeft,
                new Vector2(0.27f, 0.36f), new Vector2(0.94f, 0.46f));
            CreateTmpUiText("Crafting Materials", craftingPanel.transform, tmpFont, 19, TextAlignmentOptions.TopLeft,
                new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.33f));
            GameObject craftButton = CreateRectObject("Craft Button", craftingPanel.transform);
            SetAnchors(craftButton.GetComponent<RectTransform>(), new Vector2(0.52f, 0.025f), new Vector2(0.94f, 0.105f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Image craftButtonImage = craftButton.AddComponent<Image>();
            craftButtonImage.color = new Color(0.24f, 0.25f, 0.28f, 1f);
            Button button = craftButton.AddComponent<Button>();
            button.targetGraphic = craftButtonImage;
            CreateTmpUiText("Label", craftButton.transform, tmpFont, 22, TextAlignmentOptions.Midline, Vector2.zero, Vector2.one, "Craft");

            GameObject tooltip = CreateRectObject("Inventory Tooltip", canvasRoot.transform);
            SetAnchors(tooltip.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 1f), new Vector2(300f, 48f), Vector2.zero);
            tooltip.AddComponent<Image>().color = new Color(0.04f, 0.04f, 0.05f, 0.96f);
            CreateTmpUiText("Text", tooltip.transform, tmpFont, 24, TextAlignmentOptions.MidlineLeft,
                new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f));
            tooltip.SetActive(false);

            GameObject carried = CreateRectObject("Carried Inventory Item", canvasRoot.transform);
            SetAnchors(carried.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(88f, 88f), Vector2.zero);
            CanvasGroup canvasGroup = carried.AddComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = false;
            Image carriedIcon = CreateImageChild("Icon", carried.transform, slotPrefab.IconPlaceholderSprite,
                new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f), Vector2.zero);
            carriedIcon.preserveAspect = true;
            carriedIcon.raycastTarget = false;
            CreateTmpUiText("Amount", carried.transform, tmpFont, 22, TextAlignmentOptions.MidlineRight,
                new Vector2(0.42f, 0.02f), new Vector2(1f, 0.34f));
            carried.SetActive(false);

            InventoryCanvasView view = canvasRoot.AddComponent<InventoryCanvasView>();
            SerializedObject serialized = new SerializedObject(view);
            SetObjectReference(serialized, "canvas", canvas);
            SetObjectReference(serialized, "inventoryPanel", inventoryPanel);
            SetObjectReference(serialized, "quickbarContainer", quickbar);
            SetObjectReference(serialized, "closedQuickbarDock", closedDock.transform);
            SetObjectReference(serialized, "openQuickbarDock", openDock.transform);
            SetObjectReference(serialized, "storageGridRoot", storageGrid.transform);
            SetObjectReference(serialized, "armorSlotsRoot", armorRoot.transform);
            SetObjectReference(serialized, "accessorySlotsRoot", accessoryRoot.transform);
            SetObjectReference(serialized, "equipmentPanel", equipmentPanel.transform);
            SetObjectReference(serialized, "craftingPanel", craftingPanel.transform);
            SetObjectReference(serialized, "recipeListRoot", recipeList.transform);
            SetObjectReference(serialized, "slotPrefab", slotPrefab);
            SetObjectReference(serialized, "recipeRowPrefab", recipePrefab);
            SetObjectReference(serialized, "quickbarLayout", quickbar.GetComponent<GridLayoutGroup>());
            SetObjectReference(serialized, "storageLayout", storageLayout);
            SetObjectReference(serialized, "armorLayout", armorLayout);
            SetObjectReference(serialized, "accessoryLayout", accessoryLayout);
            SetObjectReference(serialized, "tooltipRoot", tooltip.transform);
            SetObjectReference(serialized, "tooltipText", tooltip.transform.Find("Text").GetComponent<TextMeshProUGUI>());
            SetObjectReference(serialized, "carriedItemRoot", carried.transform);
            SetObjectReference(serialized, "carriedItemIcon", carriedIcon);
            SetObjectReference(serialized, "carriedItemAmount", carried.transform.Find("Amount").GetComponent<TextMeshProUGUI>());
            SetObjectReference(serialized, "craftingResultIcon", resultIcon);
            SetObjectReference(serialized, "craftingResultName", craftingPanel.transform.Find("Crafting Result Name").GetComponent<TextMeshProUGUI>());
            SetObjectReference(serialized, "craftingMaterialsText", craftingPanel.transform.Find("Crafting Materials").GetComponent<TextMeshProUGUI>());
            SetObjectReference(serialized, "craftButtonRect", craftButton.transform);
            SetObjectReference(serialized, "craftButtonBackground", craftButtonImage);
            SetObjectReference(serialized, "craftButtonLabel", craftButton.transform.Find("Label").GetComponent<TextMeshProUGUI>());
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (!view.IsConfigured)
            {
                throw new InvalidOperationException("Scene에 생성한 InventoryCanvasView 참조 검증에 실패했습니다.");
            }

            return view;
        }

        /// <summary>새 Canvas를 Player의 sceneView 필드에 연결하고 기존 참조를 덮어쓰지 않습니다.</summary>
        private static void ConnectPlayerView(PlayerInventoryUI playerUi, InventoryCanvasView view)
        {
            SerializedObject serialized = new SerializedObject(playerUi);
            SerializedProperty property = serialized.FindProperty("sceneView");
            if (property == null || property.objectReferenceValue != null)
            {
                throw new InvalidOperationException("PlayerInventoryUI.sceneView가 비어 있지 않아 연결을 중단했습니다.");
            }

            Undo.RecordObject(playerUi, "Connect Inventory Canvas View");
            property.objectReferenceValue = view;
            serialized.ApplyModifiedProperties();
            serialized.Update();
            if (serialized.FindProperty("sceneView").objectReferenceValue != view)
            {
                throw new InvalidOperationException("PlayerInventoryUI.sceneView 연결을 다시 읽었을 때 참조가 일치하지 않습니다.");
            }

            EditorUtility.SetDirty(playerUi);
        }

        /// <summary>UI Prefab을 저장하고 생성된 에셋 경로를 실패 시 정리 목록에 추가합니다.</summary>
        /// <summary>Prefab을 저장한 뒤 AssetDatabase에서 영속 에셋으로 다시 불러옵니다.</summary>
        private static GameObject SavePrefab(GameObject root, string path, List<string> createdAssets)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            if (prefab == null)
            {
                throw new InvalidOperationException($"Prefab 저장에 실패했습니다: {path}");
            }

            createdAssets.Add(path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Prefab 에셋 GUID가 해당 경로를 다시 가리키는지 확인합니다.</summary>
        private static void ValidateAssetGuid(string path)
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid) || AssetDatabase.GUIDToAssetPath(guid) != path)
            {
                throw new InvalidOperationException($"에셋 GUID 참조가 유효하지 않습니다: {path}");
            }
        }

        /// <summary>활성 씬의 전체 계층에서 이름이 같은 오브젝트가 있는지 찾아 중복 생성을 막습니다.</summary>
        private static GameObject FindSceneObject(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                {
                    if (transforms[j].name == objectName)
                    {
                        return transforms[j].gameObject;
                    }
                }
            }

            return null;
        }

        /// <summary>부모 폴더부터 확인해 필요한 에셋 폴더만 생성합니다.</summary>
        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            int separator = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, separator);
            string folderName = folderPath.Substring(separator + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        /// <summary>이번 실행에서 새로 만든 에셋만 역순으로 제거해 기존 에셋을 보존합니다.</summary>
        private static void DeleteAssetsCreatedByThisRun(List<string> paths)
        {
            for (int i = paths.Count - 1; i >= 0; i--)
            {
                AssetDatabase.DeleteAsset(paths[i]);
            }
        }

        /// <summary>변환할 Scene과 Prefab 원본 및 GUID 메타 파일을 Library에 복사해 복구 지점을 만듭니다.</summary>
        private static Dictionary<string, string> CreateInventoryUiBackups(
            bool includeScene,
            bool includeSlotPrefab,
            bool includeRecipePrefab,
            out string backupDirectory)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string backupName = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N");
            backupDirectory = Path.Combine(projectRoot, "Library", "UndergridInventoryUIBackups", backupName);
            Directory.CreateDirectory(backupDirectory);

            Dictionary<string, string> backups = new Dictionary<string, string>();
            if (includeScene)
            {
                BackupInventoryUiFile(MainScenePath, backupDirectory, backups);
            }

            if (includeSlotPrefab)
            {
                BackupInventoryUiFile(SlotPrefabPath, backupDirectory, backups);
            }

            if (includeRecipePrefab)
            {
                BackupInventoryUiFile(RecipeRowPrefabPath, backupDirectory, backups);
            }

            return backups;
        }

        /// <summary>에셋 파일과 존재하는 .meta 파일을 동일한 상대 경로로 백업합니다.</summary>
        private static void BackupInventoryUiFile(
            string assetPath,
            string backupDirectory,
            Dictionary<string, string> backups)
        {
            string sourcePath = GetProjectFilePath(assetPath);
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException($"변환 대상 에셋을 찾지 못했습니다: {assetPath}", sourcePath);
            }

            CopyInventoryUiBackup(assetPath, sourcePath, backupDirectory, backups);
            string metaAssetPath = assetPath + ".meta";
            string metaSourcePath = GetProjectFilePath(metaAssetPath);
            if (File.Exists(metaSourcePath))
            {
                CopyInventoryUiBackup(metaAssetPath, metaSourcePath, backupDirectory, backups);
            }
        }

        /// <summary>프로젝트 상대 경로를 보존해 원본 파일의 백업 사본을 만듭니다.</summary>
        private static void CopyInventoryUiBackup(
            string projectRelativePath,
            string sourcePath,
            string backupDirectory,
            Dictionary<string, string> backups)
        {
            string backupPath = Path.Combine(
                backupDirectory,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(backupPath));
            File.Copy(sourcePath, backupPath, true);
            backups.Add(projectRelativePath, backupPath);
        }

        /// <summary>변환 오류 시 저장된 Prefab을 백업 바이트로 복구하고 Unity AssetDatabase를 다시 읽힙니다.</summary>
        private static string RestoreInventoryUiBackups(Dictionary<string, string> backups)
        {
            List<string> errors = new List<string>();
            foreach (KeyValuePair<string, string> backup in backups)
            {
                try
                {
                    File.Copy(backup.Value, GetProjectFilePath(backup.Key), true);
                }
                catch (Exception exception)
                {
                    errors.Add($"{backup.Key}: {exception.Message}");
                }
            }

            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            }
            catch (Exception exception)
            {
                errors.Add("AssetDatabase 갱신: " + exception.Message);
            }

            return errors.Count == 0 ? null : string.Join("\n", errors);
        }

        /// <summary>Unity 프로젝트 루트를 기준으로 에셋 파일의 절대 경로를 계산합니다.</summary>
        private static string GetProjectFilePath(string projectRelativePath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.Combine(
                projectRoot,
                projectRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        }

        /// <summary>직렬화 필드를 이름으로 찾아 컴포넌트 참조를 연결하고 누락된 필드는 오류로 처리합니다.</summary>
        private static bool SetObjectReference(SerializedObject serialized, string propertyName, UnityEngine.Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException($"직렬화 필드를 찾지 못했습니다: {propertyName}");
            }

            if (property.objectReferenceValue == value)
            {
                return false;
            }

            property.objectReferenceValue = value;
            return true;
        }

        /// <summary>UI 계층에서 Anchor를 지정할 수 있는 RectTransform 오브젝트를 만듭니다.</summary>
        private static GameObject CreateRectObject(string objectName, Transform parent)
        {
            GameObject gameObject = new GameObject(objectName, typeof(RectTransform));
            if (parent != null)
            {
                gameObject.transform.SetParent(parent, false);
            }

            return gameObject;
        }

        /// <summary>Inspector에서 Sprite와 색상을 바꿀 수 있는 UI Image 자식을 구성합니다.</summary>
        private static Image CreateImageChild(
            string objectName,
            Transform parent,
            Sprite sprite,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 sizeDelta)
        {
            GameObject child = CreateRectObject(objectName, parent);
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = (anchorMin + anchorMax) * 0.5f;
            rect.sizeDelta = sizeDelta;
            Image image = child.AddComponent<Image>();
            image.sprite = sprite;
            return image;
        }

        /// <summary>Canvas에 배치할 TMP 텍스트를 만들고 RectTransform 기준점을 적용합니다.</summary>
        private static TextMeshProUGUI CreateTmpUiText(
            string objectName,
            Transform parent,
            TMP_FontAsset font,
            int size,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string initialText = "")
        {
            GameObject child = CreateRectObject(objectName, parent);
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TextMeshProUGUI text = child.AddComponent<TextMeshProUGUI>();
            ApplyTmpDefaults(text, font, size);
            text.alignment = alignment;
            text.color = Color.white;
            text.text = initialText;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Truncate;
            return text;
        }

        /// <summary>퀵슬롯 키와 수량에 사용하는 TextMeshPro 요소를 구성합니다.</summary>
        private static TextMeshProUGUI CreateTmpText(
            string objectName,
            Transform parent,
            TMP_FontAsset font,
            float size,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            GameObject child = CreateRectObject(objectName, parent);
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TextMeshProUGUI text = child.AddComponent<TextMeshProUGUI>();
            ApplyTmpDefaults(text, font, size);
            text.alignment = alignment;
            text.color = Color.white;
            return text;
        }

        /// <summary>레이아웃 영역의 부모 기준 위치, 크기와 Anchor를 지정합니다.</summary>
        private static void SetAnchors(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 size,
            Vector2 position)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        /// <summary>반복 슬롯 그룹의 배치 방향과 공통 셀 크기·간격을 설정합니다.</summary>
        private static void ConfigureGrid(
            GridLayoutGroup layout,
            GridLayoutGroup.Constraint constraint,
            int count,
            GridLayoutGroup.Axis axis,
            Vector2 cellSize,
            Vector2 spacing)
        {
            layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            layout.startAxis = axis;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.constraint = constraint;
            layout.constraintCount = count;
            layout.cellSize = cellSize;
            layout.spacing = spacing;
        }
    }
}
