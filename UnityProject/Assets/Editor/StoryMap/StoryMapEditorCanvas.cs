using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The Story Map Editor's map: the game's own background and route elements at the game's reference size,
/// scaled to fit, with handles on top. Every edit goes through one SerializedObject (so Undo and the side
/// panel see it), and each drag is one Undo step.
/// The canvas takes all pointer input itself and hit-tests the handles, so it can rebuild them mid-drag.
/// </summary>
public sealed class StoryMapEditorCanvas : VisualElement
{
    public static readonly Vector2 Size = StoryMapValidator.MapSize;
    /// <summary>How close the pointer must be to a handle, in screen pixels.</summary>
    public const float GrabRadius = 12f;
    const float StageRadius = 46f;

    enum Drag { None, Stage, Bend, Point }

    readonly StoryMapBackground m_Background = new StoryMapBackground { name = "editor-background" };
    readonly VisualElement m_RouteLayer = new VisualElement { name = "route-layer", pickingMode = PickingMode.Ignore };
    readonly VisualElement m_Outline = new VisualElement { name = "layer-outline", pickingMode = PickingMode.Ignore };
    readonly VisualElement m_HandleLayer = new VisualElement { name = "handle-layer", pickingMode = PickingMode.Ignore };

    SerializedObject m_Object;
    Drag m_Drag;
    int m_DragIndex = -1;
    int m_UndoGroup;
    Vector2 m_DragOffset;

