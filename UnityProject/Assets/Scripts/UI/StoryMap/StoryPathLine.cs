using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The road between two map icons: a gentle curve drawn with Painter2D, visible up to <see cref="Progress"/>.
/// Painter2D can't trim a path, so the curve is sampled into points and drawn up to that share of its length.
/// The ends are in the same 0–1 map coordinates as the icons, so both stay aligned at any size.
/// </summary>
[UxmlElement]
public partial class StoryPathLine : VisualElement
{
    public const string UssClassName = "story-path";
    const int Samples = 48;

    readonly List<Vector2> m_Points = new List<Vector2>(Samples + 1);
    readonly List<float> m_Lengths = new List<float>(Samples + 1);
    float m_Progress;

    public StoryPathLine()
    {
        AddToClassList(UssClassName);
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Draw;
    }

    Vector2 m_From, m_To;
    float m_Bend = 0.18f;
    bool m_Dashed;

    // Every setter repaints: the Story Map Editor changes these while the line is on screen.
    public Vector2 From { get => m_From; set { m_From = value; MarkDirtyRepaint(); } }
    public Vector2 To { get => m_To; set { m_To = value; MarkDirtyRepaint(); } }
    /// <summary>How far the curve bows out to the side, as a share of its length (the sign picks the side).</summary>
    public float Bend { get => m_Bend; set { m_Bend = value; MarkDirtyRepaint(); } }
    /// <summary>A dashed line (a sea route) instead of a solid road.</summary>
    public bool Dashed { get => m_Dashed; set { m_Dashed = value; MarkDirtyRepaint(); } }
    public const float DashLength = 18f;
    public const float DashGap = 14f;

    [UxmlAttribute] public Color LineColor { get; set; } = new Color(0.98f, 0.82f, 0.42f);
    [UxmlAttribute] public float LineWidth { get; set; } = 6f;

    float m_WidthScale = 1f;
    /// <summary>Scales the line width and the dashes: the story map makes roads thicker as it zooms in.</summary>
    public float WidthScale { get => m_WidthScale; set { if (Mathf.Approximately(value, m_WidthScale)) return; m_WidthScale = value; MarkDirtyRepaint(); } }
    float Width => LineWidth * m_WidthScale;

