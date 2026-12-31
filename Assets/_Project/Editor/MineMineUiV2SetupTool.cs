using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// MM-16 UI v2(한글 + 5탭 + 3×2 광산 선택 카드 + 도감 광산 필터 + 상단 설정 토글)를 Game 씬에 적용하는 에디터 툴.
/// 여러 번 실행해도 같은 이름의 오브젝트를 찾아 레이아웃과 참조만 다시 맞출 뿐 중복 생성하지 않는다.
/// Week1/2/3 세팅 툴과 .meta 파일은 건드리지 않는다.
/// </summary>
public static class MineMineUiV2SetupTool
{
    private const string Title = "MineMine Setup Week 4 UI";
    private const string FontFolder = "Assets/_Project/Fonts";
    private const int ZoneCardMax = 6;
    private const int EncyclopediaRowMax = 6;
    private const float EncyclopediaRowHeight = 80f;

    private static readonly Vector2 Center = new(0.5f, 0.5f);
    private static readonly Vector2 Top = new(0.5f, 1f);
    private static readonly Vector2 Bottom = new(0.5f, 0f);
    private static readonly Color Background = new Color32(14, 21, 34, 255);
    private static readonly Color Surface = new Color32(27, 41, 59, 255);
    private static readonly Color TrackColor = new Color32(10, 16, 26, 255);
    private static readonly Color ButtonColor = new Color32(45, 81, 112, 255);
    private static readonly Color Accent = new Color32(15, 117, 105, 255);
    private static readonly Color MutedText = new Color(0.78f, 0.84f, 0.9f, 1f);
    private static readonly Color BadgeColor = new Color32(255, 202, 69, 255);

    // 한글 폰트 후보 이름. Assets/_Project/Fonts/에 있는 아무 .ttf/.otf나 쓰되, 후보가 함께 있으면 우선 고른다.
    private static readonly string[] FontNameHints = { "Pretendard", "NotoSansKR", "NotoSansCJKkr", "Noto Sans KR" };

    private static Font s_KoreanFont;
    private static int s_Created;
    private static int s_Warnings;

    [MenuItem("MineMine/Setup Week 4 UI (Korean + 5 Tabs)")]
    public static void SetupWeek4Ui()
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
        HubView hub = bootSo.FindProperty("_hubView")?.objectReferenceValue as HubView;
        EncyclopediaView encyclopedia = bootSo.FindProperty("_encyclopediaView")?.objectReferenceValue as EncyclopediaView;
        if (hub == null || encyclopedia == null)
        {
            EditorUtility.DisplayDialog(Title,
                "먼저 MineMine → Setup Week 2 UI를 실행해 허브와 도감 UI를 만드세요.", "OK");
            return;
        }

        MineZoneSO[] zones = ReadArray<MineZoneSO>(bootSo, "_zones");
        OreDataSO[] ores = ReadArray<OreDataSO>(bootSo, "_oreTable");
        if (zones.Length == 0 || ores.Length == 0)
        {
            EditorUtility.DisplayDialog(Title,
                "먼저 MineMine → Setup Week 4 Content (6 Zones x 6 Ores)를 실행해 광산 6개와 광물 36종을 연결하세요.", "OK");
            return;
        }

        if (zones.Length < ZoneCardMax)
        {
            Warn($"광산이 {zones.Length}개뿐입니다. 6개 광산 카드는 Setup Week 4 Content (6 Zones x 6 Ores)를 먼저 실행하면 채워집니다.");
        }
        else if (zones.Length > ZoneCardMax)
        {
            Warn($"광산이 {zones.Length}개입니다. 광산 선택 카드는 앞 {ZoneCardMax}개만 표시합니다.");
        }

        EnsureFolder(FontFolder);
        s_KoreanFont = ResolveKoreanFont();

        var hubSo = new SerializedObject(hub);
        hubSo.Update();
        // MM-17 Hub v3가 이미 적용된 씬에서는 예전 5탭 레이아웃을 다시 입히지 않는다.
        if (hubSo.FindProperty("_carouselViewport")?.objectReferenceValue != null)
        {
            EditorUtility.DisplayDialog(Title,
                "이 씬에는 이미 Hub v3(캐러셀·환경설정)가 적용되어 있습니다.\n" +
                "MineMine → Setup Week 4 Hub v3 (Carousel + Settings)을 사용하세요.", "OK");
            return;
        }

