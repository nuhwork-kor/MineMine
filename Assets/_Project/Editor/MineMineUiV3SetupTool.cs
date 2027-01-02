using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// MM-17 Hub v3(광산 캐러셀 · 좌하단 3버튼 오버레이 · ⚙ 환경설정 팝업 · 컴팩트 상단 상태 바 ·
/// 드론 흰 사각형 대체)를 Game 씬에 적용하는 에디터 툴.
/// 여러 번 실행해도 이름 기준으로 기존 오브젝트를 찾아 레이아웃과 참조만 다시 맞출 뿐 중복 생성하지 않는다.
/// .meta 파일은 만들거나 고치지 않는다(Unity 에디터가 생성·관리).
/// 전제: Setup Week 2 UI → Setup Week 4 UI (Korean + 5 Tabs) 까지 적용된 Game 씬.
/// </summary>
public static class MineMineUiV3SetupTool
{
    private const string Title = "MineMine Setup Week 4 Hub v3";
    private const string FontFolder = "Assets/_Project/Fonts";
    private const string CursorRingPath = "Assets/_Project/Art/Sprites/Temp/TempCursorRing.png";
    private const int SlideMax = 6;

    private static readonly Vector2 Center = new(0.5f, 0.5f);
    private static readonly Vector2 Top = new(0.5f, 1f);
    private static readonly Vector2 TopLeft = new(0f, 1f);
    private static readonly Vector2 TopRight = new(1f, 1f);
    private static readonly Vector2 LeftMiddle = new(0f, 0.5f);
    private static readonly Vector2 RightMiddle = new(1f, 0.5f);
    private static readonly Vector2 BottomLeft = new(0f, 0f);

    private static readonly Color Surface = new Color32(27, 41, 59, 255);
    private static readonly Color TrackColor = new Color32(10, 16, 26, 255);
    private static readonly Color ButtonColor = new Color32(45, 81, 112, 255);
    private static readonly Color Accent = new Color32(15, 117, 105, 255);
    private static readonly Color XpFill = new Color32(47, 205, 150, 255);
    private static readonly Color Danger = new Color32(150, 55, 55, 255);
    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
    private static readonly Color Dim = new Color(0f, 0f, 0f, 0.72f);
    private static readonly Color DimStrong = new Color(0f, 0f, 0f, 0.78f);

    private static readonly string[] FontNameHints = { "Pretendard", "NotoSansKR", "NotoSansCJKkr", "Noto Sans KR" };

    private static Font s_KoreanFont;
    private static int s_Created;
    private static int s_Warnings;

    [MenuItem("MineMine/Setup Week 4 Hub v3 (Carousel + Settings)")]
    public static void SetupWeek4HubV3()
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
        EncyclopediaView encyclopedia = bootSo.FindProperty("_encyclopediaView")?.objectReferenceValue as EncyclopediaView;
        if (hub == null || encyclopedia == null)
        {
            EditorUtility.DisplayDialog(Title,
                "먼저 MineMine → Setup Week 2 UI와 Setup Week 4 UI (Korean + 5 Tabs)를 실행하세요.", "OK");
            return;
        }

        var hubSo = new SerializedObject(hub);
        hubSo.Update();
        GameObject rootObject = hubSo.FindProperty("_root")?.objectReferenceValue as GameObject;
        RectTransform hubRoot = rootObject != null ? (RectTransform)rootObject.transform : (RectTransform)hub.transform;

        EnsureFolder(FontFolder);
        s_KoreanFont = ResolveKoreanFont();

        RectTransform statusBar = EnsureStatusBar(hubRoot);
        SetReference(hubSo, "_statusBar", statusBar.gameObject);
        MigrateHeader(hubRoot, statusBar);
        ConfigureStatusBar(hubSo, statusBar);
        CleanupLegacyHubObjects(hubRoot);
        ConfigureCarousel(hubSo, hubRoot);
        ConfigureBottomButtons(hubSo, hubRoot);
        ConfigureOverlays(hubSo, hubRoot);
        ConfigureSettings(bootSo, hubSo, hubRoot);
        ConfigureDroneFallback(bootSo);