    /// <summary>0 = nothing drawn, 1 = the whole road.</summary>
    public float Progress
    {
        get => m_Progress;
        set
        {
            var clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(clamped, m_Progress))
                return;
            m_Progress = clamped;
            MarkDirtyRepaint();
        }
    }

    /// <summary>The end of the drawn part, in this element's local space (for tests and effects).</summary>
    public Vector2 TipPosition
    {
        get
        {
            BuildCurve(contentRect);
            return PointAt(m_Progress * m_Lengths[m_Lengths.Count - 1]);
        }
    }

    void Draw(MeshGenerationContext context)
    {
        var rect = contentRect;
        if (m_Progress <= 0f || rect.width <= 0f || rect.height <= 0f)
            return;
        BuildCurve(rect);
        var drawn = m_Progress * m_Lengths[m_Lengths.Count - 1];
        var painter = context.painter2D;
        painter.lineCap = LineCap.Round;
        // Miter, not round: the curve turns very little between samples, and round joins left pinholes at some
        // of them (one-pixel cracks where the join fan met the segments), easy to see once the map zooms in.
        painter.lineJoin = LineJoin.Miter;

        // A soft glow under a bright core line, then a dot at the growing tip.
        StrokeTo(painter, drawn, Width * 3f, new Color(LineColor.r, LineColor.g, LineColor.b, 0.18f));
        StrokeTo(painter, drawn, Width, LineColor);
        if (m_Progress < 1f)
        {
            var tip = PointAt(drawn);
            painter.fillColor = Color.white;
            painter.BeginPath();
            painter.Arc(tip, Width * 1.2f, 0f, 360f);
            painter.Fill();
        }
    }

    void StrokeTo(Painter2D painter, float length, float width, Color color)
    {
        painter.strokeColor = color;
        painter.lineWidth = width;
        painter.BeginPath();
        if (!Dashed)
        {
            AddRange(painter, 0f, length);
        }
        else
        {
            for (var start = 0f; start < length; start += (DashLength + DashGap) * m_WidthScale)
                AddRange(painter, start, Mathf.Min(start + DashLength * m_WidthScale, length));
        }
        painter.Stroke();
    }

    // Adds the part of the curve between two lengths along it as one sub-path: the same quadratic curve cut at two
    // parameters, drawn with one QuadraticCurveTo whose control point comes from the curve's blossom.
    // (Drawing the 48 samples as LineTo segments left one-pixel holes at some joints, easy to see once zoomed in.)
    void AddRange(Painter2D painter, float from, float to)
    {
        var t0 = ParameterAt(from);
        var t1 = ParameterAt(to);
        painter.MoveTo(Blossom(t0, t0));
        painter.QuadraticCurveTo(Blossom(t0, t1), Blossom(t1, t1));
    }

    Vector2 Blossom(float s, float t) =>
        (1f - s) * (1f - t) * m_A + ((1f - s) * t + s * (1f - t)) * m_Control + s * t * m_B;

    // The curve parameter (0–1) at a length along the curve, from the samples.
    float ParameterAt(float length)
    {
        for (var i = 1; i < m_Lengths.Count; i++)
        {
            if (m_Lengths[i] < length)
                continue;
            var span = m_Lengths[i] - m_Lengths[i - 1];
            var u = span > 0f ? (length - m_Lengths[i - 1]) / span : 0f;
            return (i - 1 + u) / Samples;
        }
        return 1f;
    }

    Vector2 m_A, m_B, m_Control;

    void BuildCurve(Rect rect)
    {
        var a = new Vector2(rect.x + From.x * rect.width, rect.y + From.y * rect.height);
        var b = new Vector2(rect.x + To.x * rect.width, rect.y + To.y * rect.height);
        var control = ControlPoint(a, b, Bend);
        m_A = a;
        m_B = b;
        m_Control = control;
        m_Points.Clear();
        m_Lengths.Clear();
        for (var i = 0; i <= Samples; i++)
        {
            var t = i / (float)Samples;
            var u = 1f - t;
            var point = u * u * a + 2f * u * t * control + t * t * b;
            m_Lengths.Add(i == 0 ? 0f : m_Lengths[i - 1] + Vector2.Distance(m_Points[i - 1], point));
            m_Points.Add(point);
        }
    }

    /// <summary>The curve's length between two points in any space (for the time a road takes to grow).</summary>
    public static float CurveLength(Vector2 a, Vector2 b, float bend)
    {
        var control = ControlPoint(a, b, bend);
        var length = 0f;
        var previous = a;
        for (var i = 1; i <= Samples; i++)
        {
            var t = i / (float)Samples;
            var u = 1f - t;
            var point = u * u * a + 2f * u * t * control + t * t * b;
            length += Vector2.Distance(previous, point);
            previous = point;
        }
        return length;
    }

    /// <summary>The curve's control point, in the same space as the ends.</summary>
    public static Vector2 ControlPoint(Vector2 a, Vector2 b, float bend) => (a + b) * 0.5f + Side(a, b) * bend;

    /// <summary>The point halfway along the curve (t = 0.5), where the Story Map Editor shows the bend handle.</summary>
    public static Vector2 Midpoint(Vector2 a, Vector2 b, float bend) => (a + b) * 0.5f + Side(a, b) * (bend * 0.5f);

    /// <summary>The bend that puts the curve's midpoint as close as it can get to <paramref name="midpoint"/>.</summary>
    public static float BendThrough(Vector2 a, Vector2 b, Vector2 midpoint)
    {
        var side = Side(a, b);
        var lengthSquared = side.sqrMagnitude;
        return lengthSquared > 0f ? 2f * Vector2.Dot(midpoint - (a + b) * 0.5f, side) / lengthSquared : 0f;
    }

    static Vector2 Side(Vector2 a, Vector2 b) => new Vector2(-(b - a).y, (b - a).x);

    Vector2 PointAt(float length)
    {
        for (var i = 1; i < m_Points.Count; i++)
        {
            if (m_Lengths[i] < length)
                continue;
            var span = m_Lengths[i] - m_Lengths[i - 1];
            var t = span > 0f ? (length - m_Lengths[i - 1]) / span : 0f;
            return Vector2.Lerp(m_Points[i - 1], m_Points[i], t);
        }
        return m_Points[m_Points.Count - 1];
    }
}
