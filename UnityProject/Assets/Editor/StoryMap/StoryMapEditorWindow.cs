using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Edits a StoryMapAsset on a picture of the map: drag stages, route bends and terrain points, edit stories and
/// layers in the side panel, and see the same warnings the validation tests give, as you go.
/// Open it from Tools > Story Map Editor or by double-clicking a story map asset.
/// </summary>
public sealed class StoryMapEditorWindow : EditorWindow
{
    const string UxmlPath = "Assets/Editor/StoryMap/StoryMapEditorWindow.uxml";
    const string DefaultFolder = "Assets/Data/StoryMaps";

    // Kept across recompiles: CreateGUI rebuilds the window around it.
    [SerializeField] StoryMapAsset m_Map;

    SerializedObject m_Object;
    StoryMapEditorCanvas m_Canvas;
    VisualElement m_Frame;
    ObjectField m_MapField;
    Label m_IssueCount;
    Label m_Empty;
    VisualElement m_Issues;
    VisualElement m_MapSettings;
    ListView m_StageList;
    ListView m_LayerList;
    VisualElement m_StageDetail;
    VisualElement m_LayerDetail;
    VisualElement m_TrackedBy;

    public StoryMapAsset Map => m_Map;
    public StoryMapEditorCanvas Canvas => m_Canvas;
    public List<StoryMapIssue> Issues { get; private set; } = new List<StoryMapIssue>();
    public int SelectedStage => m_Canvas?.SelectedStage ?? -1;
    public int SelectedLayer => m_Canvas?.SelectedLayer ?? -1;

    [MenuItem("Tools/Story Map Editor")]
    public static StoryMapEditorWindow Open()
    {
        var window = GetWindow<StoryMapEditorWindow>();
        window.titleContent = new GUIContent("Story Map Editor");
        window.minSize = new Vector2(900, 480);
        return window;
    }

    public static StoryMapEditorWindow Open(StoryMapAsset map)
    {
        var window = Open();
        window.SetMap(map);
        return window;
    }

    [OnOpenAsset]
    static bool OnOpenAsset(EntityId entityId, int line)
    {
        if (EditorUtility.EntityIdToObject(entityId) is not StoryMapAsset map)
            return false;
        Open(map);
        return true;
    }

    void OnEnable() => Undo.undoRedoPerformed += OnUndoRedo;
    void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

    void CreateGUI()
    {
        AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath).CloneTree(rootVisualElement);
        var root = rootVisualElement;
        root.style.flexGrow = 1;
        root.Q("sme-root").style.flexGrow = 1;
        m_Frame = root.Q("canvas-frame");
        m_Empty = root.Q<Label>("empty-message");
        m_MapField = root.Q<ObjectField>("map-field");
        m_IssueCount = root.Q<Label>("issue-count");
        m_Issues = root.Q("issues");
        m_MapSettings = root.Q("map-settings");
        m_StageList = root.Q<ListView>("stage-list");
        m_LayerList = root.Q<ListView>("layer-list");
        m_StageDetail = root.Q("stage-detail");
        m_LayerDetail = root.Q("layer-detail");

        m_Canvas = new StoryMapEditorCanvas();
        m_Frame.Add(m_Canvas);
        m_Frame.RegisterCallback<GeometryChangedEvent>(_ => FitCanvas());
        m_Canvas.StageSelected += SelectStage;
        m_Canvas.PointSelected += _ => m_Canvas.Rebuild();

        m_MapField.objectType = typeof(StoryMapAsset);
        m_MapField.RegisterValueChangedCallback(evt => SetMap(evt.newValue as StoryMapAsset));
        root.Q<ToolbarButton>("new-map").clicked += CreateMapWithDialog;
        root.Q<Button>("point-delete").clicked += () =>
        {
            if (m_Canvas.SelectedLayer >= 0 && m_Canvas.SelectedPoint >= 0)
                m_Canvas.DeletePoint(m_Canvas.SelectedLayer, m_Canvas.SelectedPoint);
        };
        root.Q<Button>("layer-deselect").clicked += () => m_LayerList.ClearSelection();