        hubSo.ApplyModifiedPropertiesWithoutUndo();
        bootSo.ApplyModifiedPropertiesWithoutUndo();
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
            $"Hub v3 적용 완료\n새 오브젝트 {s_Created}개 · 폰트 {(s_KoreanFont != null ? s_KoreanFont.name : "-")}\n" +
            $"경고 {s_Warnings}건" + (s_Warnings > 0 ? " (Console 확인)" : ""), "OK");
    }

    // ---- 좌상단 컴팩트 상태 바: 골드 · 레벨/XP 바 · 스킬 포인트 ----
    private static RectTransform EnsureStatusBar(RectTransform hubRoot)
    {
        RectTransform bar = EnsureRect(hubRoot, "StatusBar", out _);
        bar.anchorMin = bar.anchorMax = TopLeft;
        bar.pivot = TopLeft;
        bar.anchoredPosition = new Vector2(16f, -16f);
        bar.sizeDelta = new Vector2(860f, 60f);
        Image image = EnsureImage(bar, Surface, false);
        image.color = Surface;
        return bar;
    }

    private static void MigrateHeader(RectTransform hubRoot, RectTransform statusBar)
    {
        Transform oldHeader = hubRoot.Find("Header");
        string[] keep = { "GoldText", "PlayerLevelText", "SkillPointsText", "XpTrack" };
        foreach (string name in keep)
        {
            if (statusBar.Find(name) != null)
            {
                continue;
            }

            Transform found = oldHeader != null ? FindDeep(oldHeader, name) : null;
            found ??= FindDeep(hubRoot, name, statusBar);
            if (found != null)
            {
                found.SetParent(statusBar, false);
            }
        }

        if (oldHeader != null)
        {
            // 예전 상단 바의 사운드/터치 오프셋/광산/입장 버튼은 환경설정 팝업과 캐러셀로 대체된다.
            Object.DestroyImmediate(oldHeader.gameObject);
        }
    }

    private static void ConfigureStatusBar(SerializedObject hubSo, RectTransform statusBar)
    {
        Text gold = EnsureText(statusBar, "GoldText", 24, LeftMiddle, new Vector2(115f, 0f), new Vector2(200f, 48f),
            "골드 0", TextAnchor.MiddleLeft);
        Text level = EnsureText(statusBar, "PlayerLevelText", 20, LeftMiddle, new Vector2(270f, 0f), new Vector2(110f, 48f),
            "레벨 1", TextAnchor.MiddleLeft);
        Text skillPoints = EnsureText(statusBar, "SkillPointsText", 20, LeftMiddle, new Vector2(730f, 0f), new Vector2(220f, 48f),
            "스킬 포인트 0", TextAnchor.MiddleLeft);

        RectTransform xpTrack = EnsureRect(statusBar, "XpTrack", out _);
        SetRect(xpTrack, LeftMiddle, new Vector2(460f, 0f), new Vector2(240f, 24f));
        Image trackImage = EnsureImage(xpTrack, TrackColor, false);
        trackImage.color = TrackColor;

        RectTransform xpBarRect = EnsureRect(xpTrack, "XpBar", out _);
        StretchInParent(xpBarRect);
        Image xpBarFill = EnsureImage(xpBarRect, XpFill, false);
        xpBarFill.color = XpFill;
        // uGUI는 스프라이트가 없으면 Filled 설정과 무관하게 사각형 전체를 그린다. 왼쪽 고정 Filled로 채운다.
        xpBarFill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        xpBarFill.type = Image.Type.Filled;
        xpBarFill.fillMethod = Image.FillMethod.Horizontal;
        xpBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        xpBarFill.fillAmount = 0f;

        Text xpText = EnsureText(xpTrack, "XpText", 15, Center, Vector2.zero, new Vector2(240f, 24f), "경험치 0/0");

        SetReference(hubSo, "_goldText", gold);
        SetReference(hubSo, "_playerLevelText", level);
        SetReference(hubSo, "_xpText", xpText);
        SetReference(hubSo, "_xpBarFill", xpBarFill);
        SetReference(hubSo, "_skillPointsText", skillPoints);
    }

    // ---- 예전 5탭·광산 카드·드론 단독 패널 정리와 드론 요소의 연구소 이동 ----
    private static void CleanupLegacyHubObjects(RectTransform hubRoot)
    {
        RectTransform labPanel = hubRoot.Find("LabPanel") as RectTransform;
        if (labPanel == null)
        {
            labPanel = EnsureRect(hubRoot, "LabPanel", out _);
        }

        Transform crewPanel = hubRoot.Find("CrewPanel");
        string[] droneNames = { "DroneLevelText", "DroneStatsText", "DroneUpgradeButton" };
        foreach (string name in droneNames)
        {
            if (labPanel.Find(name) != null)
            {
                continue;
            }

            Transform found = crewPanel != null ? FindDeep(crewPanel, name) : null;
            found ??= FindDeep(hubRoot, name, labPanel);
            if (found != null)
            {
                found.SetParent(labPanel, false);
            }
        }

        string[] legacy = { "CrewPanel", "CrewTabButton", "ZonesPanel", "ZonesTabButton", "SkillsTabButton", "LabTabButton", "EncyclopediaTabButton" };
        foreach (string name in legacy)
        {
            Transform child = hubRoot.Find(name);
            if (child != null)
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }
    }

    // ---- 중앙 가로 캐러셀 + ◀ ▶ + 광산 이름/입장 버튼 ----
    private static void ConfigureCarousel(SerializedObject hubSo, RectTransform hubRoot)
    {
        RectTransform viewport = EnsureRect(hubRoot, "CarouselViewport", out _);
        SetRect(viewport, Center, new Vector2(0f, 70f), new Vector2(1180f, 440f));
        Image viewportImage = EnsureImage(viewport, Clear, true);
        viewportImage.color = Clear;
        GetOrAdd<RectMask2D>(viewport.gameObject);

        RectTransform track = EnsureRect(viewport, "CarouselTrack", out _);
        SetRect(track, Center, Vector2.zero, new Vector2(0f, 0f));

        var backgrounds = new Image[SlideMax];
        var icons = new Image[SlideMax];
        for (int i = 0; i < SlideMax; i++)
        {
            RectTransform slide = EnsureRect(track, $"Slide{i}", out _);
            SetRect(slide, Center, Vector2.zero, new Vector2(420f, 420f));
            Image background = EnsureImage(slide, Surface, false);
            background.color = Surface;
            backgrounds[i] = background;

            RectTransform iconRect = EnsureRect(slide, "Icon", out _);
            SetRect(iconRect, Center, Vector2.zero, new Vector2(320f, 320f));
            Image icon = EnsureImage(iconRect, Color.white, false);
            icon.color = Color.white;
            icon.preserveAspect = true;
            icons[i] = icon;
            slide.gameObject.SetActive(true);
        }

        Button prev = EnsureButton(hubRoot, "CarouselPrevButton", Center, new Vector2(-665f, 70f), new Vector2(72f, 96f),
            ButtonColor, "◀", 34);
        Button next = EnsureButton(hubRoot, "CarouselNextButton", Center, new Vector2(665f, 70f), new Vector2(72f, 96f),
            ButtonColor, "▶", 34);
        Text zoneName = EnsureText(hubRoot, "ZoneNameText", 36, Center, new Vector2(0f, -186f), new Vector2(900f, 60f),
            "광산 이름");
        zoneName.fontStyle = FontStyle.Bold;
        Button zoneAction = EnsureButton(hubRoot, "ZoneActionButton", Center, new Vector2(0f, -262f), new Vector2(360f, 68f),
            Accent, "입장", 26);
        Text zoneActionText = zoneAction.GetComponentInChildren<Text>(true);

        SetReference(hubSo, "_carouselViewport", viewport);
        SetReference(hubSo, "_carouselTrack", track);
        SetArray(hubSo, "_slideBackgrounds", backgrounds);
        SetArray(hubSo, "_slideIcons", icons);
        SetReference(hubSo, "_fallbackIconSprite", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"));
        SetReference(hubSo, "_prevButton", prev);
        SetReference(hubSo, "_nextButton", next);
        SetReference(hubSo, "_zoneActionButton", zoneAction);
        SetReference(hubSo, "_zoneActionText", zoneActionText);
        SetReference(hubSo, "_zoneNameText", zoneName);
        SetFloat(hubSo, "_slideSpacing", 700f);
        SetFloat(hubSo, "_snapSmoothTime", 0.14f);
        SetFloat(hubSo, "_swipeThreshold", 0.18f);
    }

    // ---- 좌하단 3버튼: 스킬 · 연구소 · 도감 ----
    private static void ConfigureBottomButtons(SerializedObject hubSo, RectTransform hubRoot)
    {
        Button skills = EnsureButton(hubRoot, "SkillsButton", BottomLeft, new Vector2(110f, 64f), new Vector2(176f, 60f),
            ButtonColor, "스킬", 22);
        Button lab = EnsureButton(hubRoot, "LabButton", BottomLeft, new Vector2(298f, 64f), new Vector2(176f, 60f),
            ButtonColor, "연구소", 22);
        Button encyclopedia = EnsureButton(hubRoot, "EncyclopediaButton", BottomLeft, new Vector2(486f, 64f),
            new Vector2(176f, 60f), ButtonColor, "도감", 22);

        SetReference(hubSo, "_skillsButton", skills);
        SetReference(hubSo, "_labButton", lab);
        SetReference(hubSo, "_encyclopediaButton", encyclopedia);
    }

    // ---- 오버레이 3개(기존 패널 재사용): 닫기 버튼과 제목을 붙이고 전체 화면에 가깝게 펼친다 ----
    private static void ConfigureOverlays(SerializedObject hubSo, RectTransform hubRoot)
    {
        RectTransform skillsPanel = EnsureOverlayPanel(hubRoot, "SkillsPanel", "스킬", out Button skillsClose);
        RectTransform labPanel = EnsureOverlayPanel(hubRoot, "LabPanel", "연구소", out Button labClose);
        RectTransform encyclopediaPanel = EnsureOverlayPanel(hubRoot, "EncyclopediaPanel", "도감", out Button encyclopediaClose);

        SetReference(hubSo, "_skillsPanel", skillsPanel.gameObject);
        SetReference(hubSo, "_labPanel", labPanel.gameObject);
        SetReference(hubSo, "_encyclopediaPanel", encyclopediaPanel.gameObject);
        SetReference(hubSo, "_skillsCloseButton", skillsClose);
        SetReference(hubSo, "_labCloseButton", labClose);
        SetReference(hubSo, "_encyclopediaCloseButton", encyclopediaClose);

        ConfigureSkillsOverlay(hubSo, skillsPanel);
        ConfigureLabOverlay(hubSo, labPanel);

        skillsPanel.SetAsLastSibling();
        labPanel.SetAsLastSibling();
        encyclopediaPanel.SetAsLastSibling();
    }

    private static RectTransform EnsureOverlayPanel(RectTransform hubRoot, string name, string title, out Button closeButton)
    {
        RectTransform panel = EnsureRect(hubRoot, name, out _);
        Stretch(panel, 48f, 96f, 48f, 40f);
        Image image = EnsureImage(panel, Surface, true);
        image.color = Surface;
        image.raycastTarget = true;

        // 앵커·피벗을 좌상단으로 맞춘다. pivot Center에 +y로 두면 제목 왼쪽이 화면 밖(x=-52)으로 잘린다.
        Text titleText = EnsureText(panel, "TitleText", 26, TopLeft, new Vector2(100f, -40f), new Vector2(400f, 44f),
            title, TextAnchor.MiddleLeft);
        SetTopLeftRect(titleText.rectTransform, new Vector2(100f, -40f), new Vector2(400f, 44f));
        titleText.fontStyle = FontStyle.Bold;

        closeButton = EnsureButton(panel, "CloseButton", TopRight, new Vector2(-70f, 40f), new Vector2(120f, 48f),
            ButtonColor, "닫기", 20);
        panel.gameObject.SetActive(false);
        return panel;
    }

    private static void ConfigureSkillsOverlay(SerializedObject hubSo, RectTransform panel)
    {
        SkillNodeSO[] nodes = ReadArray<SkillNodeSO>(hubSo, "_skillNodes");
        Button[] buttons = ReadArray<Button>(hubSo, "_skillNodeButtons");
        Text[] texts = ReadArray<Text>(hubSo, "_skillNodeTexts");
        int count = Mathf.Min(buttons.Length, texts.Length);
        for (int i = 0; i < count; i++)
        {
            if (buttons[i] == null)
            {
                continue;
            }

            RectTransform buttonRect = (RectTransform)buttons[i].transform;
            Vector2 position = i < nodes.Length && nodes[i] != null ? nodes[i].UiPosition : buttonRect.anchoredPosition;
            // 패널 상단(화면 위 96px) 테두리에 루트 노드가 닿지 않도록 아래로 내린다(MM-18: 상단 여백 62px).
            SetRect(buttonRect, Top, new Vector2(position.x, position.y - 104f), new Vector2(168f, 84f));
            if (texts[i] != null)
            {
                SetRect(texts[i].rectTransform, Center, Vector2.zero, new Vector2(168f, 84f));
                StyleText(texts[i], 12, TextAnchor.MiddleCenter, false, 8, 12, true);
            }
        }
    }

    private static void ConfigureLabOverlay(SerializedObject hubSo, RectTransform panel)
    {
        Text droneLevel = FindDeep(panel, "DroneLevelText")?.GetComponent<Text>();
        Text droneStats = FindDeep(panel, "DroneStatsText")?.GetComponent<Text>();
        Button droneButton = FindDeep(panel, "DroneUpgradeButton")?.GetComponent<Button>();
        Text droneButtonText = FindDeep(panel, "DroneButtonText")?.GetComponent<Text>();

        if (droneLevel != null)
        {
            SetRect(droneLevel.rectTransform, Top, new Vector2(0f, -76f), new Vector2(900f, 48f));
            StyleText(droneLevel, 28, TextAnchor.MiddleCenter, true);
        }

        if (droneStats != null)
        {
            SetRect(droneStats.rectTransform, Top, new Vector2(0f, -122f), new Vector2(1300f, 40f));
            StyleText(droneStats, 20, TextAnchor.MiddleCenter);
        }

        if (droneButton != null)
        {
            SetRect((RectTransform)droneButton.transform, Top, new Vector2(0f, -174f), new Vector2(320f, 56f));
            if (droneButtonText != null)
            {
                SetRect(droneButtonText.rectTransform, Center, Vector2.zero, new Vector2(304f, 52f));
                StyleText(droneButtonText, 22, TextAnchor.MiddleCenter);
            }
        }

        Button[] buttons = ReadArray<Button>(hubSo, "_labButtons");
        Text[] texts = ReadArray<Text>(hubSo, "_labTexts");
        int count = Mathf.Min(buttons.Length, texts.Length);
        for (int i = 0; i < count; i++)
        {
            if (buttons[i] == null)
            {
                continue;
            }

            RectTransform buttonRect = (RectTransform)buttons[i].transform;
            SetRect(buttonRect, Top, new Vector2(0f, -252f - i * 102f), new Vector2(980f, 88f));
            if (texts[i] != null)
            {
                SetRect(texts[i].rectTransform, Center, Vector2.zero, new Vector2(960f, 84f));
                StyleText(texts[i], 19, TextAnchor.MiddleCenter);
            }
        }

        if (droneLevel != null)
        {
            SetReference(hubSo, "_droneLevelText", droneLevel);
        }

        if (droneStats != null)
        {
            SetReference(hubSo, "_droneStatsText", droneStats);
        }

        if (droneButton != null)
        {
            SetReference(hubSo, "_droneUpgradeButton", droneButton);
        }

        if (droneButtonText != null)
        {
            SetReference(hubSo, "_droneButtonText", droneButtonText);
        }
    }

    // ---- ⚙ 환경설정 버튼과 팝업(토글·슬라이더·2단계 초기화 확인) ----
    private static void ConfigureSettings(SerializedObject bootSo, SerializedObject hubSo, RectTransform hubRoot)
    {
        Button settingsButton = EnsureButton(hubRoot, "SettingsButton", TopRight, new Vector2(-110f, -46f),
            new Vector2(150f, 52f), ButtonColor, "⚙ 설정", 22);
        SetReference(hubSo, "_settingsButton", settingsButton);

        RectTransform popup = EnsureRect(hubRoot, "SettingsPopup", out _);
        Stretch(popup, 0f, 0f, 0f, 0f);
        Image popupDim = EnsureImage(popup, Dim, true);
        popupDim.color = Dim;
        popupDim.raycastTarget = true;

        RectTransform panel = EnsureRect(popup, "Panel", out _);
        SetRect(panel, Center, Vector2.zero, new Vector2(920f, 820f));
        Image panelImage = EnsureImage(panel, Surface, true);
        panelImage.color = Surface;
        panelImage.raycastTarget = true;

        Text title = EnsureText(panel, "TitleText", 30, Top, new Vector2(0f, -44f), new Vector2(600f, 50f), "환경설정");
        title.fontStyle = FontStyle.Bold;
        Button closeButton = EnsureButton(panel, "CloseButton", TopRight, new Vector2(-80f, -44f), new Vector2(120f, 48f),
            ButtonColor, "닫기", 20);

        EnsureRowLabel(panel, "TouchOffsetRowLabel", "Y축 터치 오프셋", 280f);
        Button touchButton = EnsureRowToggle(panel, "TouchOffsetButton", 280f, out Text touchValue);
        EnsureRowLabel(panel, "SoundRowLabel", "전체 사운드", 200f);
        Button soundButton = EnsureRowToggle(panel, "SoundButton", 200f, out Text soundValue);

        EnsureRowLabel(panel, "SfxRowLabel", "효과음 볼륨", 120f);
        Slider sfxSlider = EnsureSlider(panel, "SfxSlider", new Vector2(-280f, 120f), new Vector2(250f, 26f));
        Text sfxValue = EnsureText(panel, "SfxValueText", 20, RightMiddle, new Vector2(-70f, 120f), new Vector2(110f, 44f), "100%");

        EnsureRowLabel(panel, "BgmRowLabel", "배경음 볼륨", 40f);
        Slider bgmSlider = EnsureSlider(panel, "BgmSlider", new Vector2(-280f, 40f), new Vector2(250f, 26f));
        Text bgmValue = EnsureText(panel, "BgmValueText", 20, RightMiddle, new Vector2(-70f, 40f), new Vector2(110f, 44f), "70%");

        EnsureRowLabel(panel, "ScreenShakeRowLabel", "화면 흔들림", -40f);
        Button shakeButton = EnsureRowToggle(panel, "ScreenShakeButton", -40f, out Text shakeValue);
        EnsureRowLabel(panel, "HapticsRowLabel", "진동/햅틱", -120f);
        Button hapticsButton = EnsureRowToggle(panel, "HapticsButton", -120f, out Text hapticsValue);

        Button resetButton = EnsureButton(panel, "ResetButton", Center, new Vector2(0f, -250f), new Vector2(360f, 66f),
            Danger, "세이브 초기화", 24);

        RectTransform confirmPopup = EnsureRect(popup, "ConfirmPopup", out _);
        Stretch(confirmPopup, 0f, 0f, 0f, 0f);
        Image confirmDim = EnsureImage(confirmPopup, DimStrong, true);
        confirmDim.color = DimStrong;
        confirmDim.raycastTarget = true;

        RectTransform confirmPanel = EnsureRect(confirmPopup, "ConfirmPanel", out _);
        SetRect(confirmPanel, Center, Vector2.zero, new Vector2(700f, 360f));
        Image confirmPanelImage = EnsureImage(confirmPanel, Surface, true);
        confirmPanelImage.color = Surface;
        confirmPanelImage.raycastTarget = true;

        EnsureText(confirmPanel, "ConfirmText", 24, Center, new Vector2(0f, 70f), new Vector2(620f, 150f),
            "정말 세이브를 초기화할까요?\n모든 골드·레벨·강화 기록이 사라지고 되돌릴 수 없습니다.");
        Button cancelButton = EnsureButton(confirmPanel, "ConfirmCancelButton", Center, new Vector2(-170f, -100f),
            new Vector2(260f, 64f), ButtonColor, "취소", 22);
        Button confirmButton = EnsureButton(confirmPanel, "ConfirmResetButton", Center, new Vector2(170f, -100f),
            new Vector2(260f, 64f), Danger, "정말 초기화", 22);
        confirmPopup.gameObject.SetActive(false);

        SettingsView settingsView = GetOrAdd<SettingsView>(popup.gameObject);
        var viewSo = new SerializedObject(settingsView);
        viewSo.Update();
        SetReference(viewSo, "_root", popup.gameObject);
        SetReference(viewSo, "_openButton", settingsButton);
        SetReference(viewSo, "_closeButton", closeButton);
        SetReference(viewSo, "_touchOffsetButton", touchButton);
        SetReference(viewSo, "_touchOffsetLabel", touchValue);
        SetReference(viewSo, "_soundButton", soundButton);
        SetReference(viewSo, "_soundLabel", soundValue);
        SetReference(viewSo, "_screenShakeButton", shakeButton);
        SetReference(viewSo, "_screenShakeLabel", shakeValue);
        SetReference(viewSo, "_hapticsButton", hapticsButton);
        SetReference(viewSo, "_hapticsLabel", hapticsValue);
        SetReference(viewSo, "_sfxSlider", sfxSlider);
        SetReference(viewSo, "_sfxValueText", sfxValue);
        SetReference(viewSo, "_bgmSlider", bgmSlider);
        SetReference(viewSo, "_bgmValueText", bgmValue);
        SetReference(viewSo, "_resetButton", resetButton);
        SetReference(viewSo, "_confirmRoot", confirmPopup.gameObject);
        SetReference(viewSo, "_confirmCancelButton", cancelButton);
        SetReference(viewSo, "_confirmResetButton", confirmButton);
        viewSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settingsView);

        SetReference(bootSo, "_settingsView", settingsView);
        // SettingsPopup은 씬에서 활성 상태로 둔다. 비활성이면 SettingsView.Awake가 돌지 않아 ⚙ 열기 버튼이 연결되지 않는다.
        // 첫 표시는 SettingsView.Awake의 SetOpen(false)가 닫아 준다.
        popup.gameObject.SetActive(true);
        popup.SetAsLastSibling();
        // ⚙ 설정 버튼은 오버레이 패널보다 뒤(먼저 그려지는 sibling)에 두어 패널이 열리면 가려지게 한다.
        PlaceBeforeOverlayPanels(hubRoot, settingsButton.transform);
    }

    private static void PlaceBeforeOverlayPanels(RectTransform hubRoot, Transform control)
    {
        int earliest = int.MaxValue;
        string[] overlayNames = { "SkillsPanel", "LabPanel", "EncyclopediaPanel" };
        for (int i = 0; i < overlayNames.Length; i++)
        {
            Transform panel = hubRoot.Find(overlayNames[i]);
            if (panel != null && panel.GetSiblingIndex() < earliest)
            {
                earliest = panel.GetSiblingIndex();
            }
        }

        if (earliest != int.MaxValue && control.GetSiblingIndex() > earliest)
        {
            control.SetSiblingIndex(earliest);
        }
    }

    private static Text EnsureRowLabel(Transform panel, string name, string label, float y)
    {
        Text text = EnsureText(panel, name, 22, LeftMiddle, new Vector2(230f, y), new Vector2(420f, 48f), label,
            TextAnchor.MiddleLeft);
        text.color = Color.white;
        return text;
    }

    private static Button EnsureRowToggle(Transform panel, string name, float y, out Text valueText)
    {
        Button button = EnsureButton(panel, name, RightMiddle, new Vector2(-170f, y), new Vector2(240f, 52f),
            ButtonColor, "ON", 22);
        valueText = button.GetComponentInChildren<Text>(true);
        return button;
    }

    private static Slider EnsureSlider(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform root = EnsureRect(parent, name, out _);
        SetRect(root, RightMiddle, position, size);
        Image track = EnsureImage(root, TrackColor, true);
        track.color = TrackColor;
        Slider slider = GetOrAdd<Slider>(root.gameObject);

        RectTransform fillArea = EnsureRect(root, "Fill Area", out _);
        fillArea.anchorMin = new Vector2(0f, 0f);
        fillArea.anchorMax = new Vector2(1f, 1f);
        fillArea.pivot = Center;
        fillArea.offsetMin = new Vector2(0f, 3f);
        fillArea.offsetMax = new Vector2(0f, -3f);
        RectTransform fill = EnsureRect(fillArea, "Fill", out _);
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(1f, 1f);
        fill.pivot = Center;
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        Image fillImage = EnsureImage(fill, XpFill, false);
        fillImage.color = XpFill;

        RectTransform handleArea = EnsureRect(root, "Handle Slide Area", out _);
        handleArea.anchorMin = new Vector2(0f, 0f);
        handleArea.anchorMax = new Vector2(1f, 1f);
        handleArea.pivot = Center;
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);
        RectTransform handle = EnsureRect(handleArea, "Handle", out _);
        handle.anchorMin = new Vector2(0f, 0f);
        handle.anchorMax = new Vector2(0f, 1f);
        handle.pivot = Center;
        handle.sizeDelta = new Vector2(24f, 0f);
        handle.anchoredPosition = Vector2.zero;
        Image handleImage = EnsureImage(handle, XpFill, true);
        handleImage.color = Color.white;

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = 0.5f;
        return slider;
    }

    // ---- 드론 흰 사각형 원인 수정: 프리팹이 없을 때 쓸 임시 스프라이트를 연결 ----
    private static void ConfigureDroneFallback(SerializedObject bootSo)
    {
        DroneController drone = bootSo.FindProperty("_droneController")?.objectReferenceValue as DroneController;
        if (drone == null)
        {
            Warn("GameBootstrap._droneController가 비어 있어 드론 임시 스프라이트 연결을 건너뜁니다.");
            return;
        }

        var so = new SerializedObject(drone);
        so.Update();
        SerializedProperty spriteProp = so.FindProperty("_fallbackSprite");
        if (spriteProp == null)
        {
            Warn("DroneController._fallbackSprite 필드를 찾지 못했습니다.");
            return;
        }

        if (spriteProp.objectReferenceValue == null)
        {
            Sprite ring = LoadFirstSprite(CursorRingPath);
            if (ring != null)
            {
                spriteProp.objectReferenceValue = ring;
            }
            else
            {
                Warn($"드론 임시 스프라이트를 찾지 못했습니다: {CursorRingPath}");
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(drone);
    }

    private static Sprite LoadFirstSprite(string path)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite sprite)
            {
                return sprite;
            }
        }

        return null;
    }

    // ---- 한글 폰트: Assets/_Project/Fonts/의 아무 ttf/otf, 없으면 LegacyRuntime.ttf + 경고 ----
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

    private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = Top;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void StretchInParent(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = Center;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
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

    private static Transform FindDeep(Transform root, string name, Transform skip = null)
    {
        if (root == null)
        {
            return null;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child == skip)
            {
                continue;
            }

            if (child.name == name)
            {
                return child;
            }

            Transform found = FindDeep(child, name, skip);
            if (found != null)
            {
                return found;
            }
        }

        return null;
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

    private static void SetFloat(SerializedObject so, string field, float value)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Warn($"{so.targetObject.name}에 {field} 필드가 없습니다.");
            return;
        }

        property.floatValue = value;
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

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        int separator = path.LastIndexOf('/');
        string parent = path.Substring(0, separator);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
    }

    private static void Warn(string message)
    {
        s_Warnings++;
        Debug.LogWarning("[MineMineUiV3] " + message);
    }
}
