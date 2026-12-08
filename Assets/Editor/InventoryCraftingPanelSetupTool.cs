using System;
using System.IO;
using Prohect_DOD_Undergird.Player;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Prohect_DOD_Undergird.EditorTools
{
    /// <summary>기존 제작 패널에 검색, 스크롤 목록과 고정 상세 영역을 추가합니다.</summary>
    public static class InventoryCraftingPanelSetupTool
    {
        private const string MainScenePath = "Assets/Scenes/Main.unity";
        private const string RecipePrefabPath = "Assets/Prefabs/UI/InventoryRecipeRow.prefab";
        private const string KoreanFontPath = "Assets/Fonts/NotoSansKR-Medium SDF.asset";
        private const string ViewportName = "Crafting Recipe Viewport";
        private const string ContentName = "Crafting Recipe Content";
        private const string SearchName = "Crafting Material Search Slot";
        private const string DescriptionName = "Crafting Description";

        /// <summary>저장된 Main 씬과 기존 제작 행 Prefab을 재사용해 제작 UI를 구성합니다.</summary>
        [MenuItem("Tools/Undergrid/Setup Crafting Panel")]
        private static void SetupCraftingPanel()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != MainScenePath)
            {
                EditorUtility.DisplayDialog("제작 UI 설정", "Main 씬을 연 뒤 메뉴를 실행해 주세요.", "확인");
                return;
            }

            InventoryCanvasView[] views = UnityEngine.Object.FindObjectsByType<InventoryCanvasView>(FindObjectsSortMode.None);
            if (views.Length != 1 || !views[0].IsConfigured)
            {
                EditorUtility.DisplayDialog("제작 UI 설정", "Main 씬의 InventoryCanvasView 참조를 확인할 수 없어 변경하지 않았습니다.", "확인");
                return;
            }

            InventoryCanvasView view = views[0];
            GameObject recipePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RecipePrefabPath);
            TMP_FontAsset koreanFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontPath);
            if (recipePrefab == null || koreanFont == null || view.CraftingPanel == null || view.RecipeListRoot == null)
            {
                EditorUtility.DisplayDialog("제작 UI 설정", "기존 레시피 행 Prefab, 한글 TMP Font Asset 또는 Crafting 참조가 없어 중단했습니다.", "확인");
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "제작 UI 설정",
                    "기존 Crafting 패널과 레시피 행 Prefab에 제작 전용 요소를 추가합니다. 인벤토리·장비 영역은 변경하지 않습니다. 계속하시겠습니까?",
                    "구성",
                    "취소"))
            {
                return;
            }

            string prefabBackup = Path.Combine(Path.GetTempPath(), "Undergrid-InventoryRecipeRow.prefab.backup");
            string prefabAbsolutePath = Path.GetFullPath(RecipePrefabPath);
            File.Copy(prefabAbsolutePath, prefabBackup, true);
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Undergrid Crafting Panel");
            bool prefabSaved = false;
            try
            {
                prefabSaved = true;
                ConfigureRecipePrefab(recipePrefab, koreanFont);
                EnsureEventSystem();
                ConfigureScene(view, koreanFont);
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undoGroup);
                EditorUtility.DisplayDialog(
                    "제작 UI 설정 완료",
                    "기존 Crafting 패널에 ScrollRect, 재료 검색 슬롯, 상세 설명을 구성했습니다. Main 씬을 저장한 뒤 Play Mode에서 확인해 주세요.",
                    "확인");
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                if (prefabSaved)
                {
                    File.Copy(prefabBackup, prefabAbsolutePath, true);
                    AssetDatabase.Refresh();
                }

                Debug.LogException(exception);
                EditorUtility.DisplayDialog("제작 UI 설정 실패", "이번 씬 변경은 Undo로 되돌렸습니다. Prefab 백업을 복원했습니다. Console에서 원인을 확인해 주세요.", "확인");
            }
            finally
            {
                if (File.Exists(prefabBackup))
                {
                    File.Delete(prefabBackup);
                }
            }
        }

        /// <summary>기존 레시피 행 Prefab에 결과 아이콘을 추가하고 제목 영역을 확보합니다.</summary>
        private static void ConfigureRecipePrefab(GameObject prefabAsset, TMP_FontAsset koreanFont)
        {
            string assetPath = AssetDatabase.GetAssetPath(prefabAsset);
            GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
            try
            {
                InventoryRecipeRowView rowView = root.GetComponent<InventoryRecipeRowView>();
                if (rowView == null)
                {
                    throw new InvalidOperationException("레시피 행 Prefab에 InventoryRecipeRowView가 없습니다.");
                }

                RectTransform rowRect = rowView.RowRect;
                Transform iconTransform = rowRect.Find("Recipe Icon");
                if (iconTransform == null)
                {
                    GameObject iconObject = new GameObject("Recipe Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    iconObject.transform.SetParent(rowRect, false);
                    iconTransform = iconObject.transform;
                }

                RectTransform iconRect = (RectTransform)iconTransform;
                SetAnchors(iconRect, new Vector2(0.04f, 0.12f), new Vector2(0.24f, 0.88f));
                Image icon = iconTransform.GetComponent<Image>();
                icon.raycastTarget = false;
                icon.preserveAspect = true;

                RectTransform titleRect = rowView.Title.rectTransform;
                SetAnchors(titleRect, new Vector2(0.29f, 0f), new Vector2(0.96f, 1f));
                rowView.Title.font = koreanFont;
                rowView.Title.fontSize = 18f;
                rowView.Title.enableAutoSizing = true;
                rowView.Title.fontSizeMin = 14f;
                rowView.Title.fontSizeMax = 18f;
                rowView.Title.alignment = TextAlignmentOptions.MidlineLeft;
                rowView.Title.raycastTarget = false;

                SerializedObject serializedView = new SerializedObject(rowView);
                serializedView.FindProperty("recipeIcon").objectReferenceValue = icon;
                serializedView.ApplyModifiedPropertiesWithoutUndo();
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                InventoryRecipeRowView savedView = savedPrefab != null
                    ? savedPrefab.GetComponent<InventoryRecipeRowView>()
                    : null;
                if (savedView == null || !savedView.IsConfigured || savedView.RecipeIcon == null)
                {
                    throw new InvalidOperationException("레시피 행 Prefab 저장 후 TMP 제목 또는 결과 아이콘 참조를 확인하지 못했습니다.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>기존 패널 안에서 목록만 스크롤하고 검색·상세·제작 영역은 고정합니다.</summary>
        private static void ConfigureScene(InventoryCanvasView view, TMP_FontAsset koreanFont)
        {
            RectTransform panel = view.CraftingPanel;
            ScrollRect scroll = view.RecipeScrollRect;
            RectTransform scrollRoot = scroll != null ? (RectTransform)scroll.transform : view.RecipeListRoot;
            if (scroll == null)
            {
                scroll = Undo.AddComponent<ScrollRect>(scrollRoot.gameObject);
            }

            SetAnchors(scrollRoot, new Vector2(0.04f, 0.13f), new Vector2(0.35f, 0.89f));
            RectTransform content = ConfigureRecipeScroll(scrollRoot, scroll);
            RectTransform searchSlot = ConfigureSearchSlot(panel, koreanFont, out Image searchIcon, out TextMeshProUGUI searchLabel);
            ConfigureRecipeDetails(panel, view, koreanFont, out TextMeshProUGUI description);
            ConfigureCraftButton(view, koreanFont);
            ConnectSceneView(view, scroll, content, searchSlot, searchIcon, searchLabel, description);
            EditorUtility.SetDirty(view);
        }

        /// <summary>ScrollRect 휠·드래그 입력에 필요한 EventSystem과 Input System 모듈을 보장합니다.</summary>
        private static void EnsureEventSystem()
        {
            EventSystem[] systems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None);
            if (systems.Length > 1)
            {
                throw new InvalidOperationException("Main 씬에 EventSystem이 여러 개 있어 입력 중복을 방지하기 위해 중단했습니다.");
            }

            EventSystem system;
            if (systems.Length == 0)
            {
                GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
                Undo.RegisterCreatedObjectUndo(eventSystemObject, "Create EventSystem");
                system = eventSystemObject.GetComponent<EventSystem>();
            }
            else
            {
                system = systems[0];
            }

            if (system.GetComponent<BaseInputModule>() != null)
            {
                return;
            }

            // 프로젝트 입력 설정은 Both이므로 기존 코드와 같은 Standalone 모듈로 UI 휠·드래그 이벤트를 처리합니다.
            Undo.AddComponent<StandaloneInputModule>(system.gameObject);
        }

        /// <summary>목록 루트에 세로 ScrollRect와 마스크 처리된 레시피 Content를 준비합니다.</summary>
        private static RectTransform ConfigureRecipeScroll(RectTransform scrollRoot, ScrollRect scroll)
        {
            Undo.RecordObject(scroll, "Configure crafting ScrollRect");
            VerticalLayoutGroup oldLayout = scrollRoot.GetComponent<VerticalLayoutGroup>();
            if (oldLayout != null)
            {
                Undo.RecordObject(oldLayout, "Disable old recipe list layout");
                oldLayout.enabled = false;
            }

            RectTransform viewport = EnsureChild(scrollRoot, ViewportName);
            SetAnchors(viewport, Vector2.zero, Vector2.one);
            Image viewportImage = EnsureComponent<Image>(viewport.gameObject);
            viewportImage.color = new Color(1f, 1f, 1f, 0f);
            viewportImage.raycastTarget = true;
            EnsureComponent<RectMask2D>(viewport.gameObject);

            RectTransform content = EnsureChild(viewport, ContentName);
            Undo.RecordObject(content, "Configure crafting recipe content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            ConfigureRecipeContentLayout(content);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 32f;
            return content;
        }

        /// <summary>레시피 수에 맞춰 Content의 높이를 늘리는 기본 목록 배치를 지정합니다.</summary>
        private static void ConfigureRecipeContentLayout(RectTransform content)
        {
            VerticalLayoutGroup layout = EnsureComponent<VerticalLayoutGroup>(content.gameObject);
            layout.padding = new RectOffset(2, 2, 2, 2);
            layout.spacing = 5f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = EnsureComponent<ContentSizeFitter>(content.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        /// <summary>인벤토리 아이템을 표시하되 소비하지 않는 재료 검색 슬롯을 구성합니다.</summary>
        private static RectTransform ConfigureSearchSlot(
            RectTransform panel,
            TMP_FontAsset koreanFont,
            out Image searchIcon,
            out TextMeshProUGUI searchLabel)
        {
            RectTransform searchSlot = EnsureChild(panel, SearchName);
            SetAnchors(searchSlot, new Vector2(0.39f, 0.79f), new Vector2(0.55f, 0.9f));
            Image searchBackground = EnsureComponent<Image>(searchSlot.gameObject);
            searchBackground.color = new Color(0.12f, 0.14f, 0.18f, 1f);
            searchBackground.raycastTarget = true;
            searchIcon = EnsureImageChild(searchSlot, "Icon");
            SetAnchors((RectTransform)searchIcon.transform, new Vector2(0.12f, 0.25f), new Vector2(0.88f, 0.92f));
            searchIcon.preserveAspect = true;
            searchIcon.raycastTarget = false;
            searchIcon.enabled = false;
            searchLabel = EnsureTextChild(searchSlot, "Label", koreanFont, 13f);
            SetAnchors(searchLabel.rectTransform, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.26f));
            searchLabel.text = "재료 검색";
            searchLabel.alignment = TextAlignmentOptions.Center;
            searchLabel.raycastTarget = false;
            return searchSlot;
        }

        /// <summary>선택한 레시피의 결과, 재료 현황과 설명을 목록 바깥의 고정 영역에 배치합니다.</summary>
        private static void ConfigureRecipeDetails(
            RectTransform panel,
            InventoryCanvasView view,
            TMP_FontAsset koreanFont,
            out TextMeshProUGUI description)
        {
            Undo.RecordObject(view.CraftingResultIcon, "Configure selected recipe icon");
            SetAnchors(view.CraftingResultIcon.rectTransform, new Vector2(0.57f, 0.79f), new Vector2(0.68f, 0.9f));
            view.CraftingResultIcon.preserveAspect = true;
            view.CraftingResultIcon.raycastTarget = false;
            SetAnchors(view.CraftingResultName.rectTransform, new Vector2(0.7f, 0.79f), new Vector2(0.96f, 0.9f));
            ConfigureLabel(view.CraftingResultName, koreanFont, 18f, 14f, TextAlignmentOptions.MidlineLeft);

            SetAnchors(view.CraftingMaterialsText.rectTransform, new Vector2(0.39f, 0.48f), new Vector2(0.96f, 0.75f));
            ConfigureLabel(view.CraftingMaterialsText, koreanFont, 16f, 12f, TextAlignmentOptions.TopLeft);
            view.CraftingMaterialsText.enableWordWrapping = true;

            RectTransform descriptionRect = EnsureChild(panel, DescriptionName);
            SetAnchors(descriptionRect, new Vector2(0.39f, 0.17f), new Vector2(0.96f, 0.43f));
            description = EnsureComponent<TextMeshProUGUI>(descriptionRect.gameObject);
            ConfigureLabel(description, koreanFont, 15f, 12f, TextAlignmentOptions.TopLeft);
            description.enableWordWrapping = true;
            description.color = new Color(0.84f, 0.87f, 0.91f, 1f);
        }

        /// <summary>제작 버튼을 하단 상세 영역에 고정하고 한글 폰트로 읽기 쉽게 표시합니다.</summary>
        private static void ConfigureCraftButton(InventoryCanvasView view, TMP_FontAsset koreanFont)
        {
            SetAnchors(view.CraftButtonRect, new Vector2(0.58f, 0.04f), new Vector2(0.96f, 0.13f));
            ConfigureLabel(view.CraftButtonLabel, koreanFont, 18f, 14f, TextAlignmentOptions.Center);
        }

        /// <summary>TMP 텍스트의 공통 폰트 크기 범위와 Raycast 동작을 지정합니다.</summary>
        private static void ConfigureLabel(
            TextMeshProUGUI label,
            TMP_FontAsset font,
            float maximumSize,
            float minimumSize,
            TextAlignmentOptions alignment)
        {
            Undo.RecordObject(label, "Configure crafting TMP label");
            label.font = font;
            label.fontSize = maximumSize;
            label.enableAutoSizing = true;
            label.fontSizeMin = minimumSize;
            label.fontSizeMax = maximumSize;
            label.alignment = alignment;
            label.raycastTarget = false;
        }

        /// <summary>새 ScrollRect와 검색·설명 요소를 Scene View의 직렬화 참조에 연결합니다.</summary>
        private static void ConnectSceneView(
            InventoryCanvasView view,
            ScrollRect scroll,
            RectTransform content,
            RectTransform searchSlot,
            Image searchIcon,
            TextMeshProUGUI searchLabel,
            TextMeshProUGUI description)
        {
            SerializedObject serializedView = new SerializedObject(view);
            serializedView.FindProperty("recipeScrollRect").objectReferenceValue = scroll;
            serializedView.FindProperty("recipeListRoot").objectReferenceValue = content;
            serializedView.FindProperty("materialSearchSlot").objectReferenceValue = searchSlot;
            serializedView.FindProperty("materialSearchIcon").objectReferenceValue = searchIcon;
            serializedView.FindProperty("materialSearchLabel").objectReferenceValue = searchLabel;
            serializedView.FindProperty("craftingDescriptionText").objectReferenceValue = description;
            serializedView.ApplyModifiedProperties();
            if (view.RecipeScrollRect != scroll || view.RecipeListRoot != content ||
                view.MaterialSearchSlot != searchSlot || view.MaterialSearchIcon != searchIcon ||
                view.MaterialSearchLabel != searchLabel || view.CraftingDescriptionText != description ||
                scroll.viewport == null || scroll.content != content || scroll.horizontal || !scroll.vertical)
            {
                throw new InvalidOperationException("Crafting Scene View 참조 또는 ScrollRect 설정이 완전하지 않습니다.");
            }
        }

        /// <summary>기존 자식은 유지하고 이름이 같은 요소가 없을 때만 새 RectTransform을 만듭니다.</summary>
        private static RectTransform EnsureChild(RectTransform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            if (existing != null)
            {
                return (RectTransform)existing;
            }

            GameObject child = new GameObject(childName, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(child, $"Create {childName}");
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>필요한 컴포넌트가 없을 때만 Undo 가능한 방식으로 추가합니다.</summary>
        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            if (component == null)
            {
                component = Undo.AddComponent<T>(target);
            }

            Undo.RecordObject(component, $"Configure {typeof(T).Name}");
            return component;
        }

        /// <summary>RectTransform 기반 Image 자식을 재사용하거나 생성합니다.</summary>
        private static Image EnsureImageChild(RectTransform parent, string childName)
        {
            RectTransform child = EnsureChild(parent, childName);
            Image image = EnsureComponent<Image>(child.gameObject);
            image.color = Color.white;
            return image;
        }

        /// <summary>기존 TMP 자식을 재사용하거나 한글 폰트를 지정해 생성합니다.</summary>
        private static TextMeshProUGUI EnsureTextChild(RectTransform parent, string childName, TMP_FontAsset font, float size)
        {
            RectTransform child = EnsureChild(parent, childName);
            TextMeshProUGUI text = EnsureComponent<TextMeshProUGUI>(child.gameObject);
            text.font = font;
            text.fontSize = size;
            text.color = Color.white;
            return text;
        }

        /// <summary>패널 내부에서 직접 편집할 기준 Anchor와 오프셋을 설정합니다.</summary>
        private static void SetAnchors(RectTransform rect, Vector2 minimum, Vector2 maximum)
        {
            Undo.RecordObject(rect, "Set Crafting UI RectTransform");
            rect.anchorMin = minimum;
            rect.anchorMax = maximum;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }
    }
}