        SetUpList(m_StageList, i => StageLabel(i), OnStageSelectionChanged, OnStagesAdded);
        SetUpList(m_LayerList, i => LayerLabel(i), OnLayerSelectionChanged, OnLayersAdded);
        // Layer rows also show the layer's color.
        m_LayerList.makeItem = () =>
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("sme-layer-row");
            var swatch = new VisualElement { name = "swatch", pickingMode = PickingMode.Ignore };
            swatch.AddToClassList("sme-swatch");
            row.Add(swatch);
            row.Add(new Label { name = "label", pickingMode = PickingMode.Ignore });
            return row;
        };
        m_LayerList.bindItem = (element, index) =>
        {
            element.Q<Label>("label").text = LayerLabel(index);
            if (m_Map != null && index < m_Map.terrain.Count)
                element.Q("swatch").style.backgroundColor = m_Map.terrain[index].color;
        };

        SetMap(m_Map);
    }

    static void SetUpList(ListView list, System.Func<int, string> label, System.Action selectionChanged,
        System.Action<IEnumerable<int>> added)
    {
        list.makeItem = () => new Label { pickingMode = PickingMode.Ignore };
        list.bindItem = (element, index) => ((Label)element).text = label(index);
        list.selectionType = SelectionType.Single;
        // The bound list would also show an editable array size; + and − are enough.
        list.showBoundCollectionSize = false;
        list.selectionChanged += _ => selectionChanged();
        list.itemsAdded += added;
    }

    /// <summary>Shows a map (an asset, or an in-memory one in tests). Every edit goes through its SerializedObject.</summary>
    public void SetMap(StoryMapAsset map)
    {
        m_Map = map;
        if (m_Canvas == null)
            return;
        m_MapField.SetValueWithoutNotify(map);
        if (m_TrackedBy != null)
            m_TrackedBy.Unbind();
        m_MapSettings.Clear();
        m_StageDetail.Clear();
        m_LayerDetail.Clear();
        m_Canvas.SelectedStage = -1;
        m_Canvas.SelectedLayer = -1;
        m_Canvas.SelectedPoint = -1;
        m_Object = map != null ? new SerializedObject(map) : null;
        m_Empty.style.display = map == null ? DisplayStyle.Flex : DisplayStyle.None;
        m_Canvas.style.display = map == null ? DisplayStyle.None : DisplayStyle.Flex;
        m_Canvas.SetTarget(m_Object);
        if (m_Object == null)
        {
            m_StageList.Unbind();
            m_LayerList.Unbind();
            RefreshIssues();
            return;
        }

        foreach (var (name, label) in new[] { ("partLabel", "部の名前"), ("title", "タイトル"), ("seaColor", "海の色"), ("speakers", "話す人と色") })
            m_MapSettings.Add(new PropertyField(m_Object.FindProperty(name), label));
        m_MapSettings.Bind(m_Object);
        m_StageList.BindProperty(m_Object.FindProperty("stages"));
        m_LayerList.BindProperty(m_Object.FindProperty("terrain"));
        // One path for every change (canvas, side panel, Undo): refresh the canvas, the lists and the warnings.
        m_TrackedBy = m_MapSettings;
        m_MapSettings.TrackSerializedObjectValue(m_Object, _ => OnDataChanged());
        OnDataChanged();
        FitCanvas();
    }

    void OnUndoRedo()
    {
        if (m_Object == null || m_Object.targetObject == null)
            return;
        m_Object.Update();
        OnDataChanged();
    }

    void OnDataChanged()
    {
        if (m_Object == null || m_Map == null)
            return;
        m_Object.Update();
        if (m_Canvas.SelectedStage >= m_Map.stages.Count)
            m_Canvas.SelectedStage = m_Map.stages.Count - 1;
        if (m_Canvas.SelectedLayer >= m_Map.terrain.Count)
            m_Canvas.SelectedLayer = -1;
        if (m_Canvas.SelectedLayer >= 0 && m_Canvas.SelectedPoint >= m_Map.terrain[m_Canvas.SelectedLayer].points.Count)
            m_Canvas.SelectedPoint = -1;
        RefreshIssues();
        m_Canvas.Rebuild();
        m_StageList.RefreshItems();
        m_LayerList.RefreshItems();
    }

    void RefreshIssues()
    {
        Issues = m_Map != null ? StoryMapValidator.Validate(m_Map) : new List<StoryMapIssue>();
        m_Canvas.StagesWithIssues.Clear();
        foreach (var issue in Issues)
            if (issue.StageIndex >= 0)
                m_Canvas.StagesWithIssues.Add(issue.StageIndex);
        m_Issues.Clear();
        m_IssueCount.text = m_Map == null ? "" : Issues.Count == 0 ? "問題なし" : $"問題 {Issues.Count} 件";
        m_IssueCount.EnableInClassList("sme-issue-count--ok", Issues.Count == 0);
        m_IssueCount.EnableInClassList("sme-issue-count--bad", Issues.Count > 0);
        if (m_Map == null)
            return;
        if (Issues.Count == 0)
        {
            var ok = new Label("問題はありません（ゲームのテストも通ります）");
            ok.AddToClassList("sme-issue-ok");
            m_Issues.Add(ok);
            return;
        }
        foreach (var issue in Issues)
        {
            var stage = issue.StageIndex;
            // Clicking a warning about a stage selects that stage.
            var button = new Button(() => { if (stage >= 0) SelectStage(stage); }) { text = issue.Message };
            button.AddToClassList("sme-issue");
            m_Issues.Add(button);
        }
    }

    // ---- Selection ----

    public void SelectStage(int index)
    {
        if (m_StageList.selectedIndex != index)
            m_StageList.SetSelection(index);
        else
            OnStageSelectionChanged();
    }

    public void SelectLayer(int index) => m_LayerList.SetSelection(index);

    void OnStageSelectionChanged()
    {
        var index = m_StageList.selectedIndex;
        m_Canvas.SelectedStage = index;
        m_StageDetail.Clear();
        if (m_Object != null && index >= 0 && index < m_Map.stages.Count)
        {
            var property = m_Object.FindProperty("stages").GetArrayElementAtIndex(index);
            property.isExpanded = true;
            property.FindPropertyRelative("lines").isExpanded = true;
            AddFields(m_StageDetail, $"ステージ {index + 1} の詳細", property,
                ("title", "名前"), ("position", "位置（0〜1）"), ("routeBend", "道の曲がり具合"), ("routeStyle", "道の種類"), ("lines", "物語"));
        }
        m_Canvas.Rebuild();
    }

    void OnLayerSelectionChanged()
    {
        var index = m_LayerList.selectedIndex;
        m_Canvas.SelectedLayer = index;
        m_Canvas.SelectedPoint = -1;
        m_LayerDetail.Clear();
        if (m_Object != null && index >= 0 && index < m_Map.terrain.Count)
        {
            var property = m_Object.FindProperty("terrain").GetArrayElementAtIndex(index);
            property.isExpanded = true;
            AddFields(m_LayerDetail, $"レイヤー {index + 1} の設定", property,
                ("kind", "種類"), ("color", "色"), ("size", "大きさ"), ("points", "点（0〜1）"));
        }
        m_Canvas.Rebuild();
    }

    // The fields of one stage or layer, with Japanese labels, bound to the map.
    void AddFields(VisualElement container, string heading, SerializedProperty property, params (string name, string label)[] fields)
    {
        var title = new Label(heading);
        title.AddToClassList("sme-detail__heading");
        container.Add(title);
        foreach (var (name, label) in fields)
            container.Add(new PropertyField(property.FindPropertyRelative(name), label));
        container.Bind(m_Object);
    }

    public static string KindLabel(StoryTerrainKind kind) => kind switch
    {
        StoryTerrainKind.Land => "陸",
        StoryTerrainKind.Area => "エリア",
        StoryTerrainKind.River => "川",
        StoryTerrainKind.Trees => "木",
        StoryTerrainKind.Peaks => "山",
        _ => kind.ToString(),
    };

    string StageLabel(int index) =>
        m_Map != null && index < m_Map.stages.Count ? $"{index + 1}. {m_Map.stages[index].title}" : "";

    string LayerLabel(int index)
    {
        if (m_Map == null || index >= m_Map.terrain.Count)
            return "";
        var layer = m_Map.terrain[index];
        return $"{index + 1}. {KindLabel(layer.kind)}（{layer.points.Count} 点）";
    }

    // ---- New items ----

    // The list's + copies the last element; a new stage starts empty, a little to the right of the last one.
    void OnStagesAdded(IEnumerable<int> indices)
    {
        m_Object.Update();
        var stages = m_Object.FindProperty("stages");
        foreach (var index in indices)
        {
            var stage = stages.GetArrayElementAtIndex(index);
            stage.FindPropertyRelative("title").stringValue = "新しいステージ";
            var position = stage.FindPropertyRelative("position");
            position.vector2Value = new Vector2(Mathf.Clamp(position.vector2Value.x + 0.1f, 0.06f, 0.94f), position.vector2Value.y);
            stage.FindPropertyRelative("routeBend").floatValue = 0.15f;
            var lines = stage.FindPropertyRelative("lines");
            lines.ClearArray();
            lines.InsertArrayElementAtIndex(0);
            lines.GetArrayElementAtIndex(0).FindPropertyRelative("speaker").stringValue = "";
            lines.GetArrayElementAtIndex(0).FindPropertyRelative("text").stringValue = "ここに物語を書きます。";
        }
        m_Object.ApplyModifiedProperties();
        SelectStage(indices.Last());
    }

    // A new layer is a small area in the middle of the map, ready to be shaped.
    void OnLayersAdded(IEnumerable<int> indices)
    {
        m_Object.Update();
        var terrain = m_Object.FindProperty("terrain");
        foreach (var index in indices)
        {
            var layer = terrain.GetArrayElementAtIndex(index);
            layer.FindPropertyRelative("kind").enumValueIndex = (int)StoryTerrainKind.Area;
            layer.FindPropertyRelative("color").colorValue = new Color(0.47f, 0.40f, 0.26f);
            layer.FindPropertyRelative("size").floatValue = 1f;
            var points = layer.FindPropertyRelative("points");
            points.ClearArray();
            var corners = new[] { new Vector2(0.45f, 0.42f), new Vector2(0.55f, 0.42f), new Vector2(0.55f, 0.58f), new Vector2(0.45f, 0.58f) };
            for (var i = 0; i < corners.Length; i++)
            {
                points.InsertArrayElementAtIndex(i);
                points.GetArrayElementAtIndex(i).vector2Value = corners[i];
            }
        }
        m_Object.ApplyModifiedProperties();
        SelectLayer(indices.Last());
    }

    void CreateMapWithDialog()
    {
        var path = EditorUtility.SaveFilePanelInProject("新規ストーリーマップ", "NewStoryMap", "asset",
            "保存先を選んでください。作ったマップはカタログに追加され、ゲームに表示されます。", DefaultFolder);
        if (!string.IsNullOrEmpty(path))
            SetMap(CreateMap(path));
    }

    /// <summary>
    /// Creates a valid starter map (one island, two stages, placeholder lines) at the path and adds it to the
    /// project's StoryMapCatalog, so the game shows it as the next part.
    /// </summary>
    public static StoryMapAsset CreateMap(string path)
    {
        var catalog = FindCatalog();
        var map = CreateTemplate($"第{(catalog != null ? catalog.Maps.Count : 0) + 1}部");
        AssetDatabase.CreateAsset(map, path);
        if (catalog != null)
        {
            Undo.RecordObject(catalog, "ストーリーマップを追加");
            catalog.Maps.Add(map);
            EditorUtility.SetDirty(catalog);
        }
        AssetDatabase.SaveAssets();
        return map;
    }

    /// <summary>A valid starter map in memory: one island, two stages and placeholder lines.</summary>
    public static StoryMapAsset CreateTemplate(string partLabel)
    {
        var map = CreateInstance<StoryMapAsset>();
        map.partLabel = partLabel;
        map.title = "新しいマップ";
        var island = new StoryTerrainLayer { kind = StoryTerrainKind.Land, color = new Color(0.20f, 0.29f, 0.22f) };
        for (var i = 0; i < 10; i++)
        {
            var angle = i / 10f * Mathf.PI * 2f;
            island.points.Add(new Vector2(0.5f + Mathf.Cos(angle) * 0.4f, 0.5f + Mathf.Sin(angle) * 0.36f));
        }
        map.terrain.Add(island);
        map.speakers.Add(new StorySpeaker { name = "リオ", color = new Color(0.24f, 0.50f, 0.84f) });
        map.speakers.Add(new StorySpeaker { name = "ミナ", color = new Color(0.84f, 0.35f, 0.56f) });
        for (var i = 0; i < 2; i++)
        {
            var stage = new StoryStageEntry { title = $"ステージ {i + 1}", position = new Vector2(0.3f + i * 0.4f, 0.5f), routeBend = 0.15f };
            stage.lines.Add(new StoryLineEntry { speaker = "", text = "ここに物語を書きます。" });
            map.stages.Add(stage);
        }
        return map;
    }

    public static StoryMapCatalog FindCatalog() =>
        AssetDatabase.FindAssets("t:" + nameof(StoryMapCatalog))
            .Select(g => AssetDatabase.LoadAssetAtPath<StoryMapCatalog>(AssetDatabase.GUIDToAssetPath(g)))
            .FirstOrDefault();

    // ---- Layout ----

    // The canvas keeps the game's reference size, so roads, coasts and icons keep their real proportions;
    // it is scaled to fit the frame and centred.
    void FitCanvas()
    {
        if (m_Canvas == null)
            return;
        var frame = m_Frame.contentRect;
        if (frame.width <= 0f || frame.height <= 0f)
            return;
        var size = StoryMapEditorCanvas.Size;
        var scale = Mathf.Min(frame.width / size.x, frame.height / size.y) * 0.98f;
        m_Canvas.style.scale = new Scale(new Vector3(scale, scale, 1f));
        m_Canvas.style.left = (frame.width - size.x * scale) * 0.5f;
        m_Canvas.style.top = (frame.height - size.y * scale) * 0.5f;
        if (!Mathf.Approximately(m_Canvas.ViewScale, scale))
        {
            m_Canvas.ViewScale = scale;
            m_Canvas.Rebuild();
        }
    }
}

/// <summary>Adds an "open in the editor" button above a story map's usual inspector.</summary>
[CustomEditor(typeof(StoryMapAsset))]
public sealed class StoryMapAssetInspector : Editor
{
    public override VisualElement CreateInspectorGUI()
    {
        var root = new VisualElement();
        var open = new Button(() => StoryMapEditorWindow.Open((StoryMapAsset)target)) { text = "Story Map Editor で開く" };
        open.style.height = 28;
        open.style.marginBottom = 8;
        root.Add(open);
        InspectorElement.FillDefaultInspector(root, serializedObject, this);
        return root;
    }
}
