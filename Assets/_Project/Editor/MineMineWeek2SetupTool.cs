using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class MineMineWeek2SetupTool
{
    private const string Title = "MineMine Setup Week 2 UI";
    private const string DataFolder = "Assets/_Project/ScriptableObjects";
    private const string SkillsFolder = DataFolder + "/Skills";
    private const string FacilitiesFolder = DataFolder + "/Facilities";

    private static readonly Vector2 Center = new(0.5f, 0.5f);
    private static readonly Vector2 Top = new(0.5f, 1f);
    private static readonly Vector2 Bottom = new(0.5f, 0f);
    private static readonly Color Background = new Color32(14, 21, 34, 255);
    private static readonly Color Surface = new Color32(27, 41, 59, 255);
    private static readonly Color ButtonColor = new Color32(45, 81, 112, 255);
    private static readonly Color Accent = new Color32(15, 117, 105, 255);

    private static int s_CreatedAssetCount;
    private static int s_ReusedAssetCount;
    private static int s_CreatedObjectCount;
    private static int s_WarningCount;

    [MenuItem("MineMine/Setup Week 2 UI")]
    public static void SetupWeek2UI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(Title, "Play 모드를 끝낸 뒤 다시 실행하세요.", "OK");
            return;
        }

        s_CreatedAssetCount = 0;
        s_ReusedAssetCount = 0;
        s_CreatedObjectCount = 0;
        s_WarningCount = 0;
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
        // MM-17 Hub v3가 이미 적용된 씬에서는 5탭 허브를 다시 만들지 않는다.
        var existingHub = FindInScene<HubView>(scene);
        if (existingHub != null && new SerializedObject(existingHub).FindProperty("_carouselViewport")?.objectReferenceValue != null)
        {
            EditorUtility.DisplayDialog(Title,
                "이 씬에는 이미 Hub v3(캐러셀·환경설정)가 적용되어 있습니다.\n" +
                "MineMine → Setup Week 4 Hub v3 (Carousel + Settings)을 사용하세요.", "OK");
            return;
        }

        var setup = bootstrap != null ? new SerializedObject(bootstrap) : null;
        SerializedProperty table = setup?.FindProperty("_oreTable");
        if (table == null || table.arraySize == 0)
        {
            EditorUtility.DisplayDialog(Title, "먼저 MineMine → Setup Week 1 Scene을 실행하세요.", "OK");
            return;
        }

        var ores = new OreDataSO[table.arraySize];
        bool hasOre = false;
        for (int i = 0; i < ores.Length; i++)
        {
            ores[i] = table.GetArrayElementAtIndex(i).objectReferenceValue as OreDataSO;
            hasOre |= ores[i] != null;
        }

        if (!hasOre)
        {
            EditorUtility.DisplayDialog(Title, "먼저 MineMine → Setup Week 1 Scene을 실행하세요.", "OK");
            return;
        }

        foreach (string field in new[] { "_config", "_oreRoot", "_orePrefab", "_simulation", "_cursor", "_pickupService" })
        {
            if (setup.FindProperty(field)?.objectReferenceValue == null)
            {
                Warn(bootstrap, $"Bootstrap의 {field} 연결을 확인하세요.");
            }
        }

        CorrectOreCount(setup.FindProperty("_config")?.objectReferenceValue as MineConfigSO);
        EnsureFolder(DataFolder);
        EnsureFolder(SkillsFolder);
        EnsureFolder(FacilitiesFolder);
        SkillNodeSO[] skills = CreateSkills();
        FacilityUpgradeSO[] facilities = CreateFacilities();

        EnsureEventSystem(scene);
        RectTransform canvas = EnsureCanvas(scene);
        HudView hud = BuildHud(canvas);
        ResultPopupView result = BuildResult(canvas);
        HubView hub = BuildHub(canvas, skills, facilities, ores, out EncyclopediaView encyclopedia);

        SetReference(setup, "_flow", GetOrAdd<GameFlowController>(bootstrap.gameObject));
        SetReference(setup, "_hudView", hud);
        SetReference(setup, "_resultPopupView", result);
        SetReference(setup, "_hubView", hub);
        SetReference(setup, "_encyclopediaView", encyclopedia);
        SetArray(setup, "_skillNodes", skills);
        SetArray(setup, "_facilities", facilities);
        setup.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            EditorUtility.DisplayDialog(Title, "씬을 저장하지 못했습니다. Game 씬을 확인하세요.", "OK");
            return;
        }

        EditorUtility.DisplayDialog(Title,
            $"씬 오브젝트 {s_CreatedObjectCount}개 생성\n에셋 {s_CreatedAssetCount}개 생성, {s_ReusedAssetCount}개 재사용\n" +
            $"경고 {s_WarningCount}건" + (s_WarningCount > 0 ? " (Console 확인)" : ""), "OK");
    }

    private static void CorrectOreCount(MineConfigSO config)
    {
        // 1주차 기본값만 이관하고 사용자가 튜닝한 개수는 유지한다.
        if (config != null && config.DefaultOreCount == 100)
        {
            var so = new SerializedObject(config);
            so.FindProperty("_defaultOreCount").intValue = 4;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static SkillNodeSO[] CreateSkills()
    {
        return new[]
        {
            Skill("mining_basics", "Mining Basics", 3, MasteryStatType.TickDamage, 1f, 0, 0),
            Skill("strong_arm", "Strong Arm", 3, MasteryStatType.TickDamage, 1f, -180, -100, "mining_basics"),
            Skill("wide_swing", "Wide Swing", 3, MasteryStatType.MiningRadius, 0.15f, -360, -200, "strong_arm"),
            Skill("heavy_swing", "Heavy Swing", 3, MasteryStatType.TickDamage, 2f, -180, -200, "strong_arm"),
            Skill("greed", "Greed", 3, MasteryStatType.ValueMultiplier, 0.1f, 0, -100, "mining_basics"),
            Skill("deep_pockets", "Deep Pockets", 3, MasteryStatType.ValueMultiplier, 0.1f, 0, -200, "greed"),
            Skill("lucky_eye", "Lucky Eye", 2, MasteryStatType.Luck, 0.01f, 0, -300, "deep_pockets"),
            Skill("quick_hands", "Quick Hands", 3, MasteryStatType.AttackSpeed, 0.1f, 180, -100, "mining_basics"),
            Skill("rapid_strikes", "Rapid Strikes", 3, MasteryStatType.AttackSpeed, 0.1f, 360, -200, "quick_hands"),
            Skill("sharp_edge", "Sharp Edge", 3, MasteryStatType.CritChance, 0.05f, 180, -200, "quick_hands"),
            Skill("earthbreaker", "Earthbreaker", 1, MasteryStatType.MiningRadius, 0.3f, -360, -300, "wide_swing", "heavy_swing"),
            Skill("bomb_node", "Bomb", 1, MasteryStatType.Bomb, 0f, 180, -300, "mining_basics")
        };
    }

    private static SkillNodeSO Skill(string id, string label, int maxLevel, MasteryStatType type, float value,
                                     int x, int y, params string[] prerequisites)
    {
        string path = $"{SkillsFolder}/SkillNode_{id}.asset";
        return LoadOrCreate<SkillNodeSO>(path, so =>
        {
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_displayName").stringValue = label;
            so.FindProperty("_maxLevel").intValue = maxLevel;
            so.FindProperty("_skillPointCost").intValue = 1;
            so.FindProperty("_statType").intValue = (int)type;
            so.FindProperty("_valuePerLevel").floatValue = value;
            so.FindProperty("_uiPosition").vector2Value = new Vector2(x, y);
            SerializedProperty ids = so.FindProperty("_prerequisiteIds");
            ids.arraySize = prerequisites.Length;
            for (int i = 0; i < prerequisites.Length; i++)
            {
                ids.GetArrayElementAtIndex(i).stringValue = prerequisites[i];
            }
        });
    }

    private static FacilityUpgradeSO[] CreateFacilities()
    {
        return new[]
        {
            Facility("drone", "Drone", FacilityEffectType.Drone, 10, 10, 1.6f, 0f),
            Facility("luck", "Luck", FacilityEffectType.Luck, 5, 15, 1.8f, 0.01f),
            Facility("value_multiplier", "Ore Value", FacilityEffectType.ValueMultiplier, 5, 20, 1.8f, 0.1f),
            Facility("run_duration", "Run Duration", FacilityEffectType.RunDuration, 5, 12, 1.7f, 2f),
            // MM-17: 4개에서 시작해 15레벨(레벨당 +100)로 1,500개 상한까지 늘어난다(MineConfig._maxOreCount에서 상한).
            Facility("spawn_expansion", "Mine Expansion", FacilityEffectType.SpawnExpansion, 15, 15, 1.7f, 0f, 100, 1.5f)
        };
    }

    private static FacilityUpgradeSO Facility(string id, string label, FacilityEffectType effect, int maxLevel,
                                               int cost, float growth, float value, int count = 0, float width = 0f)
    {
        string path = $"{FacilitiesFolder}/Facility_{id}.asset";
        return LoadOrCreate<FacilityUpgradeSO>(path, so =>
        {
            // 드론의 기본 수치와 레벨당 증가량은 FacilityUpgradeSO의 초기값을 사용한다.
            FacilityCategory category = effect == FacilityEffectType.Drone ? FacilityCategory.Crew : FacilityCategory.Lab;
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_displayName").stringValue = label;
            so.FindProperty("_category").intValue = (int)category;
            so.FindProperty("_effectType").intValue = (int)effect;
            so.FindProperty("_maxLevel").intValue = maxLevel;
            so.FindProperty("_baseCost").intValue = cost;
            so.FindProperty("_costGrowth").floatValue = growth;
            so.FindProperty("_valuePerLevel").floatValue = value;
            so.FindProperty("_spawnCountPerLevel").intValue = count;
            so.FindProperty("_mapWidthPerLevel").floatValue = width;
        });
    }

    private static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            int split = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }
    }

    private static T LoadOrCreate<T>(string path, Action<SerializedObject> configure) where T : ScriptableObject
    {
        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
        {
            s_ReusedAssetCount++;
            return existing;
        }

        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            throw new InvalidOperationException($"다른 형식의 기존 에셋이 있습니다. {path}");
        }

        T asset = ScriptableObject.CreateInstance<T>();
        var so = new SerializedObject(asset);
        configure(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(asset, path);
        s_CreatedAssetCount++;
        return asset;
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

    private static GameObject FindOrCreateRoot(Scene scene, string name, bool isUi)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name)
            {
                return root;
            }
        }

        s_CreatedObjectCount++;
        return isUi ? new GameObject(name, typeof(RectTransform)) : new GameObject(name);
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        return target.TryGetComponent(out T component) ? component : target.AddComponent<T>();
    }

    private static void EnsureEventSystem(Scene scene)
    {
        EventSystem system = FindInScene<EventSystem>(scene);
        if (system == null)
        {
            system = GetOrAdd<EventSystem>(FindOrCreateRoot(scene, "EventSystem", false));
        }

        GetOrAdd<InputSystemUIInputModule>(system.gameObject);
    }

    private static RectTransform EnsureCanvas(Scene scene)
    {
        GameObject root = FindOrCreateRoot(scene, "GameCanvas", true);
        if (!root.TryGetComponent(out Canvas canvas))
        {
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        if (!root.TryGetComponent(out CanvasScaler scaler))
        {
            scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
        }

        GetOrAdd<GraphicRaycaster>(root);
        return (RectTransform)canvas.transform;
    }

    // 비활성 탭도 이름으로 찾는다. 크기와 위치의 기본값은 새로 만든 경우에만 기록한다.
    private static RectTransform FindOrCreate(RectTransform parent, string name, Vector2 anchor,
                                              Vector2 position, Vector2 size, out bool created)
    {
        Transform child = parent.Find(name);
        created = child == null;
        if (!created)
        {
            return GetOrAdd<RectTransform>(child.gameObject);
        }

        s_CreatedObjectCount++;
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = Center;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static RectTransform CreatePanel(RectTransform parent, string name, Color color, bool visible = true,
                                               float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
    {
        var rect = FindOrCreate(parent, name, Center, Vector2.zero, Vector2.zero, out bool created);
        if (created)
        {
            rect.pivot = Top;
            Stretch(rect, left, top, right, bottom);
            rect.gameObject.SetActive(visible);
        }

        if (color.a > 0f && !rect.TryGetComponent(out Image _))
        {
            rect.gameObject.AddComponent<Image>().color = color;
        }

        return rect;
    }

    private static Image CreateImage(RectTransform parent, string name, Color color,
                                     Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = FindOrCreate(parent, name, anchor, position, size, out _);
        if (!rect.TryGetComponent(out Image image))
        {
            image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        return image;
    }

    private static Text CreateText(RectTransform parent, string name, int fontSize, Vector2 anchor,
                                   Vector2 position, Vector2 size, string label = "", TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        var rect = FindOrCreate(parent, name, anchor, position, size, out _);
        if (!rect.TryGetComponent(out Text text))
        {
            text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = label;
        }

        return text;
    }

    private static Button CreateButton(RectTransform parent, string name, string label, Vector2 anchor,
                                       Vector2 position, Vector2 size, out Text text, string labelName = "Label",
                                       int fontSize = 21, bool accent = false)
    {
        var rect = FindOrCreate(parent, name, anchor, position, size, out _);
        if (!rect.TryGetComponent(out Image image))
        {
            image = rect.gameObject.AddComponent<Image>();
            image.color = accent ? Accent : ButtonColor;
        }

        if (!rect.TryGetComponent(out Button button))
        {
            button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.disabledColor = new Color(0.57f, 0.62f, 0.68f, 0.75f);
            button.colors = colors;
        }

        text = CreateText(rect, labelName, fontSize, Center, Vector2.zero, size, label);
        return button;
    }

    private static void SetReference(SerializedObject so, string field, Object value)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null || value == null)
        {
            Warn(so.targetObject, $"{so.targetObject.name}의 {field} 연결을 확인하세요.");
            return;
        }

        property.objectReferenceValue = value;
    }

    private static void SetArray(SerializedObject so, string field, Object[] values)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null || !property.isArray)
        {
            Warn(so.targetObject, $"{so.targetObject.name}의 {field} 배열을 확인하세요.");
            return;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static void Warn(Object context, string message)
    {
        s_WarningCount++;
        Debug.LogWarning(message, context);
    }

    private static HudView BuildHud(RectTransform canvas)
    {
        RectTransform root = CreatePanel(canvas, "HUD", Color.clear);
        HudView view = GetOrAdd<HudView>(root.gameObject);
        var so = new SerializedObject(view);
        SetReference(so, "_root", root.gameObject);

        Vector2 topLeft = new(0f, 1f);
        Vector2 topRight = Vector2.one;
        Vector2 bottomRight = new(1f, 0f);
        Vector2 counter = new(280, 56);
        SetReference(so, "_timerText", CreateText(root, "TimerText", 36, Top, new(0, -48), counter));
        SetReference(so, "_oreCountText", CreateText(root, "OreCountText", 26, topLeft, new(164, -48), counter));
        SetReference(so, "_goldText", CreateText(root, "GoldText", 26, topRight, new(-164, -48), counter));
        SetReference(so, "_levelText", CreateText(root, "LevelText", 24, Vector2.zero, new(90, 60), new(120, 50)));

        Image track = CreateImage(root, "XpTrack", Surface, Vector2.zero, new(310, 60), new(300, 38));
        bool needsFill = track.transform.Find("XpBar") == null;
        Image fill = CreateImage(track.rectTransform, "XpBar", Accent, Center, Vector2.zero, new(300, 38));
        if (needsFill)
        {
            // uGUI는 스프라이트가 없으면 Filled 설정과 무관하게 사각형 전체를 그린다.
            fill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
        }

        SetReference(so, "_xpBarFill", fill);
        SetReference(so, "_xpText", CreateText(track.rectTransform, "XpText", 19, Center, Vector2.zero, new(290, 38)));

        Vector2 size = new(180, 56);
        SetReference(so, "_autoRunButton", CreateButton(root, "AutoRunButton", "Auto Run: OFF",
            bottomRight, new(-512, 60), size, out Text autoLabel, "AutoRunLabel", 18));
        SetReference(so, "_autoRunLabel", autoLabel);
        SetReference(so, "_touchOffsetButton", CreateButton(root, "TouchOffsetButton", "Touch Offset: ON",
            bottomRight, new(-316, 60), size, out Text touchLabel, "TouchOffsetLabel", 18));
        SetReference(so, "_touchOffsetLabel", touchLabel);
        SetReference(so, "_leaveMineButton", CreateButton(root, "LeaveMineButton", "Leave Mine",
            bottomRight, new(-120, 60), size, out _));
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    private static ResultPopupView BuildResult(RectTransform canvas)
    {
        RectTransform root = CreatePanel(canvas, "ResultPopup", new Color(0f, 0f, 0f, 0.72f), false);
        ResultPopupView view = GetOrAdd<ResultPopupView>(root.gameObject);
        var so = new SerializedObject(view);
        SetReference(so, "_root", root.gameObject);

        RectTransform panel = CreateImage(root, "Panel", Surface, Center, Vector2.zero, new(620, 420)).rectTransform;
        Vector2 line = new(580, 56);
        SetReference(so, "_titleText", CreateText(panel, "TitleText", 36, Center, new(0, 142), line, "RUN ENDED"));
        SetReference(so, "_oresBrokenText", CreateText(panel, "OresBrokenText", 24, Center, new(0, 58), line));
        SetReference(so, "_goldEarnedText", CreateText(panel, "GoldEarnedText", 24, Center, new(0, 0), line));
        SetReference(so, "_xpText", CreateText(panel, "XpText", 24, Center, new(0, -58), line));

        Vector2 size = new(174, 56);
        SetReference(so, "_toHubButton", CreateButton(panel, "ToHubButton", "To Hub", Center, new(-190, -144), size, out _));
        SetReference(so, "_runAgainButton", CreateButton(panel, "RunAgainButton", "Run Again", Center, new(0, -144), size, out _, accent: true));
        SetReference(so, "_autoRunButton", CreateButton(panel, "AutoRunButton", "Auto Run", Center, new(190, -144), size, out _));
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    private static HubView BuildHub(RectTransform canvas, SkillNodeSO[] skills, FacilityUpgradeSO[] facilities,
                                    OreDataSO[] ores, out EncyclopediaView encyclopedia)
    {
        // 실제 첫 화면은 Bootstrap이 참조 연결 여부를 보고 선택한다.
        RectTransform root = CreatePanel(canvas, "Hub", Background, false);
        HubView hub = GetOrAdd<HubView>(root.gameObject);
        var so = new SerializedObject(hub);
        SetReference(so, "_root", root.gameObject);

        RectTransform header = FindOrCreate(root, "Header", Top, Vector2.zero, Vector2.zero, out bool created);
        if (created)
        {
            header.anchorMin = new Vector2(0, 1);
            header.anchorMax = Vector2.one;
            header.sizeDelta = new Vector2(0, 112);
            header.anchoredPosition = new Vector2(0, -56);
            header.gameObject.AddComponent<Image>().color = Surface;
        }

        Vector2 line = new(260, 56);
        SetReference(so, "_goldText", CreateText(header, "GoldText", 25, new(0, 0.5f), new(162, 0), line));
        SetReference(so, "_skillPointsText", CreateText(header, "SkillPointsText", 25, Center, new(-155, 0), line));
        SetReference(so, "_playerLevelText", CreateText(header, "PlayerLevelText", 25, Center, new(155, 0), line));
        SetReference(so, "_enterMineButton", CreateButton(header, "EnterMineButton", "Enter Mine",
            new(1, 0.5f), new(-156, 0), new(232, 64), out _, accent: true));

        RectTransform skillsPanel = BuildTab(root, so, "Skills", "_skills", -294, true);
        RectTransform crewPanel = BuildTab(root, so, "Crew", "_crew", -98, false);
        RectTransform labPanel = BuildTab(root, so, "Lab", "_lab", 98, false);
        RectTransform bookPanel = BuildTab(root, so, "Encyclopedia", "_encyclopedia", 294, false);
        BuildSkills(skillsPanel, so, skills);
        BuildCrew(crewPanel, so, facilities[0]);
        BuildLab(labPanel, so, facilities);
        encyclopedia = BuildEncyclopedia(bookPanel, ores);
        so.ApplyModifiedPropertiesWithoutUndo();
        return hub;
    }

    private static RectTransform BuildTab(RectTransform root, SerializedObject hub, string label, string field,
                                           float x, bool selected)
    {
        Button button = CreateButton(root, label + "TabButton", label, Top, new(x, -166), new(180, 52), out _);
        RectTransform panel = CreatePanel(root, label + "Panel", Surface, selected, 48, 240, 48, 44);
        SetReference(hub, field + "TabButton", button);
        SetReference(hub, field + "Panel", panel.gameObject);
        return panel;
    }

    private static void BuildSkills(RectTransform panel, SerializedObject hub, SkillNodeSO[] skills)
    {
        var buttons = new Button[skills.Length];
        var texts = new Text[skills.Length];
        for (int i = 0; i < skills.Length; i++)
        {
            SkillNodeSO node = skills[i];
            buttons[i] = CreateButton(panel, $"SkillNode{i}", node.DisplayName, Top,
                node.UiPosition, new(150, 56), out texts[i], fontSize: 12);
        }

        SetArray(hub, "_skillNodes", skills);
        SetArray(hub, "_skillNodeButtons", buttons);
        SetArray(hub, "_skillNodeTexts", texts);
    }

    private static void BuildCrew(RectTransform panel, SerializedObject hub, FacilityUpgradeSO drone)
    {
        SetReference(hub, "_droneFacility", drone);
        SetReference(hub, "_droneLevelText", CreateText(panel, "DroneLevelText", 32, Top, new(0, -100), new(660, 62)));
        SetReference(hub, "_droneStatsText", CreateText(panel, "DroneStatsText", 24, Top, new(0, -180), new(880, 60)));
        SetReference(hub, "_droneUpgradeButton", CreateButton(panel, "DroneUpgradeButton", "Hire",
            Top, new(0, -280), new(254, 60), out Text label, "DroneButtonText", accent: true));
        SetReference(hub, "_droneButtonText", label);
    }

    private static void BuildLab(RectTransform panel, SerializedObject hub, FacilityUpgradeSO[] facilities)
    {
        // 생성 표에서 첫 항목만 Crew이고 이후 네 개는 표시 순서대로 Lab에 연결한다.
        var labs = new FacilityUpgradeSO[facilities.Length - 1];
        Array.Copy(facilities, 1, labs, 0, labs.Length);
        var buttons = new Button[labs.Length];
        var texts = new Text[labs.Length];
        for (int i = 0; i < labs.Length; i++)
        {
            buttons[i] = CreateButton(panel, $"LabButton{i}", labs[i].DisplayName, Top,
                new(0, -84 - i * 92), new(220, 56), out texts[i], $"LabText{i}", 17);
        }

        SetArray(hub, "_labFacilities", labs);
        SetArray(hub, "_labButtons", buttons);
        SetArray(hub, "_labTexts", texts);
    }

    private static EncyclopediaView BuildEncyclopedia(RectTransform panel, OreDataSO[] ores)
    {
        EncyclopediaView view = GetOrAdd<EncyclopediaView>(panel.gameObject);
        var so = new SerializedObject(view);

        // 행이 늘어나도 일괄 레벨업 버튼과 겹치지 않도록 목록 영역만 스크롤한다.
        const int rowHeight = 80;
        RectTransform viewport = CreatePanel(panel, "Viewport", Surface, true, 12, 22, 12, 114);
        GetOrAdd<RectMask2D>(viewport.gameObject);
        RectTransform rows = FindOrCreate(viewport, "Rows", Top, Vector2.zero, Vector2.zero, out bool created);
        if (created)
        {
            rows.anchorMin = new Vector2(0, 1);
            rows.anchorMax = Vector2.one;
            rows.pivot = Top;
            rows.anchoredPosition = Vector2.zero;
        }

        rows.sizeDelta = new Vector2(0, rowHeight * ores.Length);
        ScrollRect scroll = GetOrAdd<ScrollRect>(viewport.gameObject);
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.viewport = viewport;
        scroll.content = rows;

        var texts = new Text[ores.Length];
        var buttons = new Button[ores.Length];
        var badges = new GameObject[ores.Length];
        for (int i = 0; i < ores.Length; i++)
        {
            float y = -(i + 0.5f) * rowHeight;
            texts[i] = CreateText(rows, $"OreText{i}", 23, Top, new(-144, y), new(500, 54),
                alignment: TextAnchor.MiddleLeft);
            buttons[i] = CreateButton(rows, $"LevelUpButton{i}", "Level Up", Top,
                new(294, y), new(192, 54), out _, accent: true);

            string name = $"Badge{i}";
            bool isNew = rows.Find(name) == null;
            Image badge = CreateImage(rows, name, new Color32(255, 202, 69, 255), Top, new(150, y), new(34, 34));
            Text mark = CreateText(badge.rectTransform, "Mark", 24, Center, Vector2.zero, new(34, 34), "!");
            badges[i] = badge.gameObject;
            if (isNew)
            {
                mark.color = Background;
                badges[i].SetActive(false);
            }
        }

        SetArray(so, "_ores", ores);
        SetArray(so, "_oreTexts", texts);
        SetArray(so, "_levelUpButtons", buttons);
        SetArray(so, "_levelUpBadges", badges);
        SetReference(so, "_levelUpAllButton", CreateButton(panel, "LevelUpAllButton", "Level Up All",
            Bottom, new(0, 58), new(240, 60), out Text allLabel, "LevelUpAllText", accent: true));
        SetReference(so, "_levelUpAllText", allLabel);
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }
}