        GameObject rootObject = hubSo.FindProperty("_root")?.objectReferenceValue as GameObject;
        Transform hubRoot = rootObject != null ? rootObject.transform : hub.transform;

        ConfigureHeader(hubRoot, hubSo);
        ConfigureTabs(hubRoot, hubSo);
        ConfigureSkills(hubSo);
        ConfigureDrone(hubSo);
        ConfigureLab(hubSo);
        ConfigureZones(hubRoot, hubSo, zones);
        hubSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(hub);

        RectTransform encyclopediaPanel = hubRoot.Find("EncyclopediaPanel") as RectTransform;
        if (encyclopediaPanel != null)
        {
            ConfigureEncyclopedia(encyclopediaPanel, encyclopedia, ores);
        }
        else
        {
            Warn("EncyclopediaPanel을 찾지 못해 도감 구성을 건너뜁니다.");
        }

        ApplyKoreanFontToCanvas(hub);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            EditorUtility.DisplayDialog(Title, "씬을 저장하지 못했습니다. Game 씬을 확인하세요.", "OK");
            return;
        }

        EditorUtility.DisplayDialog(Title,
            $"UI v2 적용 완료\n새 오브젝트 {s_Created}개 · 폰트 {(s_KoreanFont != null ? s_KoreanFont.name : "-")}\n" +
            $"경고 {s_Warnings}건" + (s_Warnings > 0 ? " (Console 확인)" : ""), "OK");
    }

    // ---- 상단 바: 골드 · 레벨/XP 바 · 스킬 포인트 · 광산 · 사운드/터치 오프셋 토글 · 입장 ----
    private static void ConfigureHeader(Transform hubRoot, SerializedObject hubSo)
    {
        RectTransform header = EnsureRect(hubRoot, "Header", out bool created);
        if (created)
        {
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = Vector2.one;
            header.pivot = Center;
            header.sizeDelta = new Vector2(0f, 112f);
            header.anchoredPosition = new Vector2(0f, -56f);
        }

        EnsureImage(header, Surface, false);

        Vector2 left = new(0f, 0.5f);
        Vector2 right = new(1f, 0.5f);

        Text gold = EnsureText(header, "GoldText", 25, left, new Vector2(140f, 0f), new Vector2(250f, 56f), "골드 0");
        Text level = EnsureText(header, "PlayerLevelText", 24, left, new Vector2(340f, 0f), new Vector2(120f, 56f), "레벨 1");

        RectTransform xpTrack = EnsureRect(header, "XpTrack", out _);
        SetRect(xpTrack, left, new Vector2(585f, 0f), new Vector2(320f, 32f));
        EnsureImage(xpTrack, TrackColor, false);

        RectTransform xpBarRect = EnsureRect(xpTrack, "XpBar", out _);
        SetRect(xpBarRect, Center, Vector2.zero, new Vector2(320f, 32f));
        Image xpBarFill = EnsureImage(xpBarRect, Accent, false);
        // uGUI는 스프라이트가 없으면 Filled 설정과 무관하게 사각형 전체를 그린다.
        xpBarFill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        xpBarFill.type = Image.Type.Filled;
        xpBarFill.fillMethod = Image.FillMethod.Horizontal;
        xpBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        xpBarFill.fillAmount = 0f;

        Text xpText = EnsureText(xpTrack, "XpText", 17, Center, Vector2.zero, new Vector2(310f, 32f), "경험치 0/3");
        Text skillPoints = EnsureText(header, "SkillPointsText", 24, left, new Vector2(855f, 0f), new Vector2(210f, 56f), "스킬 포인트 0");

        RectTransform zoneRect = EnsureRect(header, "ZoneButton", out _);
        SetRect(zoneRect, right, new Vector2(-800f, 0f), new Vector2(290f, 60f));
        Button zoneButton = EnsureButton(zoneRect, ButtonColor);
        Text zoneText = EnsureText(zoneRect, "ZoneText", 19, Center, Vector2.zero, new Vector2(282f, 56f), "광산: -");

        RectTransform soundRect = EnsureRect(header, "SoundButton", out _);
        SetRect(soundRect, right, new Vector2(-565f, 0f), new Vector2(170f, 60f));
        Button soundButton = EnsureButton(soundRect, ButtonColor);
        Text soundLabel = EnsureText(soundRect, "Label", 20, Center, Vector2.zero, new Vector2(162f, 56f), "사운드 ON");

        RectTransform touchRect = EnsureRect(header, "TouchOffsetButton", out _);
        SetRect(touchRect, right, new Vector2(-355f, 0f), new Vector2(230f, 60f));
        Button touchButton = EnsureButton(touchRect, ButtonColor);
        Text touchLabel = EnsureText(touchRect, "Label", 19, Center, Vector2.zero, new Vector2(222f, 56f), "터치 오프셋 ON");

        RectTransform enterRect = EnsureRect(header, "EnterMineButton", out _);
        SetRect(enterRect, right, new Vector2(-120f, 0f), new Vector2(230f, 64f));
        Button enterButton = EnsureButton(enterRect, Accent);
        EnsureText(enterRect, "Label", 24, Center, Vector2.zero, new Vector2(222f, 60f), "광산 입장");

        SetReference(hubSo, "_goldText", gold);
        SetReference(hubSo, "_playerLevelText", level);
        SetReference(hubSo, "_skillPointsText", skillPoints);
        SetReference(hubSo, "_xpText", xpText);
        SetReference(hubSo, "_xpBarFill", xpBarFill);
        SetReference(hubSo, "_zoneButton", zoneButton);
        SetReference(hubSo, "_zoneText", zoneText);
        SetReference(hubSo, "_soundButton", soundButton);
        SetReference(hubSo, "_soundLabel", soundLabel);
        SetReference(hubSo, "_touchOffsetButton", touchButton);
        SetReference(hubSo, "_touchOffsetLabel", touchLabel);
        SetReference(hubSo, "_enterMineButton", enterButton);
    }

    // ---- 5탭: 스킬 · 드론 · 연구소 · 도감 · 광산 선택 ----
    private static void ConfigureTabs(Transform hubRoot, SerializedObject hubSo)
    {
        string[] buttonNames = { "SkillsTabButton", "CrewTabButton", "LabTabButton", "EncyclopediaTabButton", "ZonesTabButton" };
        string[] panelNames = { "SkillsPanel", "CrewPanel", "LabPanel", "EncyclopediaPanel", "ZonesPanel" };
        string[] labels = { "스킬", "드론", "연구소", "도감", "광산 선택" };
        string[] buttonFields = { "_skillsTabButton", "_crewTabButton", "_labTabButton", "_encyclopediaTabButton", "_zonesTabButton" };
        string[] panelFields = { "_skillsPanel", "_crewPanel", "_labPanel", "_encyclopediaPanel", "_zonesPanel" };

        for (int i = 0; i < buttonNames.Length; i++)
        {
            RectTransform buttonRect = EnsureRect(hubRoot, buttonNames[i], out _);
            SetRect(buttonRect, Top, new Vector2(-368f + i * 184f, -166f), new Vector2(176f, 52f));
            Button button = EnsureButton(buttonRect, ButtonColor);
            EnsureText(buttonRect, "Label", 22, Center, Vector2.zero, new Vector2(168f, 48f), labels[i]);
            SetReference(hubSo, buttonFields[i], button);

            RectTransform panelRect = EnsureRect(hubRoot, panelNames[i], out bool panelCreated);
            if (panelCreated)
            {
                Stretch(panelRect, 48f, 240f, 48f, 44f);
                panelRect.gameObject.SetActive(false);
            }

            EnsureImage(panelRect, Surface, false);
            SetReference(hubSo, panelFields[i], panelRect.gameObject);
        }
    }

    // ---- 탭 1: 스킬 버튼을 한글 3줄(이름·효과·SP)이 들어가도록 조금 크게 맞춘다 ----
    private static void ConfigureSkills(SerializedObject hubSo)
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
            SetRect(buttonRect, Top, position, new Vector2(168f, 84f));
            if (texts[i] != null)
            {
                SetRect(texts[i].rectTransform, Center, Vector2.zero, new Vector2(168f, 84f));
                StyleText(texts[i], 12, TextAnchor.MiddleCenter, true, 8, 12);
            }
        }
    }

    // ---- 탭 2: 드론 ----
    private static void ConfigureDrone(SerializedObject hubSo)
    {
        Text levelText = hubSo.FindProperty("_droneLevelText")?.objectReferenceValue as Text;
        Text statsText = hubSo.FindProperty("_droneStatsText")?.objectReferenceValue as Text;
        Button upgradeButton = hubSo.FindProperty("_droneUpgradeButton")?.objectReferenceValue as Button;
        Text buttonText = hubSo.FindProperty("_droneButtonText")?.objectReferenceValue as Text;

        if (levelText != null)
        {
            SetRect(levelText.rectTransform, Top, new Vector2(0f, -236f), new Vector2(900f, 64f));
            StyleText(levelText, 32, TextAnchor.MiddleCenter);
        }

        if (statsText != null)
        {
            SetRect(statsText.rectTransform, Top, new Vector2(0f, -322f), new Vector2(1100f, 60f));
            StyleText(statsText, 24, TextAnchor.MiddleCenter);
        }

        if (upgradeButton != null)
        {
            SetRect((RectTransform)upgradeButton.transform, Top, new Vector2(0f, -430f), new Vector2(320f, 68f));
        }

        if (buttonText != null)
        {
            SetRect(buttonText.rectTransform, Center, Vector2.zero, new Vector2(300f, 64f));
            StyleText(buttonText, 24, TextAnchor.MiddleCenter);
        }
    }

    // ---- 탭 3: 연구소 (시설 4종을 넓은 2줄 버튼으로 배치) ----
    private static void ConfigureLab(SerializedObject hubSo)
    {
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
            SetRect(buttonRect, Top, new Vector2(0f, -224f - i * 116f), new Vector2(980f, 96f));
            if (texts[i] != null)
            {
                SetRect(texts[i].rectTransform, Center, Vector2.zero, new Vector2(960f, 92f));
                StyleText(texts[i], 20, TextAnchor.MiddleCenter);
            }
        }
    }

    // ---- 탭 5: 3×2 광산 선택 카드 ----
    private static void ConfigureZones(Transform hubRoot, SerializedObject hubSo, MineZoneSO[] zones)
    {
        RectTransform panel = (RectTransform)hubRoot.Find("ZonesPanel");
        if (panel == null)
        {
            Warn("ZonesPanel을 찾지 못해 광산 카드 구성을 건너뜁니다.");
            return;
        }

        var cardImages = new Image[ZoneCardMax];
        var nameTexts = new Text[ZoneCardMax];
        var stateTexts = new Text[ZoneCardMax];
        var detailTexts = new Text[ZoneCardMax];
        var actionButtons = new Button[ZoneCardMax];
        var actionTexts = new Text[ZoneCardMax];

        for (int i = 0; i < ZoneCardMax; i++)
        {
            int column = i % 3;
            int row = i / 3;
            float x = (column - 1) * 584f;
            float y = -(row == 0 ? 218f : 578f);
            MineZoneSO zone = i < zones.Length ? zones[i] : null;

            RectTransform card = EnsureRect(panel, $"ZoneCard{i}", out bool cardCreated);
            SetRect(card, Top, new Vector2(x, y), new Vector2(560f, 340f));
            Image cardImage = EnsureImage(card, zone != null ? zone.BackgroundColor : Surface, false);
            cardImage.color = zone != null ? zone.BackgroundColor : Surface;
            cardImages[i] = cardImage;
            if (cardCreated)
            {
                card.gameObject.SetActive(zone != null);
            }

            // 테마 색 테두리를 남기려고 안쪽에 어두운 패널을 5px 인셋으로 깐다.
            RectTransform inner = EnsureRect(card, "Inner", out _);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.pivot = Center;
            inner.offsetMin = new Vector2(5f, 5f);
            inner.offsetMax = new Vector2(-5f, -5f);
            EnsureImage(inner, Surface, false);

            nameTexts[i] = EnsureText(card, "Name", 34, Top, new Vector2(0f, -50f), new Vector2(500f, 60f),
                zone != null ? zone.ZoneName : "-");
            nameTexts[i].fontStyle = FontStyle.Bold;
            stateTexts[i] = EnsureText(card, "State", 24, Top, new Vector2(0f, -112f), new Vector2(500f, 44f), string.Empty);
            stateTexts[i].color = MutedText;
            detailTexts[i] = EnsureText(card, "Detail", 18, Top, new Vector2(0f, -196f), new Vector2(520f, 96f), string.Empty,
                TextAnchor.UpperCenter);
            detailTexts[i].color = MutedText;

            RectTransform actionRect = EnsureRect(card, "ActionButton", out _);
            SetRect(actionRect, Bottom, new Vector2(0f, 54f), new Vector2(280f, 64f));
            Button action = EnsureButton(actionRect, Accent);
            actionButtons[i] = action;
            actionTexts[i] = EnsureText(actionRect, "Label", 24, Center, Vector2.zero, new Vector2(272f, 60f), string.Empty);
        }

        SetArray(hubSo, "_zoneCardImages", cardImages);
        SetArray(hubSo, "_zoneNameTexts", nameTexts);
        SetArray(hubSo, "_zoneStateTexts", stateTexts);
        SetArray(hubSo, "_zoneDetailTexts", detailTexts);
        SetArray(hubSo, "_zoneActionButtons", actionButtons);
        SetArray(hubSo, "_zoneActionTexts", actionTexts);
    }

    // ---- 탭 4: 도감 — 광산 필터(1~6) + 6종 고정 행 + 발견 수 ----
    private static void ConfigureEncyclopedia(RectTransform panel, EncyclopediaView view, OreDataSO[] ores)
    {
        var so = new SerializedObject(view);
        so.Update();

        RectTransform filterBar = EnsureRect(panel, "ZoneFilterBar", out _);
        SetRect(filterBar, Top, new Vector2(0f, -44f), new Vector2(1740f, 56f));

        var filterButtons = new Button[EncyclopediaRowMax];
        for (int i = 0; i < EncyclopediaRowMax; i++)
        {
            RectTransform buttonRect = EnsureRect(filterBar, $"ZoneFilterButton{i}", out _);
            SetRect(buttonRect, Center, new Vector2(-260f + i * 104f, 0f), new Vector2(96f, 48f));
            filterButtons[i] = EnsureButton(buttonRect, ButtonColor);
            EnsureText(buttonRect, "Label", 22, Center, Vector2.zero, new Vector2(90f, 44f), (i + 1).ToString());
        }

        Text progressText = EnsureText(filterBar, "ZoneProgressText", 24, new Vector2(1f, 0.5f),
            new Vector2(-280f, 0f), new Vector2(520f, 52f), "발견 0/6", TextAnchor.MiddleRight);

        // 필터 바 아래로 목록을 내리고, 36종이 넘쳐도 행이 찌그러지지 않게 한 번에 6행만 보여 준다.
        RectTransform viewport = EnsureRect(panel, "Viewport", out _);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.pivot = Top;
        viewport.offsetMin = new Vector2(12f, 110f);
        viewport.offsetMax = new Vector2(-12f, -92f);
        EnsureImage(viewport, Surface, false);
        GetOrAdd<RectMask2D>(viewport.gameObject);

        RectTransform rows = EnsureRect(viewport, "Rows", out _);
        rows.anchorMin = new Vector2(0f, 1f);
        rows.anchorMax = new Vector2(1f, 1f);
        rows.pivot = Top;
        rows.anchoredPosition = Vector2.zero;
        rows.sizeDelta = new Vector2(0f, EncyclopediaRowHeight * EncyclopediaRowMax);

        ScrollRect scroll = GetOrAdd<ScrollRect>(viewport.gameObject);
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.viewport = viewport;
        scroll.content = rows;

        var oreTexts = new Text[EncyclopediaRowMax];
        var levelButtons = new Button[EncyclopediaRowMax];
        var badges = new GameObject[EncyclopediaRowMax];
        for (int i = 0; i < EncyclopediaRowMax; i++)
        {
            float y = -(i + 0.5f) * EncyclopediaRowHeight;
            oreTexts[i] = EnsureText(rows, $"OreText{i}", 24, Top, new Vector2(-300f, y), new Vector2(1080f, 64f),
                string.Empty, TextAnchor.MiddleLeft);

            RectTransform badgeRect = EnsureRect(rows, $"Badge{i}", out bool badgeCreated);
            SetRect(badgeRect, Top, new Vector2(290f, y), new Vector2(34f, 34f));
            EnsureImage(badgeRect, BadgeColor, false);
            badges[i] = badgeRect.gameObject;
            Text mark = EnsureText(badgeRect, "Mark", 24, Center, Vector2.zero, new Vector2(34f, 34f), "!");
            mark.color = Background;
            if (badgeCreated)
            {
                badges[i].SetActive(false);
            }

            RectTransform buttonRect = EnsureRect(rows, $"LevelUpButton{i}", out _);
            SetRect(buttonRect, Top, new Vector2(640f, y), new Vector2(240f, 56f));
            levelButtons[i] = EnsureButton(buttonRect, Accent);
            EnsureText(buttonRect, "Label", 21, Center, Vector2.zero, new Vector2(232f, 52f), "레벨업");
        }

        // 예전에 7종 이상으로 만들어 둔 6행 밖의 행은 숨긴다(삭제하지 않는다).
        foreach (Transform child in rows)
        {
            if (TryGetRowIndex(child.name, out int rowIndex) && rowIndex >= EncyclopediaRowMax && child.gameObject.activeSelf)
            {
                child.gameObject.SetActive(false);
            }
        }

        RectTransform allRect = EnsureRect(panel, "LevelUpAllButton", out _);
        SetRect(allRect, Bottom, new Vector2(0f, 58f), new Vector2(280f, 60f));
        Button allButton = EnsureButton(allRect, Accent);
        Text allText = EnsureText(allRect, "LevelUpAllText", 22, Center, Vector2.zero, new Vector2(272f, 56f), "모두 레벨업");

        SetReference(so, "_levelUpAllButton", allButton);
        SetReference(so, "_levelUpAllText", allText);
        SetReference(so, "_zoneProgressText", progressText);
        SetArray(so, "_ores", ores);
        SetArray(so, "_oreTexts", oreTexts);
        SetArray(so, "_levelUpButtons", levelButtons);
        SetArray(so, "_levelUpBadges", badges);
        SetArray(so, "_zoneFilterButtons", filterButtons);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);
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
             "Pretendard 또는 Noto Sans KR(OFL, .ttf/.otf)을 넣고 다시 실행하면 모든 UI Text에 자동 연결됩니다. " +
             "그 전에는 한글이 □로 보일 수 있습니다.(Android 빌드에서는 OS 폰트에 기대지 않습니다)");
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

        // 허브 밖 HUD·결과 팝업·희귀 이벤트 텍스트도 같은 폰트를 쓰면 한글·영문 모두 □ 없이 그려진다.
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

    private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = Top;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static Image EnsureImage(RectTransform rect, Color color, bool raycastTarget)
    {
        if (rect.TryGetComponent(out Image existing))
        {
            return existing;
        }

        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static Button EnsureButton(RectTransform rect, Color color)
    {
        Image image = EnsureImage(rect, color, true);
        if (!rect.TryGetComponent(out Button button))
        {
            button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.disabledColor = new Color(0.57f, 0.62f, 0.68f, 0.75f);
            button.colors = colors;
        }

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
            text.color = Color.white;
            text.raycastTarget = false;
        }

        StyleText(text, fontSize, alignment);
        text.text = label;
        return text;
    }

    private static void StyleText(Text text, int fontSize, TextAnchor alignment, bool bestFit = false,
        int minSize = 8, int maxSize = 12)
    {
        if (text == null)
        {
            return;
        }

        text.font = s_KoreanFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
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

    private static bool TryGetRowIndex(string name, out int index)
    {
        index = -1;
        string[] prefixes = { "OreText", "LevelUpButton", "Badge" };
        foreach (string prefix in prefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(name.Substring(prefix.Length), out index))
            {
                return true;
            }
        }

        return false;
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
        Debug.LogWarning("[MineMineUiV2] " + message);
    }
}
