using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Draws a <see cref="StoryMapAsset"/>'s terrain with Painter2D: a faint grid on the sea, then each terrain
/// layer in order. Everything is in 0–1 coordinates, like the stage icons, so it scales with the element.
/// </summary>
[UxmlElement]
public partial class StoryMapBackground : VisualElement
{
    public const string UssClassName = "story-map-background";

    StoryMapAsset m_Map;

    public StoryMapBackground()
    {
        AddToClassList(UssClassName);
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Draw;
    }

    float m_StrokeScale = 1f;
    /// <summary>Scales the fixed-width strokes (coast, rivers): the story map widens them as it zooms in, like the land.</summary>
    public float StrokeScale { get => m_StrokeScale; set { if (Mathf.Approximately(value, m_StrokeScale)) return; m_StrokeScale = value; MarkDirtyRepaint(); } }

    public StoryMapAsset Map
    {
        get => m_Map;
        set
        {
            m_Map = value;
            style.backgroundColor = value != null ? value.seaColor : StyleKeyword.Null;
            MarkDirtyRepaint();
        }
    }

    void Draw(MeshGenerationContext context)
    {
        var rect = contentRect;
        if (m_Map == null || rect.width <= 0f || rect.height <= 0f)
            return;
        var p = context.painter2D;
        Vector2 At(Vector2 n) => new Vector2(rect.x + n.x * rect.width, rect.y + n.y * rect.height);

        p.strokeColor = new Color(1f, 1f, 1f, 0.035f);
        p.lineWidth = 1f;
        for (var i = 1; i < 16; i++)
            Line(p, At(new Vector2(i / 16f, 0f)), At(new Vector2(i / 16f, 1f)));
        for (var i = 1; i < 9; i++)
            Line(p, At(new Vector2(0f, i / 9f)), At(new Vector2(1f, i / 9f)));

        p.lineCap = LineCap.Round;
        p.lineJoin = LineJoin.Round;
        foreach (var layer in m_Map.terrain)
        {
            if (layer.points == null || layer.points.Count == 0)
                continue;
            switch (layer.kind)
            {
                case StoryTerrainKind.Land:
                    if (layer.points.Count < 3)
                        break;
                    // Shallow water around the coast, the land, then a light coastline.
                    SmoothShape(p, layer, At);
                    p.strokeColor = new Color(0.45f, 0.75f, 0.85f, 0.10f);
                    p.lineWidth = 28f * m_StrokeScale;
                    p.Stroke();
                    SmoothShape(p, layer, At);
                    p.fillColor = layer.color;
                    p.Fill();
                    p.strokeColor = Color.Lerp(layer.color, Color.white, 0.45f) * new Color(1f, 1f, 1f, 0.6f);
                    p.lineWidth = 2.5f * m_StrokeScale;
                    p.Stroke();
                    break;
                case StoryTerrainKind.Area:
                    if (layer.points.Count < 3)
                        break;
                    SmoothShape(p, layer, At);
                    p.fillColor = layer.color;
                    p.Fill();
                    break;
                case StoryTerrainKind.River:
                    if (layer.points.Count < 2)
                        break;
                    p.strokeColor = layer.color;
                    p.lineWidth = layer.size * m_StrokeScale;
                    SmoothLine(p, layer, At);
                    p.Stroke();
                    break;
                case StoryTerrainKind.Trees:
                    p.fillColor = layer.color;
                    foreach (var tree in layer.points)
                    {
                        p.BeginPath();
                        p.Arc(At(tree), rect.height * layer.size, 0f, 360f);
                        p.Fill();
                    }
                    break;
                case StoryTerrainKind.Peaks:
                    foreach (var peak in layer.points)
                        Peak(p, At(peak), rect.height * layer.size, layer.color);
                    break;
            }
        }
    }

    static void Peak(Painter2D p, Vector2 c, float h, Color color)
    {
        p.BeginPath();
        p.MoveTo(c + new Vector2(-h * 0.8f, h * 0.5f));
        p.LineTo(c + new Vector2(0f, -h * 0.6f));
        p.LineTo(c + new Vector2(h * 0.8f, h * 0.5f));
        p.ClosePath();
        p.fillColor = color;
        p.Fill();
        // Snow cap.
        p.BeginPath();
        p.MoveTo(c + new Vector2(-h * 0.28f, -h * 0.25f));
        p.LineTo(c + new Vector2(0f, -h * 0.6f));
        p.LineTo(c + new Vector2(h * 0.28f, -h * 0.25f));
        p.ClosePath();
        p.fillColor = new Color(0.88f, 0.90f, 0.94f);
        p.Fill();
    }

    static void Line(Painter2D p, Vector2 a, Vector2 b)
    {
        p.BeginPath();
        p.MoveTo(a);
        p.LineTo(b);
        p.Stroke();
    }

    // A closed shape through the midpoints of the outline, with the outline's corners as curve controls.
    static void SmoothShape(Painter2D p, StoryTerrainLayer layer, System.Func<Vector2, Vector2> at)
    {
        var outline = layer.points;
        var count = outline.Count;
        p.BeginPath();
        p.MoveTo((at(outline[count - 1]) + at(outline[0])) * 0.5f);
        for (var i = 0; i < count; i++)
        {
            var next = outline[(i + 1) % count];
            p.QuadraticCurveTo(at(outline[i]), (at(outline[i]) + at(next)) * 0.5f);
        }
        // No ClosePath: the curves already end where they started, and closing here drew a stray
        // segment from the corner of the element.
    }

    static void SmoothLine(Painter2D p, StoryTerrainLayer layer, System.Func<Vector2, Vector2> at)
    {
        var points = layer.points;
        p.BeginPath();
        p.MoveTo(at(points[0]));
        for (var i = 1; i < points.Count - 1; i++)
            p.QuadraticCurveTo(at(points[i]), (at(points[i]) + at(points[i + 1])) * 0.5f);
        p.LineTo(at(points[points.Count - 1]));
    }
}