    public StoryMapEditorCanvas()
    {
        name = "story-map-canvas";
        AddToClassList("sme-canvas");
        style.width = Size.x;
        style.height = Size.y;
        foreach (var layer in new[] { m_Background, m_RouteLayer, m_Outline, m_HandleLayer })
        {
            layer.AddToClassList("sme-canvas__layer");
            Add(layer);
        }
        m_Outline.generateVisualContent += DrawOutline;
        RegisterCallback<PointerDownEvent>(OnPointerDown);
        RegisterCallback<PointerMoveEvent>(OnPointerMove);
        RegisterCallback<PointerUpEvent>(OnPointerUp);
        RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag());
        RegisterCallback<KeyDownEvent>(OnKeyDown);
        focusable = true;
    }

    /// <summary>Raised when a stage is pressed on the map.</summary>
    public event Action<int> StageSelected;
    /// <summary>Raised when a terrain point is pressed or added on the map.</summary>
    public event Action<int> PointSelected;

    public StoryMapAsset Map => m_Object?.targetObject as StoryMapAsset;
    public int SelectedStage { get; set; } = -1;
    public int SelectedLayer { get; set; } = -1;
    public int SelectedPoint { get; set; } = -1;
    /// <summary>The canvas's on-screen scale, set by the window as it fits the canvas to its frame.</summary>
    public float ViewScale { get; set; } = 1f;
    /// <summary>Stages with a validation issue get a red ring.</summary>
    public HashSet<int> StagesWithIssues { get; } = new HashSet<int>();

    public void SetTarget(SerializedObject serializedObject)
    {
        m_Object = serializedObject;
        Rebuild();
    }

    /// <summary>Rebuilds the routes and handles from the data. Cheap enough to call on every change.</summary>
    public void Rebuild()
    {
        m_RouteLayer.Clear();
        m_HandleLayer.Clear();
        var map = Map;
        m_Background.Map = map;
        m_Background.MarkDirtyRepaint();
        m_Outline.MarkDirtyRepaint();
        if (map == null)
            return;

        for (var i = 1; i < map.stages.Count; i++)
        {
            var route = new StoryPathLine
            {
                From = map.stages[i - 1].position,
                To = map.stages[i].position,
                Bend = map.stages[i].routeBend,
                Dashed = map.stages[i].routeStyle == StoryRouteStyle.SeaRoute,
                Progress = 1f,
            };
            // The game sizes routes with its own USS, which the Editor doesn't load: fill the layer inline.
            route.style.position = Position.Absolute;
            route.style.left = 0;
            route.style.top = 0;
            route.style.right = 0;
            route.style.bottom = 0;
            m_RouteLayer.Add(route);
            // The bend handle sits halfway along the route into stage i.
            var bend = Handle("sme-bend", BendHandlePosition(map, i), 18f);
            bend.name = "bend-" + i;
            bend.EnableInClassList("sme-bend--selected", i == SelectedStage);
        }

        if (SelectedLayer >= 0 && SelectedLayer < map.terrain.Count)
        {
            var points = map.terrain[SelectedLayer].points;
            for (var i = 0; i < points.Count; i++)
            {
                var point = Handle("sme-point", ToLocal(points[i]), 14f / ViewScale);
                point.name = "point-" + i;
                point.EnableInClassList("sme-point--selected", i == SelectedPoint);
            }
        }

        for (var i = 0; i < map.stages.Count; i++)
        {
            var stage = Handle("sme-stage", ToLocal(map.stages[i].position), StageRadius * 2f);
            stage.name = "stage-handle-" + i;
            stage.EnableInClassList("sme-stage--selected", i == SelectedStage);
            stage.EnableInClassList("sme-stage--issue", StagesWithIssues.Contains(i));
            var number = new Label((i + 1).ToString()) { pickingMode = PickingMode.Ignore };
            number.AddToClassList("sme-stage__number");
            stage.Add(number);
            var title = new Label(map.stages[i].title) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("sme-stage__title");
            stage.Add(title);
        }
    }

    VisualElement Handle(string className, Vector2 center, float size)
    {
        var handle = new VisualElement { pickingMode = PickingMode.Ignore };
        handle.AddToClassList(className);
        handle.style.left = center.x - size * 0.5f;
        handle.style.top = center.y - size * 0.5f;
        handle.style.width = size;
        handle.style.height = size;
        m_HandleLayer.Add(handle);
        return handle;
    }

    public static Vector2 ToLocal(Vector2 normalized) => Vector2.Scale(normalized, Size);
    public static Vector2 ToNormalized(Vector2 local) => new Vector2(local.x / Size.x, local.y / Size.y);

    public static Vector2 BendHandlePosition(StoryMapAsset map, int stage) =>
        StoryPathLine.Midpoint(ToLocal(map.stages[stage - 1].position), ToLocal(map.stages[stage].position), map.stages[stage].routeBend);

    // ---- Input ----

    void OnPointerDown(PointerDownEvent evt)
    {
        if (evt.button != 0 || Map == null)
            return;
        Focus();
        var local = (Vector2)evt.localPosition;
        var map = Map;
        var grab = GrabRadius / ViewScale;

        // Stages first, then the selected layer's points, then the bend handles.
        for (var i = map.stages.Count - 1; i >= 0; i--)
        {
            var center = ToLocal(map.stages[i].position);
            if (Vector2.Distance(local, center) <= StageRadius)
            {
                SelectedStage = i;
                StageSelected?.Invoke(i);
                BeginDrag(evt, Drag.Stage, i, center - local, "ステージを移動");
                return;
            }
        }
        if (SelectedLayer >= 0 && SelectedLayer < map.terrain.Count)
        {
            var points = map.terrain[SelectedLayer].points;
            for (var i = points.Count - 1; i >= 0; i--)
            {
                var center = ToLocal(points[i]);
                if (Vector2.Distance(local, center) <= grab)
                {
                    SelectedPoint = i;
                    PointSelected?.Invoke(i);
                    BeginDrag(evt, Drag.Point, i, center - local, "地形の点を移動");
                    return;
                }
            }
        }
        for (var i = 1; i < map.stages.Count; i++)
        {
            if (Vector2.Distance(local, BendHandlePosition(map, i)) <= grab)
            {
                SelectedStage = i;
                StageSelected?.Invoke(i);
                BeginDrag(evt, Drag.Bend, i, Vector2.zero, "道の曲がり具合を変更");
                return;
            }
        }
        // A double click on empty map adds a point to the selected layer.
        if (evt.clickCount == 2 && SelectedLayer >= 0 && SelectedLayer < map.terrain.Count)
        {
            InsertPoint(SelectedLayer, ToNormalized(local));
            evt.StopPropagation();
        }
    }

    void BeginDrag(PointerDownEvent evt, Drag drag, int index, Vector2 offset, string undoName)
    {
        m_Drag = drag;
        m_DragIndex = index;
        m_DragOffset = offset;
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(undoName);
        m_UndoGroup = Undo.GetCurrentGroup();
        this.CapturePointer(evt.pointerId);
        Rebuild();
        evt.StopPropagation();
    }

    void OnPointerMove(PointerMoveEvent evt)
    {
        if (m_Drag == Drag.None || !this.HasPointerCapture(evt.pointerId))
            return;
        var local = (Vector2)evt.localPosition + m_DragOffset;
        local = new Vector2(Mathf.Clamp(local.x, 0f, Size.x), Mathf.Clamp(local.y, 0f, Size.y));
        m_Object.Update();
        switch (m_Drag)
        {
            case Drag.Stage:
                StageProperty(m_DragIndex).FindPropertyRelative("position").vector2Value = ToNormalized(local);
                break;
            case Drag.Point:
                PointsProperty(SelectedLayer).GetArrayElementAtIndex(m_DragIndex).vector2Value = ToNormalized(local);
                break;
            case Drag.Bend:
                var map = Map;
                var bend = StoryPathLine.BendThrough(ToLocal(map.stages[m_DragIndex - 1].position), ToLocal(map.stages[m_DragIndex].position), local);
                StageProperty(m_DragIndex).FindPropertyRelative("routeBend").floatValue = Mathf.Round(Mathf.Clamp(bend, -0.6f, 0.6f) * 100f) / 100f;
                break;
        }
        m_Object.ApplyModifiedProperties();
        Rebuild();
        evt.StopPropagation();
    }

    void OnPointerUp(PointerUpEvent evt)
    {
        if (m_Drag == Drag.None || !this.HasPointerCapture(evt.pointerId))
            return;
        this.ReleasePointer(evt.pointerId);
        EndDrag();
        evt.StopPropagation();
    }

    void EndDrag()
    {
        if (m_Drag == Drag.None)
            return;
        m_Drag = Drag.None;
        m_DragIndex = -1;
        // The whole drag is one Undo step.
        Undo.CollapseUndoOperations(m_UndoGroup);
    }

    void OnKeyDown(KeyDownEvent evt)
    {
        if ((evt.keyCode == KeyCode.Delete || evt.keyCode == KeyCode.Backspace) && SelectedLayer >= 0 && SelectedPoint >= 0)
        {
            DeletePoint(SelectedLayer, SelectedPoint);
            evt.StopPropagation();
        }
    }

    // ---- Terrain point edits (also used by the window's buttons and the tests) ----

    /// <summary>Adds a point to a layer: into the nearest edge for a shape or line, at the end for trees and peaks.</summary>
    public int InsertPoint(int layer, Vector2 normalized)
    {
        var map = Map;
        var data = map.terrain[layer];
        var index = data.points.Count;
        if (data.points.Count >= 2 && (data.kind == StoryTerrainKind.Land || data.kind == StoryTerrainKind.Area || data.kind == StoryTerrainKind.River))
        {
            var closed = data.kind != StoryTerrainKind.River;
            var p = ToLocal(normalized);
            var best = float.MaxValue;
            var edges = closed ? data.points.Count : data.points.Count - 1;
            for (var i = 0; i < edges; i++)
            {
                var a = ToLocal(data.points[i]);
                var b = ToLocal(data.points[(i + 1) % data.points.Count]);
                var distance = DistanceToSegment(p, a, b);
                if (distance < best)
                {
                    best = distance;
                    index = i + 1;
                }
            }
        }
        Undo.SetCurrentGroupName("地形の点を追加");
        m_Object.Update();
        var points = PointsProperty(layer);
        points.InsertArrayElementAtIndex(index);
        points.GetArrayElementAtIndex(index).vector2Value = normalized;
        m_Object.ApplyModifiedProperties();
        SelectedPoint = index;
        PointSelected?.Invoke(index);
        Rebuild();
        return index;
    }

    public void DeletePoint(int layer, int index)
    {
        Undo.SetCurrentGroupName("地形の点を削除");
        m_Object.Update();
        var points = PointsProperty(layer);
        if (index < 0 || index >= points.arraySize)
            return;
        points.DeleteArrayElementAtIndex(index);
        m_Object.ApplyModifiedProperties();
        SelectedPoint = Mathf.Min(index, points.arraySize - 1);
        Rebuild();
    }

    SerializedProperty StageProperty(int index) => m_Object.FindProperty("stages").GetArrayElementAtIndex(index);
    SerializedProperty PointsProperty(int layer) => m_Object.FindProperty("terrain").GetArrayElementAtIndex(layer).FindPropertyRelative("points");

    static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    // The selected layer's points joined by straight lines: the coast is smoothed, so it doesn't pass through them.
    void DrawOutline(MeshGenerationContext context)
    {
        var map = Map;
        if (map == null || SelectedLayer < 0 || SelectedLayer >= map.terrain.Count)
            return;
        var layer = map.terrain[SelectedLayer];
        if (layer.points.Count < 2 || layer.kind == StoryTerrainKind.Trees || layer.kind == StoryTerrainKind.Peaks)
            return;
        var p = context.painter2D;
        p.strokeColor = new Color(1f, 1f, 1f, 0.55f);
        p.lineWidth = 1.5f / ViewScale;
        p.BeginPath();
        p.MoveTo(ToLocal(layer.points[0]));
        for (var i = 1; i < layer.points.Count; i++)
            p.LineTo(ToLocal(layer.points[i]));
        if (layer.kind != StoryTerrainKind.River)
            p.LineTo(ToLocal(layer.points[0]));
        p.Stroke();
    }
}
