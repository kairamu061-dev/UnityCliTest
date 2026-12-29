using UnityEngine;
using UnityEngine.UIElements;

/// <summary>A rotating ring drawn with Painter2D around SR and SSR units.</summary>
[UxmlElement]
public partial class RarityAura : VisualElement
{
    public const string UssClassName = "rarity-aura";

    IVisualElementScheduledItem m_Spin;
    float m_Angle;
    Color m_Color = new Color(0.95f, 0.70f, 0.12f);

    [UxmlAttribute] public float Thickness { get; set; } = 4f;

    /// <summary>Degrees per second.</summary>
    [UxmlAttribute] public float Speed { get; set; } = 90f;

    public float Angle => m_Angle;
    public bool IsSpinning => m_Spin != null && m_Spin.isActive;

    public RarityAura()
    {
        pickingMode = PickingMode.Ignore;
        AddToClassList(UssClassName);
        generateVisualContent += Draw;
        style.display = DisplayStyle.None;
    }

    /// <summary>Shows the ring for SR (3) and SSR (4); hides and stops it for the rest.</summary>
    public void Show(int rarity)
    {
        if (rarity < 3)
        {
            Stop();
            return;
        }
        m_Color = rarity == 4 ? new Color(0.95f, 0.70f, 0.12f) : new Color(0.71f, 0.42f, 1f);
        style.display = DisplayStyle.Flex;
        MarkDirtyRepaint();
        if (m_Spin == null)
            m_Spin = schedule.Execute(Spin).Every(16);
        else
            m_Spin.Resume();
    }

    public void Stop()
    {
        m_Spin?.Pause();
        style.display = DisplayStyle.None;
    }

    void Spin(TimerState timer)
    {
        m_Angle = (m_Angle + timer.deltaTime * Speed / 1000f) % 360f;
        style.rotate = new Rotate(m_Angle);
    }

    void Draw(MeshGenerationContext context)
    {
        var rect = contentRect;
        if (rect.width < 1f || rect.height < 1f)
            return;

        var painter = context.painter2D;
        var center = rect.center;
        var radius = Mathf.Min(rect.width, rect.height) * 0.5f - Thickness;
        painter.lineWidth = Thickness;
        painter.lineCap = LineCap.Butt;

        for (var i = 0; i < 3; i++)
        {
            var start = i * 120f;
            DrawArc(painter, center, radius, start, start + 64f, m_Color);
            DrawArc(painter, center, radius, start + 64f, start + 96f, new Color(m_Color.r, m_Color.g, m_Color.b, 0.35f));
        }
    }

    static void DrawArc(Painter2D painter, Vector2 center, float radius, float from, float to, Color color)
    {
        painter.strokeColor = color;
        painter.BeginPath();
        painter.Arc(center, radius, UnityEngine.UIElements.Angle.Degrees(from), UnityEngine.UIElements.Angle.Degrees(to));
        painter.Stroke();
    }
}
