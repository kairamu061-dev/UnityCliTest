using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// A tab icon of the home screen's bottom bar, drawn with Painter2D in its own box (no image files, no emoji):
/// a figure (ユニット), a book (ストーリー), a house (ホーム), a sparkle (演出), three lines (メニュー).
/// It draws in the USS custom property --icon-color, so USS can tint it for the selected tab (a change of that
/// property raises CustomStyleResolvedEvent, which repaints it).
/// </summary>
[UxmlElement]
public partial class HomeTabIcon : VisualElement
{
    static readonly CustomStyleProperty<Color> IconColor = new CustomStyleProperty<Color>("--icon-color");
    HomeTab m_Kind;
    Color m_Color = Color.white;

    [UxmlAttribute]
    public HomeTab Kind
    {
        get => m_Kind;
        set
        {
            m_Kind = value;
            MarkDirtyRepaint();
        }
    }

    public Color IconTint => m_Color;

    public HomeTabIcon()
    {
        AddToClassList("home-tab-icon");
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Draw;
        RegisterCallback<CustomStyleResolvedEvent>(evt =>
        {
            if (evt.customStyle.TryGetValue(IconColor, out var c))
                m_Color = c;
            MarkDirtyRepaint();
        });
    }

    void Draw(MeshGenerationContext context)
    {
        var r = contentRect;
        var s = Mathf.Min(r.width, r.height);
        if (s <= 0f)
            return;
        // Everything in a 0–1 box centred in the element.
        var origin = new Vector2(r.x + (r.width - s) / 2f, r.y + (r.height - s) / 2f);
        Vector2 P(float x, float y) => origin + new Vector2(x, y) * s;
        var p = context.painter2D;
        var color = m_Color;
        p.strokeColor = color;
        p.fillColor = color;
        p.lineWidth = s * 0.09f;
        p.lineCap = LineCap.Round;
        p.lineJoin = LineJoin.Round;
        switch (m_Kind)
        {
            case HomeTab.Unit:
                p.BeginPath();
                p.Arc(P(0.5f, 0.32f), s * 0.17f, 0f, 360f);
                p.Fill();
                p.BeginPath();
                p.MoveTo(P(0.16f, 0.9f));
                p.BezierCurveTo(P(0.16f, 0.58f), P(0.84f, 0.58f), P(0.84f, 0.9f));
                p.ClosePath();
                p.Fill();
                break;
            case HomeTab.Story:
                // An open book: two pages from the spine.
                p.BeginPath();
                p.MoveTo(P(0.5f, 0.3f));
                p.LineTo(P(0.12f, 0.22f));
                p.LineTo(P(0.12f, 0.78f));
                p.LineTo(P(0.5f, 0.86f));
                p.LineTo(P(0.88f, 0.78f));
                p.LineTo(P(0.88f, 0.22f));
                p.ClosePath();
                p.Stroke();
                p.BeginPath();
                p.MoveTo(P(0.5f, 0.3f));
                p.LineTo(P(0.5f, 0.86f));
                p.Stroke();
                break;
            case HomeTab.Home:
                p.BeginPath();
                p.MoveTo(P(0.1f, 0.5f));
                p.LineTo(P(0.5f, 0.14f));
                p.LineTo(P(0.9f, 0.5f));
                p.Stroke();
                p.BeginPath();
                p.MoveTo(P(0.22f, 0.44f));
                p.LineTo(P(0.22f, 0.88f));
                p.LineTo(P(0.78f, 0.88f));
                p.LineTo(P(0.78f, 0.44f));
                p.Stroke();
                p.BeginPath();
                p.MoveTo(P(0.42f, 0.88f));
                p.LineTo(P(0.42f, 0.64f));
                p.LineTo(P(0.58f, 0.64f));
                p.LineTo(P(0.58f, 0.88f));
                p.Stroke();
                break;
            case HomeTab.Effects:
                Sparkle(p, P(0.44f, 0.54f), s * 0.36f);
                Sparkle(p, P(0.78f, 0.24f), s * 0.16f);
                break;
            case HomeTab.Menu:
                foreach (var y in new[] { 0.26f, 0.5f, 0.74f })
                {
                    p.BeginPath();
                    p.MoveTo(P(0.16f, y));
                    p.LineTo(P(0.84f, y));
                    p.Stroke();
                }
                break;
        }
    }

    // A four-pointed star with curved sides.
    static void Sparkle(Painter2D p, Vector2 c, float r)
    {
        var k = r * 0.18f;
        p.BeginPath();
        p.MoveTo(c + new Vector2(0f, -r));
        p.QuadraticCurveTo(c + new Vector2(k, -k), c + new Vector2(r, 0f));
        p.QuadraticCurveTo(c + new Vector2(k, k), c + new Vector2(0f, r));
        p.QuadraticCurveTo(c + new Vector2(-k, k), c + new Vector2(-r, 0f));
        p.QuadraticCurveTo(c + new Vector2(-k, -k), c + new Vector2(0f, -r));
        p.ClosePath();
        p.Fill();
    }
}
