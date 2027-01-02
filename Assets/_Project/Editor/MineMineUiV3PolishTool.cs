using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// MM-18 마무리 툴: 스킬 트리(상단 여백·하단 행 정렬·연결선 컨테이너)와
/// 연구소 v2(카테고리 서브 탭 + 구매 배수 토글 + 스크롤 카드 리스트)를 Game 씬에 적용한다.
/// Hub v3 툴 실행 후 이어서 실행하는 전제이며, 여러 번 실행해도 이름 기준으로 재사용해 중복 생성하지 않는다.
/// .meta 파일은 만들거나 고치지 않는다(Unity 에디터가 생성·관리).
/// </summary>
public static class MineMineUiV3PolishTool
{
    private const string Title = "MineMine Setup Week 4 Skill Lines & Lab v2";
    private const string FontFolder = "Assets/_Project/Fonts";
    private const int LabCardCount = 24;
    private const float LabCardHeight = 118f;
    private const float LabBuyButtonRightOffset = 176f; // BuyButton.anchoredPosition.x 크기(카드 오른쪽 기준)
    private const float LabBuyButtonWidth = 292f;
    private const float LabStatRightGap = 16f; // StatText 오른쪽 끝과 BuyButton 왼쪽 변 사이 여백

    // 스킬 트리: 패널 상단 테두리와 루트 노드 사이 여백(노드 반높이 42 + 여백 62).
    private const float SkillTopPadding = 104f;
    private static readonly Vector2 SkillNodeSize = new Vector2(168f, 84f);

    private static readonly Vector2 Center = new(0.5f, 0.5f);
    private static readonly Vector2 Top = new(0.5f, 1f);
    private static readonly Vector2 TopLeft = new(0f, 1f);
    private static readonly Vector2 TopRight = new(1f, 1f);
    private static readonly Vector2 LeftMiddle = new(0f, 0.5f);
    private static readonly Vector2 RightMiddle = new(1f, 0.5f);

    private static readonly Color CardColor = new Color32(33, 50, 72, 255);
    private static readonly Color ButtonColor = new Color32(45, 81, 112, 255);
    private static readonly Color Accent = new Color32(15, 117, 105, 255);
    private static readonly Color MutedText = new Color32(168, 184, 204, 255);
    private static readonly Color BadgeText = new Color32(47, 205, 150, 255);
    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
    private static readonly Color CategoryFallback = new Color32(120, 140, 165, 255);

    private const float LabTabY = -92f;
    private const float LabTabSpacing = 216f;
    private static readonly Vector2 LabTabSize = new Vector2(204f, 50f);
    private static readonly Vector2 LabMultiplierSize = new Vector2(100f, 50f);
    private static readonly string[] LabTabLabels = { "전체", "드론", "채굴", "행운·희귀", "광산·시간" };
    private static readonly string[] LabMultiplierLabels = { "×1", "×10", "MAX" };

    private static readonly string[] FontNameHints = { "Pretendard", "NotoSansKR", "NotoSansCJKkr", "Noto Sans KR" };

    private static Font s_KoreanFont;
    private static int s_Created;
    private static int s_Warnings;

