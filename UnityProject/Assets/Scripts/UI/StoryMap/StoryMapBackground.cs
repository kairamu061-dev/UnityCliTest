using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The map drawn with Painter2D: a faint grid on the sea, one continent, and a forest, a desert, a river
/// and mountains near the stages that mention them. Everything is in 0–1 coordinates, like the icons.
/// </summary>
[UxmlElement]
public partial class StoryMapBackground : VisualElement
{
    public const string UssClassName = "story-map-background";

    static readonly Vector2[] Continent =
    {
        new Vector2(0.03f, 0.55f), new Vector2(0.06f, 0.30f), new Vector2(0.18f, 0.14f), new Vector2(0.34f, 0.12f),
        new Vector2(0.46f, 0.18f), new Vector2(0.60f, 0.10f), new Vector2(0.78f, 0.12f), new Vector2(0.93f, 0.22f),
        new Vector2(0.97f, 0.45f), new Vector2(0.95f, 0.74f), new Vector2(0.84f, 0.88f), new Vector2(0.66f, 0.84f),
        new Vector2(0.52f, 0.92f), new Vector2(0.36f, 0.86f), new Vector2(0.20f, 0.92f), new Vector2(0.07f, 0.82f),
    };

    static readonly Vector2[] Desert =
    {
        new Vector2(0.60f, 0.20f), new Vector2(0.72f, 0.16f), new Vector2(0.82f, 0.24f), new Vector2(0.80f, 0.40f),
        new Vector2(0.68f, 0.44f), new Vector2(0.59f, 0.36f),
    };

    static readonly Vector2[] Forest =
    {
        new Vector2(0.22f, 0.24f), new Vector2(0.27f, 0.20f), new Vector2(0.33f, 0.23f), new Vector2(0.37f, 0.30f),
        new Vector2(0.24f, 0.44f), new Vector2(0.35f, 0.42f), new Vector2(0.20f, 0.34f), new Vector2(0.39f, 0.37f),
    };

    static readonly Vector2[] River =
    {
        new Vector2(0.47f, 0.18f), new Vector2(0.44f, 0.34f), new Vector2(0.50f, 0.48f), new Vector2(0.47f, 0.60f),
        new Vector2(0.53f, 0.74f), new Vector2(0.52f, 0.92f),
    };

    static readonly Vector2[] Mountains =
    {
        new Vector2(0.86f, 0.36f), new Vector2(0.91f, 0.40f), new Vector2(0.82f, 0.42f), new Vector2(0.88f, 0.70f),
    };

    public StoryMapBackground()
    {
        AddToClassList(UssClassName);
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Draw;
    }

    void Draw(MeshGenerationContext context)
    {
        var rect = contentRect;
        if (rect.width <= 0f || rect.height <= 0f)
            return;
        var p = context.painter2D;
        Vector2 At(Vector2 n) => new Vector2(rect.x + n.x * rect.width, rect.y + n.y * rect.height);

        // Grid on the sea.
        p.strokeColor = new Color(1f, 1f, 1f, 0.035f);
        p.lineWidth = 1f;
        for (var i = 1; i < 16; i++)
            Line(p, At(new Vector2(i / 16f, 0f)), At(new Vector2(i / 16f, 1f)));
        for (var i = 1; i < 9; i++)
            Line(p, At(new Vector2(0f, i / 9f)), At(new Vector2(1f, i / 9f)));

        // Shallow water around the coast, then the land.
        SmoothShape(p, Continent, At);
        p.strokeColor = new Color(0.45f, 0.75f, 0.85f, 0.10f);
        p.lineWidth = 28f;
        p.Stroke();
        SmoothShape(p, Continent, At);
        p.fillColor = new Color(0.20f, 0.29f, 0.22f);
        p.Fill();
        p.strokeColor = new Color(0.62f, 0.72f, 0.52f, 0.55f);
        p.lineWidth = 2.5f;
        p.Stroke();

        SmoothShape(p, Desert, At);
        p.fillColor = new Color(0.47f, 0.40f, 0.26f);
        p.Fill();

        p.fillColor = new Color(0.13f, 0.22f, 0.15f);
        foreach (var tree in Forest)
        {
            p.BeginPath();
            p.Arc(At(tree), rect.height * 0.045f, 0f, 360f);
            p.Fill();
        }

        p.strokeColor = new Color(0.35f, 0.62f, 0.80f, 0.85f);
        p.lineWidth = 7f;
        p.lineCap = LineCap.Round;
        p.lineJoin = LineJoin.Round;
        SmoothLine(p, River, At);
        p.Stroke();

        foreach (var peak in Mountains)
        {
            var c = At(peak);
            var h = rect.height * 0.07f;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-h * 0.8f, h * 0.5f));
            p.LineTo(c + new Vector2(0f, -h * 0.6f));
            p.LineTo(c + new Vector2(h * 0.8f, h * 0.5f));
            p.ClosePath();
            p.fillColor = new Color(0.36f, 0.38f, 0.42f);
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
    }

    static void Line(Painter2D p, Vector2 a, Vector2 b)
    {
        p.BeginPath();
        p.MoveTo(a);
        p.LineTo(b);
        p.Stroke();
    }

    // A closed shape through the midpoints of the outline, with the outline's corners as curve controls.
    static void SmoothShape(Painter2D p, Vector2[] outline, System.Func<Vector2, Vector2> at)
    {
        p.BeginPath();
        var count = outline.Length;
        p.MoveTo((at(outline[count - 1]) + at(outline[0])) * 0.5f);
        for (var i = 0; i < count; i++)
        {
            var next = outline[(i + 1) % count];
            p.QuadraticCurveTo(at(outline[i]), (at(outline[i]) + at(next)) * 0.5f);
        }
        // No ClosePath: the curves already end where they started, and closing here drew a stray
        // segment from the corner of the element.
    }

    static void SmoothLine(Painter2D p, Vector2[] points, System.Func<Vector2, Vector2> at)
    {
        p.BeginPath();
        p.MoveTo(at(points[0]));
        for (var i = 1; i < points.Length - 1; i++)
            p.QuadraticCurveTo(at(points[i]), (at(points[i]) + at(points[i + 1])) * 0.5f);
        p.LineTo(at(points[points.Length - 1]));
    }
}
