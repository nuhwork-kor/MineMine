using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class MineMineWeek3SetupTool
{
    private const string Title = "MineMine Setup Week 3";
    private const string DataFolder = "Assets/_Project/ScriptableObjects";
    private const string OreFolder = DataFolder + "/Ores";
    private const string ZoneFolder = DataFolder + "/Zones";
    private const string AudioFolder = "Assets/_Project/Audio/Placeholder/";
    private static readonly Vector2 Center = new(0.5f, 0.5f);
    private static readonly Color Surface = new Color32(27, 41, 59, 255);
    private static readonly Color ButtonColor = new Color32(45, 81, 112, 255);
    private static int _created;
    private static int _reused;
    private static int _warnings;
    private static int _missingClips;

    [MenuItem("MineMine/Setup Week 3")]
    public static void SetupWeek3()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(Title, "Play 모드를 끝낸 뒤 다시 실행하세요.", "OK");
            return;
        }

        _created = _reused = _warnings = _missingClips = 0;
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
        var setup = bootstrap != null ? new SerializedObject(bootstrap) : null;
        HubView hub = setup?.FindProperty("_hubView").objectReferenceValue as HubView;
        Canvas canvas = hub != null ? hub.GetComponentInParent<Canvas>(true) : null;
        SerializedProperty table = setup?.FindProperty("_oreTable");
        var regular = new List<OreDataSO>();
        if (table != null)
        {
            for (int i = 0; i < table.arraySize; i++)
            {
                var ore = table.GetArrayElementAtIndex(i).objectReferenceValue as OreDataSO;
                if (ore != null && !ore.IsRareEvent)
                {
                    regular.Add(ore);
                }
            }
        }

        if (regular.Count == 0 || hub == null || canvas == null ||
            setup.FindProperty("_encyclopediaView").objectReferenceValue == null)
        {
            EditorUtility.DisplayDialog(Title,
                "먼저 MineMine → Setup Week 1 Scene과 MineMine → Setup Week 2 UI를 실행하고 일반 광석을 연결하세요.", "OK");
            return;
        }

        EnsureFolder(OreFolder);
        EnsureFolder(ZoneFolder);
        OreDataSO gem = EnsureRareGem();
        OreDataSO[] regularOres = regular.ToArray();
        MineZoneSO stone = EnsureZone("StoneMine", "stone_mine", "Stone Mine", 0, regularOres, gem);
        MineZoneSO crystal = EnsureZone("CrystalMine", "crystal_mine", "Crystal Mine", 50, regularOres, gem);
        SetEmptyArray(setup.FindProperty("_zones"), new[] { stone, crystal });

        AudioService audio = EnsureService<AudioService>(setup, "_audioService");
        ConfigureAudio(audio);
        GameFeelService feel = EnsureService<GameFeelService>(setup, "_gameFeelService");
        EnsureService<DroneController>(setup, "_droneController");
        EnsureService<BombService>(setup, "_bombService");
        EnsureService<RareEventController>(setup, "_rareEventController");

        var flow = setup.FindProperty("_flow").objectReferenceValue as GameFlowController;
        if (flow == null)
        {
            flow = GetOrAdd<GameFlowController>(bootstrap.gameObject);
            SetReference(setup, "_flow", flow);
        }

        Camera camera = Camera.main;
        if (camera == null)
        {
            Warn("Main Camera를 찾을 수 없어 카메라 참조를 비워 둡니다.");
        }
        else
        {
            var feedback = new SerializedObject(feel);
            SetReference(feedback, "_camera", camera);
            feedback.ApplyModifiedPropertiesWithoutUndo();
            var flowSettings = new SerializedObject(flow);
            SetReference(flowSettings, "_miningCamera", camera);
            flowSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        var overlay = setup.FindProperty("_rareEventView").objectReferenceValue as RareEventView;
        SetReference(setup, "_rareEventView", BuildOverlay((RectTransform)canvas.transform, overlay));
        ConfigureHub(hub);
        setup.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            EditorUtility.DisplayDialog(Title, "씬을 저장하지 못했습니다. Game 씬을 확인하세요.", "OK");
            return;
        }

        EditorUtility.DisplayDialog(Title,
            $"에셋·오브젝트 {_created}개 생성, {_reused}개 재사용\n경고 {_warnings}건" +
            (_warnings > 0 ? " (Console 확인)" : "") +
            (_missingClips > 0 ? $"\n오디오 클립 슬롯 {_missingClips}개가 비어 있습니다." : ""), "OK");
    }

    private static OreDataSO EnsureRareGem()
    {
        OreDataSO gem = LoadOrCreate<OreDataSO>(OreFolder + "/OreData_RareGem.asset", out bool created);
        if (!created)
        {
            return gem;
        }

        var sample = AssetDatabase.LoadAssetAtPath<OreDataSO>(OreFolder + "/OreData_Test.asset");
        var so = new SerializedObject(gem);
        so.FindProperty("_id").stringValue = "rare_gem";
        so.FindProperty("_displayName").stringValue = "Rare Gem";
        so.FindProperty("_sprite").objectReferenceValue = sample != null ? sample.Sprite : null;
        so.FindProperty("_maxHp").intValue = 10;
        so.FindProperty("_value").intValue = 25;
        so.FindProperty("_spawnWeight").floatValue = 0f;
        so.FindProperty("_isRareEvent").boolValue = true;
        so.FindProperty("_masteryXpPerLevel").intValue = 5;
        so.FindProperty("_masteryStatType").intValue = (int)MasteryStatType.Luck;
        so.FindProperty("_masteryBonusPerLevel").floatValue = 0.02f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return gem;
    }

    private static MineZoneSO EnsureZone(string suffix, string id, string name, int cost,
        OreDataSO[] regular, OreDataSO gem)
    {
        var zone = LoadOrCreate<MineZoneSO>($"{ZoneFolder}/MineZone_{suffix}.asset", out bool created);
        var so = new SerializedObject(zone);
        if (created)
        {
            so.FindProperty("_zoneId").stringValue = id;
            so.FindProperty("_zoneName").stringValue = name;
            so.FindProperty("_unlockCost").intValue = cost;
        }

        SerializedProperty table = so.FindProperty("_regularOres");
        if (!created && suffix == "StoneMine")
        {
            // 기존 광산에서 희귀 광석만 빼고 나머지 항목의 순서와 가중치는 보존한다.
            for (int i = table.arraySize - 1; i >= 0; i--)
            {
                SerializedProperty entry = table.GetArrayElementAtIndex(i);
                if (entry.objectReferenceValue is OreDataSO ore && ore.IsRareEvent)
                {
                    entry.objectReferenceValue = null;
                    table.DeleteArrayElementAtIndex(i);
                }
            }
        }

        SetEmptyArray(table, regular);
        SetEmptyArray(so.FindProperty("_rareEventOres"), new[] { gem });
        so.ApplyModifiedPropertiesWithoutUndo();
        return zone;
    }

    private static void ConfigureAudio(AudioService audio)
    {
        var so = new SerializedObject(audio);
        SerializedProperty oneShot = so.FindProperty("_oneShotSource");
        SerializedProperty loop = so.FindProperty("_loopSource");
        if (oneShot.objectReferenceValue == null)
        {
            oneShot.objectReferenceValue = EnsureSource(audio, loop.objectReferenceValue, false);
        }

        if (loop.objectReferenceValue == null)
        {
            loop.objectReferenceValue = EnsureSource(audio, oneShot.objectReferenceValue, true);
        }

        SetClip(so, "_impactClip", "sfx_rare_impact.ogg");
        SetClip(so, "_hitClip", "sfx_mine_hit_01.ogg");
        SetClip(so, "_breakClip", "sfx_rock_break_01.ogg");
        SetClip(so, "_jackpotClip", "sfx_coins_burst.ogg");
        SetClip(so, "_rareLoopClip", "sfx_rare_loop_placeholder.mp3");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static AudioSource EnsureSource(AudioService audio, Object other, bool loop)
    {
        foreach (AudioSource existing in audio.GetComponents<AudioSource>())
        {
            if (existing != other && existing.loop == loop && !existing.playOnAwake)
            {
                return existing;
            }
        }

        var source = audio.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        return source;
    }

    private static void SetClip(SerializedObject so, string field, string file)
    {
        SerializedProperty slot = so.FindProperty(field);
        if (slot.objectReferenceValue != null)
        {
            return;
        }

        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + file);
        if (clip == null)
        {
            _missingClips++;
            Warn($"오디오 클립을 찾지 못해 {field} 슬롯을 비워 둡니다. {AudioFolder}{file}");
            return;
        }

        slot.objectReferenceValue = clip;
    }

    private static RareEventView BuildOverlay(RectTransform canvas, RareEventView view)
    {
        if (view == null)
        {
            view = canvas.GetComponentInChildren<RareEventView>(true);
        }

        RectTransform overlay = view != null ? (RectTransform)view.transform :
            EnsureRect(canvas, "RareEventOverlay", Center, Vector2.zero, Vector2.zero, false);
        overlay.SetAsLastSibling();
        view = GetOrAdd<RareEventView>(overlay.gameObject);
        var so = new SerializedObject(view);
        SetReference(so, "_root", overlay.gameObject);

        if (IsEmpty(so, "_dimImage"))
        {
            RectTransform rect = EnsureRect(overlay, "Dim", Center, Vector2.zero, Vector2.zero);
            rect.SetAsFirstSibling();
            SetReference(so, "_dimImage", EnsureImage(rect, new Color32(14, 21, 34, 184), true));
        }

        if (IsEmpty(so, "_oreImage"))
        {
            RectTransform rect = EnsureRect(overlay, "OreImage", Center, Vector2.zero, new(420, 420));
            Image ore = EnsureImage(rect, Color.white, false);
            ore.preserveAspect = true;
            SetReference(so, "_oreImage", ore);
        }

        EnsureLabel(so, "_titleText", overlay, "TitleText", "RARE ORE!", 44, new(0, 323), new(600, 68));
        EnsureLabel(so, "_progressText", overlay, "ProgressText", "0 / 5", 32, new(0, -278), new(400, 50));
        EnsureLabel(so, "_promptText", overlay, "PromptText", "Tap to crack!", 28, new(0, -336), new(600, 50));

        var panel = so.FindProperty("_jackpotPanel").objectReferenceValue as GameObject;
        if (panel == null)
        {
            RectTransform rect = EnsureRect(overlay, "JackpotPanel", Center, Vector2.zero, new(440, 176), false);
            EnsureImage(rect, Surface, false);
            panel = rect.gameObject;
            SetReference(so, "_jackpotPanel", panel);
        }

        EnsureLabel(so, "_jackpotText", (RectTransform)panel.transform, "JackpotText",
            "+50 Gold\n+10 XP", 36, Vector2.zero, new(400, 150));

        if (IsEmpty(so, "_tapButton"))
        {
            RectTransform rect = EnsureRect(overlay, "TapButton", Center, Vector2.zero, Vector2.zero);
            rect.SetAsLastSibling();
            SetReference(so, "_tapButton", EnsureButton(rect, Color.clear));
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    private static void ConfigureHub(HubView hub)
    {
        var so = new SerializedObject(hub);
        // MM-17 Hub v3 이후에는 상단 광산 버튼이 없어 이 보정을 건너뛴다.
        if (so.FindProperty("_zoneButton") == null)
        {
            return;
        }

        var root = so.FindProperty("_root").objectReferenceValue as GameObject;
        Transform parent = root != null ? root.transform : hub.transform;
        Transform header = parent.Find("Header");
        var zone = so.FindProperty("_zoneButton").objectReferenceValue as Button;
        if (zone == null)
        {
            // 2주차 헤더의 플레이어 레벨과 Enter Mine 사이를 사용한다.
            RectTransform rect = EnsureRect(header != null ? header : parent, "ZoneButton",
                new(1f, 1f), new(-430, -56), new(260, 64));
            zone = EnsureButton(rect, ButtonColor);
            SetReference(so, "_zoneButton", zone);
        }

        EnsureLabel(so, "_zoneText", (RectTransform)zone.transform, "ZoneText", "Zone: -",
            20, Vector2.zero, new(252, 60));
        so.ApplyModifiedPropertiesWithoutUndo();

        Transform skills = parent.Find("SkillsPanel");
        if (skills == null)
        {
            Warn("SkillsPanel이 없어 기존 스킬 버튼 보정을 건너뜁니다.");
            return;
        }

        foreach (Transform child in skills)
        {
            if (child is not RectTransform rect || !child.name.StartsWith("SkillNode", StringComparison.Ordinal) ||
                !int.TryParse(child.name.Substring("SkillNode".Length), out _) ||
                rect.sizeDelta.x != 150f || !rect.TryGetComponent<Button>(out _))
            {
                continue;
            }

            // 2주차 기본 폭만 보정해 사용자가 직접 바꾼 버튼은 그대로 둔다.
            rect.sizeDelta = new Vector2(168f, 64f);
            Text label = rect.GetComponentInChildren<Text>(true);
            if (label == null)
            {
                continue;
            }

            if (Mathf.Approximately(label.rectTransform.sizeDelta.x, 150f))
            {
                label.rectTransform.sizeDelta = rect.sizeDelta;
            }

            label.fontSize = 12;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = 12;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }

    private static RectTransform EnsureRect(Transform parent, string name, Vector2 anchor, Vector2 position,
        Vector2 size, bool active = true)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            _reused++;
            return (RectTransform)existing;
        }

        _created++;
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        if (size == Vector2.zero)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        else
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        rect.gameObject.SetActive(active);
        return rect;
    }

    private static void EnsureLabel(SerializedObject so, string field, RectTransform parent, string name,
        string label, int fontSize, Vector2 position, Vector2 size)
    {
        if (!IsEmpty(so, field))
        {
            return;
        }

        RectTransform rect = EnsureRect(parent, name, Center, position, size);
        if (!rect.TryGetComponent(out Text text))
        {
            text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.text = label;
        }

        SetReference(so, field, text);
    }

    private static Image EnsureImage(RectTransform rect, Color color, bool raycast)
    {
        if (!rect.TryGetComponent(out Image image))
        {
            image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
        }

        return image;
    }

    private static Button EnsureButton(RectTransform rect, Color color)
    {
        Image image = EnsureImage(rect, color, true);
        Button button = GetOrAdd<Button>(rect.gameObject);
        if (button.targetGraphic == null)
        {
            button.targetGraphic = image;
        }

        return button;
    }

    private static T EnsureService<T>(SerializedObject setup, string field) where T : Component
    {
        Transform root = ((GameBootstrap)setup.targetObject).transform;
        T service = setup.FindProperty(field).objectReferenceValue as T;
        if (service == null)
        {
            service = FindInScene<T>(root.gameObject.scene);
        }

        if (service == null)
        {
            string name = typeof(T).Name;
            Transform child = root.Find(name);
            if (child == null)
            {
                child = new GameObject(name).transform;
                child.SetParent(root, false);
                _created++;
            }

            service = GetOrAdd<T>(child.gameObject);
        }
        else
        {
            _reused++;
        }

        SetReference(setup, field, service);
        return service;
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

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        return target.TryGetComponent(out T component) ? component : target.AddComponent<T>();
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

    private static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        created = asset == null;
        if (created)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                throw new InvalidOperationException($"다른 형식의 에셋이 있어 덮어쓸 수 없습니다. {path}");
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            _created++;
        }
        else
        {
            _reused++;
        }

        return asset;
    }

    private static bool IsEmpty(SerializedObject so, string field)
    {
        return so.FindProperty(field).objectReferenceValue == null;
    }

    private static void SetReference(SerializedObject so, string field, Object value)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property.objectReferenceValue == null)
        {
            property.objectReferenceValue = value;
        }
    }

    private static void SetEmptyArray(SerializedProperty array, Object[] values)
    {
        if (array.arraySize != 0)
        {
            return;
        }

        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static void Warn(string message)
    {
        _warnings++;
        Debug.LogWarning(message);
    }
}