    [MenuItem("MineMine/Setup Week 4 Skill Lines & Lab v2")]
    public static void SetupWeek4Polish()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(Title, "Play 모드를 끝낸 뒤 다시 실행하세요.", "OK");
            return;
        }

        s_Created = 0;
        s_Warnings = 0;
        try
        {
            RunSetup(SceneManager.GetActiveScene());
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(Title, "구성을 중단했습니다. Console을 확인하세요.\n" + exception.Message, "OK");
        }
    }

    private static void RunSetup(Scene scene)
    {
        GameBootstrap bootstrap = FindInScene<GameBootstrap>(scene);
        if (bootstrap == null)
        {
            EditorUtility.DisplayDialog(Title, "Game 씬을 연 상태에서 실행하세요. (GameBootstrap을 찾지 못했습니다.)", "OK");
            return;
        }

        var bootSo = new SerializedObject(bootstrap);
        bootSo.Update();
        HubView hub = bootSo.FindProperty("_hubView")?.objectReferenceValue as HubView;
        if (hub == null)
        {
            EditorUtility.DisplayDialog(Title,
                "먼저 MineMine → Setup Week 4 Hub v3 (Carousel + Settings)를 실행하세요. (HubView를 찾지 못했습니다.)", "OK");
            return;
        }

        var hubSo = new SerializedObject(hub);
        hubSo.Update();
        RectTransform skillsPanel = (hubSo.FindProperty("_skillsPanel")?.objectReferenceValue as GameObject)?.transform as RectTransform;
        RectTransform labPanel = (hubSo.FindProperty("_labPanel")?.objectReferenceValue as GameObject)?.transform as RectTransform;
        RectTransform encyclopediaPanel = (hubSo.FindProperty("_encyclopediaPanel")?.objectReferenceValue as GameObject)?.transform as RectTransform;
        if (skillsPanel == null || labPanel == null)
        {
            EditorUtility.DisplayDialog(Title,
                "먼저 MineMine → Setup Week 4 Hub v3 (Carousel + Settings)를 실행하세요. (SkillsPanel/LabPanel을 찾지 못했습니다.)", "OK");
            return;
        }

        s_KoreanFont = ResolveKoreanFont();

        FixOverlayTitle(skillsPanel);
        FixOverlayTitle(labPanel);
        FixOverlayTitle(encyclopediaPanel);
        ConfigureSettingsButton(hubSo, hub, skillsPanel, labPanel, encyclopediaPanel);
        ConfigureSkillLines(hubSo, skillsPanel);
        ConfigureLabV2(hubSo, labPanel);

        hubSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(hub);

        ApplyKoreanFontToCanvas(hub);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            EditorUtility.DisplayDialog(Title, "씬을 저장하지 못했습니다. Game 씬을 확인하세요.", "OK");
            return;
        }

        EditorUtility.DisplayDialog(Title,
            $"스킬 연결선 · 연구소 v2 적용 완료\n새 오브젝트 {s_Created}개 · 폰트 {(s_KoreanFont != null ? s_KoreanFont.name : "-")}\n" +
            $"경고 {s_Warnings}건" + (s_Warnings > 0 ? " (Console 확인)" : ""), "OK");
    }

    // ---- 스킬 트리: 데이터 좌표(_uiPosition)로 노드 배치 + 상단 여백 + 연결선 컨테이너 ----
    private static void ConfigureSkillLines(SerializedObject hubSo, RectTransform skillsPanel)
    {
        SkillNodeSO[] nodes = ReadArray<SkillNodeSO>(hubSo, "_skillNodes");
        Button[] buttons = ReadArray<Button>(hubSo, "_skillNodeButtons");
        Text[] texts = ReadArray<Text>(hubSo, "_skillNodeTexts");
        int count = Mathf.Min(Mathf.Min(nodes.Length, buttons.Length), texts.Length);
        for (int i = 0; i < count; i++)
        {
            if (buttons[i] == null)
            {
                continue;
            }

            // 데이터 좌표는 패널 상단 중앙 기준(0,0)이므로 그만큼 내려 상단 여백을 확보한다.
            Vector2 position = nodes[i] != null ? nodes[i].UiPosition : Vector2.zero;
            SetRect((RectTransform)buttons[i].transform, Top, new Vector2(position.x, position.y - SkillTopPadding), SkillNodeSize);
            if (texts[i] != null)
            {
                SetRect(texts[i].rectTransform, Center, Vector2.zero, SkillNodeSize);
                StyleText(texts[i], 12, TextAnchor.MiddleCenter, false, 8, 12, true);
            }
        }

        // 연결선은 런타임에 HubView가 SO의 선행 관계로 만든다. 여기서는 항상 첫 자식인 빈 컨테이너만 보장한다.
        RectTransform linesRoot = EnsureRect(skillsPanel, "SkillLines", out _);
        linesRoot.anchorMin = Top;
        linesRoot.anchorMax = Top;
        linesRoot.pivot = new Vector2(0.5f, 1f);
        linesRoot.anchoredPosition = Vector2.zero;
        linesRoot.sizeDelta = Vector2.zero;
        linesRoot.SetAsFirstSibling();
        SetReference(hubSo, "_skillLinesRoot", linesRoot);

        // 스킬 오버레이 상단 제목 오른쪽의 남은 스킬 포인트 배지. 값은 Presenter가 SetSkillPoints로 갱신한다.
        Text spBadge = EnsureLeftText(skillsPanel, "SkillPointsBadgeText", 20, new Vector2(200f, -42f), new Vector2(460f, 40f),
            "남은 스킬 포인트: 0 SP");
        spBadge.fontStyle = FontStyle.Bold;
        spBadge.color = BadgeText;
        SetReference(hubSo, "_skillPointsBadgeText", spBadge);
    }

    // 스킬·연구소·도감 오버레이 상단 제목을 좌상단 기준으로 고정한다(Setup 툴과 같은 좌표).
    // pivot Center + x=100이면 폭 400 제목의 왼쪽이 패널 밖(x=-52)으로 잘린다.
    private static void FixOverlayTitle(RectTransform panel)
    {
        if (panel == null)
        {
            return;
        }

        if (panel.Find("TitleText") is RectTransform titleRect)
        {
            SetTopLeftRect(titleRect, new Vector2(100f, -40f), new Vector2(400f, 44f));
        }
    }

    // ⚙ 설정 버튼은 메인 화면 전용: 오버레이 패널보다 앞쪽 sibling으로 옮기고, HubView가 오버레이 열림/닫힘에 따라 숨기고 되돌린다.
    private static void ConfigureSettingsButton(SerializedObject hubSo, HubView hub, RectTransform skillsPanel,
        RectTransform labPanel, RectTransform encyclopediaPanel)
    {
        GameObject rootObject = hubSo.FindProperty("_root")?.objectReferenceValue as GameObject;
        RectTransform hubRoot = rootObject != null ? (RectTransform)rootObject.transform : (RectTransform)hub.transform;
        Transform settingsButton = hubRoot.Find("SettingsButton");
        if (settingsButton == null)
        {
            Warn("⚙ 설정 버튼(SettingsButton)을 찾지 못해 오버레이 열림 시 숨김 연결을 건너뜁니다. 먼저 Setup Week 4 Hub v3를 실행하세요.");
            return;
        }

        SetReference(hubSo, "_settingsButton", settingsButton.GetComponent<Button>());
        Transform parent = settingsButton.parent;
        int earliest = int.MaxValue;
        earliest = EarliestSiblingIndex(earliest, skillsPanel, parent);
        earliest = EarliestSiblingIndex(earliest, labPanel, parent);
        earliest = EarliestSiblingIndex(earliest, encyclopediaPanel, parent);
        if (earliest != int.MaxValue && settingsButton.GetSiblingIndex() > earliest)
        {
            settingsButton.SetSiblingIndex(earliest);
        }
    }

    private static int EarliestSiblingIndex(int earliest, RectTransform panel, Transform parent)
    {
        return panel != null && panel.parent == parent ? Mathf.Min(earliest, panel.GetSiblingIndex()) : earliest;
    }

    // ---- 연구소 v2: 서브 탭 5개 + 구매 배수 3개 + 스크롤 카드 리스트 ----
    private static void ConfigureLabV2(SerializedObject hubSo, RectTransform labPanel)
    {
        RemoveLegacyLabObjects(labPanel);

        var tabButtons = new Button[LabTabLabels.Length];
        var tabBackgrounds = new Image[LabTabLabels.Length];
        for (int i = 0; i < LabTabLabels.Length; i++)
        {
            float x = (i - (LabTabLabels.Length - 1) * 0.5f) * LabTabSpacing;
            Button button = EnsureButton(labPanel, $"LabTab{i}", Top, new Vector2(x, LabTabY), LabTabSize, ButtonColor,
                LabTabLabels[i], 21);
            tabButtons[i] = button;
            tabBackgrounds[i] = button.GetComponent<Image>();
        }

        var multiplierButtons = new Button[LabMultiplierLabels.Length];
        var multiplierBackgrounds = new Image[LabMultiplierLabels.Length];
        for (int i = 0; i < LabMultiplierLabels.Length; i++)
        {
            // 오른쪽 끝(MAX)에서 왼쪽으로 ×1, ×10, MAX 순서. 배열 인덱스는 0=×1, 1=×10, 2=MAX.
            float x = -70f - (LabMultiplierLabels.Length - 1 - i) * 112f;
            Button button = EnsureButton(labPanel, $"LabMult{i}", TopRight, new Vector2(x, LabTabY), LabMultiplierSize,
                ButtonColor, LabMultiplierLabels[i], 21);
            multiplierButtons[i] = button;
            multiplierBackgrounds[i] = button.GetComponent<Image>();
        }

        RectTransform scrollView = EnsureRect(labPanel, "LabScrollView", out _);
        scrollView.anchorMin = Vector2.zero;
        scrollView.anchorMax = Vector2.one;
        scrollView.pivot = Center;
        scrollView.offsetMin = new Vector2(48f, 28f);
        scrollView.offsetMax = new Vector2(-48f, -152f);
        Image scrollImage = EnsureImage(scrollView, Clear, true);
        scrollImage.color = Clear;
        scrollImage.raycastTarget = true;
        GetOrAdd<RectMask2D>(scrollView.gameObject);
        ScrollRect scroll = GetOrAdd<ScrollRect>(scrollView.gameObject);
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36f;
        scroll.viewport = scrollView;

        RectTransform content = EnsureRect(scrollView, "LabScrollContent", out _);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 0f);
        VerticalLayoutGroup layout = GetOrAdd<VerticalLayoutGroup>(content.gameObject);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = 14f;
        layout.padding = new RectOffset(4, 4, 4, 4);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = GetOrAdd<ContentSizeFitter>(content.gameObject);
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;

        Text emptyText = EnsureText(scrollView, "LabEmptyText", 22, Center, Vector2.zero, new Vector2(600f, 60f),
            "표시할 시설이 없습니다", TextAnchor.MiddleCenter);
        emptyText.color = MutedText;
        emptyText.gameObject.SetActive(false);

        var cards = new LabCardView[LabCardCount];
        for (int i = 0; i < LabCardCount; i++)
        {
            cards[i] = EnsureLabCard(content, i);
        }

        SetArray(hubSo, "_labTabButtons", tabButtons);
        SetArray(hubSo, "_labTabBackgrounds", tabBackgrounds);
        SetArray(hubSo, "_labMultiplierButtons", multiplierButtons);
        SetArray(hubSo, "_labMultiplierBackgrounds", multiplierBackgrounds);
        SetArray(hubSo, "_labCards", cards);
        SetReference(hubSo, "_labScrollRect", scroll);
        SetReference(hubSo, "_labEmptyText", emptyText);
    }

    // MM-17까지 쓰던 드론 단독 헤더·텍스트 행은 카드 리스트가 대신하므로 걷어낸다.
    private static void RemoveLegacyLabObjects(RectTransform labPanel)
    {
        for (int i = labPanel.childCount - 1; i >= 0; i--)
        {
            Transform child = labPanel.GetChild(i);
            string name = child.name;
            bool isLegacy = name == "DroneLevelText" || name == "DroneStatsText" || name == "DroneUpgradeButton" ||
                            name == "DroneButtonText" ||
                            name.StartsWith("LabText", StringComparison.Ordinal) ||
                            name.StartsWith("LabButton", StringComparison.Ordinal);
            if (isLegacy)
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }
    }

    private static LabCardView EnsureLabCard(RectTransform content, int index)
    {
        RectTransform card = EnsureRect(content, $"LabCard{index}", out _);
        card.anchorMin = new Vector2(0f, 1f);
        card.anchorMax = new Vector2(0f, 1f);
        card.pivot = Center;
        card.sizeDelta = new Vector2(1600f, LabCardHeight);
        Image background = EnsureImage(card, CardColor, true);
        background.color = CardColor;
        background.raycastTarget = true;
        LayoutElement element = GetOrAdd<LayoutElement>(card.gameObject);
        element.preferredHeight = LabCardHeight;
        element.minHeight = LabCardHeight;
        element.flexibleWidth = 1f;

        RectTransform iconRect = EnsureRect(card, "Icon", out _);
        SetRect(iconRect, LeftMiddle, new Vector2(72f, 0f), new Vector2(78f, 78f));
        Image icon = EnsureImage(iconRect, CategoryFallback, false);
        icon.color = CategoryFallback;
        icon.raycastTarget = false;

        Text nameText = EnsureLeftText(card, "NameText", 25, new Vector2(134f, -16f), new Vector2(900f, 36f), "시설 이름");
        nameText.fontStyle = FontStyle.Bold;
        Text statText = EnsureLeftText(card, "StatText", 19, new Vector2(134f, -58f), new Vector2(1120f, 36f), "현재 → 다음");
        statText.color = MutedText;
        // 고정 폭 1120이면 4:3에서 BuyButton과 113px 겹쳤다. 좌우로 늘어나게 하고 오른쪽 여백을
        // BuyButton 왼쪽 변(카드 오른쪽에서 176 + 292/2 = 322px) 기준으로 잡아 4:3·3:2·16:9·20:9 어디서도 겹치지 않게 한다.
        RectTransform statRect = statText.rectTransform;
        statRect.anchorMin = Vector2.zero;
        statRect.anchorMax = Vector2.one;
        statRect.pivot = Center;
        statRect.offsetMin = new Vector2(134f, LabCardHeight - 58f - 36f);
        statRect.offsetMax = new Vector2(-(LabBuyButtonRightOffset + LabBuyButtonWidth * 0.5f + LabStatRightGap), -58f);

        Button buyButton = EnsureButton(card, "BuyButton", RightMiddle, new Vector2(-LabBuyButtonRightOffset, 0f),
            new Vector2(LabBuyButtonWidth, 68f), Accent, "강화: 0G", 20);
        Text buyLabel = buyButton.GetComponentInChildren<Text>(true);

        LabCardView view = GetOrAdd<LabCardView>(card.gameObject);
        var so = new SerializedObject(view);
        so.Update();
        SetReference(so, "_background", background);
        SetReference(so, "_icon", icon);
        SetReference(so, "_nameText", nameText);
        SetReference(so, "_statText", statText);
        SetReference(so, "_buyButton", buyButton);
        SetReference(so, "_buyLabel", buyLabel);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);

        card.gameObject.SetActive(false);
        return view;
    }

    // ---- 한글 폰트: Assets/_Project/Fonts/의 OFL 폰트 자동 감지, 없으면 LegacyRuntime.ttf + 경고 ----
    private static Font ResolveKoreanFont()
    {
        if (AssetDatabase.IsValidFolder(FontFolder))
        {
            string[] guids = AssetDatabase.FindAssets("t:Font", new[] { FontFolder });
            Font anyFont = null;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
                if (font == null)
                {
                    continue;
                }

                string fileName = System.IO.Path.GetFileNameWithoutExtension(path);
                for (int i = 0; i < FontNameHints.Length; i++)
                {
                    if (fileName.IndexOf(FontNameHints[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return font;
                    }
                }

                anyFont ??= font;
            }

            if (anyFont != null)
            {
                return anyFont;
            }
        }

        Warn($"한글 폰트를 {FontFolder}/에서 찾지 못해 LegacyRuntime.ttf로 대체합니다. " +
             "Pretendard 또는 Noto Sans KR(OFL, .ttf/.otf)을 넣고 다시 실행하면 모든 UI Text에 자동 연결됩니다.");
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static void ApplyKoreanFontToCanvas(HubView hub)
    {
        if (s_KoreanFont == null)
        {
            return;
        }

        Canvas canvas = hub.GetComponentInParent<Canvas>(true);
        if (canvas == null)
        {
            return;
        }

        foreach (Text text in canvas.GetComponentsInChildren<Text>(true))
        {
            if (text.font != s_KoreanFont)
            {
                text.font = s_KoreanFont;
                EditorUtility.SetDirty(text);
            }
        }
    }

    // ---- 공통 헬퍼 ----
    private static RectTransform EnsureRect(Transform parent, string name, out bool created)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            created = false;
            return (RectTransform)existing;
        }

        created = true;
        s_Created++;
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = Center;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
    }

    // 좌상단 기준 텍스트: 앵커·피벗 모두 좌상단이라 anchoredPosition이 곧 왼쪽 위 여백이다.
    private static void SetTopLeftRect(RectTransform rect, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        rect.anchorMin = TopLeft;
        rect.anchorMax = TopLeft;
        rect.pivot = TopLeft;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
    }

    // 왼쪽 정렬 긴 문장용: 앵커·피벗 모두 좌상단이라 anchoredPosition이 곧 왼쪽 위 여백이다.
    private static Text EnsureLeftText(Transform parent, string name, int fontSize, Vector2 position, Vector2 size,
        string label)
    {
        RectTransform rect = EnsureRect(parent, name, out _);
        rect.anchorMin = TopLeft;
        rect.anchorMax = TopLeft;
        rect.pivot = TopLeft;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        if (!rect.TryGetComponent(out Text text))
        {
            text = rect.gameObject.AddComponent<Text>();
        }

        StyleText(text, fontSize, TextAnchor.MiddleLeft);
        text.text = label;
        return text;
    }

    private static Image EnsureImage(RectTransform rect, Color color, bool raycastTarget)
    {
        if (!rect.TryGetComponent(out Image image))
        {
            image = rect.gameObject.AddComponent<Image>();
            image.color = color;
        }

        image.raycastTarget = raycastTarget;
        return image;
    }

    private static Button EnsureButton(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
        Color color, string label, int fontSize)
    {
        RectTransform rect = EnsureRect(parent, name, out _);
        SetRect(rect, anchor, position, size);
        Image image = EnsureImage(rect, color, true);
        image.color = color;
        Button button = GetOrAdd<Button>(rect.gameObject);
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.disabledColor = new Color(0.57f, 0.62f, 0.68f, 0.75f);
        button.colors = colors;

        Text text = EnsureText(rect, "Label", fontSize, Center, Vector2.zero, size, label);
        StyleText(text, fontSize, TextAnchor.MiddleCenter);
        return button;
    }

    private static Text EnsureText(Transform parent, string name, int fontSize, Vector2 anchor, Vector2 position,
        Vector2 size, string label, TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        RectTransform rect = EnsureRect(parent, name, out _);
        SetRect(rect, anchor, position, size);
        if (!rect.TryGetComponent(out Text text))
        {
            text = rect.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
        }

        StyleText(text, fontSize, alignment);
        text.text = label;
        return text;
    }

    private static void StyleText(Text text, int fontSize, TextAnchor alignment, bool bold = false, int minSize = 8,
        int maxSize = 12, bool bestFit = false)
    {
        if (text == null)
        {
            return;
        }

        text.font = s_KoreanFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        text.resizeTextForBestFit = bestFit;
        if (bestFit)
        {
            text.resizeTextMinSize = minSize;
            text.resizeTextMaxSize = maxSize;
        }

        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        return target.TryGetComponent(out T component) ? component : target.AddComponent<T>();
    }

    private static T[] ReadArray<T>(SerializedObject so, string field) where T : Object
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null || !property.isArray)
        {
            Warn($"{so.targetObject.name}의 {field} 배열을 찾지 못했습니다.");
            return Array.Empty<T>();
        }

        var values = new T[property.arraySize];
        for (int i = 0; i < property.arraySize; i++)
        {
            values[i] = property.GetArrayElementAtIndex(i).objectReferenceValue as T;
        }

        return values;
    }

    private static void SetReference(SerializedObject so, string field, Object value)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Warn($"{so.targetObject.name}에 {field} 필드가 없습니다.");
            return;
        }

        if (value == null)
        {
            Warn($"{so.targetObject.name}의 {field}에 연결할 오브젝트를 찾지 못했습니다.");
            return;
        }

        property.objectReferenceValue = value;
    }

    private static void SetArray<T>(SerializedObject so, string field, T[] values) where T : Object
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null || !property.isArray)
        {
            Warn($"{so.targetObject.name}의 {field} 배열을 찾지 못했습니다.");
            return;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null)
            {
                return component;
            }
        }

        return null;
    }

    private static void Warn(string message)
    {
        s_Warnings++;
        Debug.LogWarning("[MineMineUiV3Polish] " + message);
    }
}
