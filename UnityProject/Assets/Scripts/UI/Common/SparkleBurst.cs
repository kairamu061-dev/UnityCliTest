using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>A UI-only particle burst: four-point stars drawn with Painter2D, simulated on panel time.</summary>
[UxmlElement]
public partial class SparkleBurst : VisualElement
{
    public const string UssClassName = "sparkle-burst";

    struct Particle
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Age;
        public float Life;
        public float Size;
        public float Rotation;
        public float Spin;
        public Color Color;
    }

    readonly List<Particle> m_Particles = new List<Particle>();
    readonly System.Random m_Random = new System.Random(1234);
    IVisualElementScheduledItem m_Tick;

    /// <summary>Downward acceleration in pixels per second squared.</summary>
    [UxmlAttribute] public float Gravity { get; set; } = 900f;

    public int ParticleCount => m_Particles.Count;

    /// <summary>The area the live particles cover, in this element's space.</summary>
    public Rect Bounds
    {
        get
        {
            if (m_Particles.Count == 0)
                return Rect.zero;
            var min = m_Particles[0].Position;
            var max = min;
            foreach (var p in m_Particles)
            {
                min = Vector2.Min(min, p.Position);
                max = Vector2.Max(max, p.Position);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }

    public SparkleBurst()
    {
        pickingMode = PickingMode.Ignore;
        AddToClassList(UssClassName);
        generateVisualContent += Draw;
    }

    /// <summary>Emits <paramref name="count"/> sparkles from a point in this element's space.</summary>
    public void Emit(Vector2 origin, int count, Color[] palette)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = Range(0f, Mathf.PI * 2f);
            var speed = Range(260f, 620f);
            m_Particles.Add(new Particle
            {
                Position = origin,
                Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + Vector2.down * 220f,
                Life = Range(0.6f, 1.1f),
                Size = Range(7f, 15f),
                Rotation = Range(0f, 90f),
                Spin = Range(-360f, 360f),
                Color = palette[m_Random.Next(palette.Length)],
            });
        }
        if (m_Tick == null)
            m_Tick = schedule.Execute(Tick).Every(16);
        else
            m_Tick.Resume();
        MarkDirtyRepaint();
    }

    public void ClearParticles()
    {
        m_Particles.Clear();
        m_Tick?.Pause();
        MarkDirtyRepaint();
    }

    void Tick(TimerState timer)
    {
        // Step in small slices so a long frame (or a test step) still moves particles along their arcs.
        var remaining = timer.deltaTime / 1000f;
        while (remaining > 0f)
        {
            var dt = Mathf.Min(remaining, 1f / 30f);
            remaining -= dt;
            for (var i = m_Particles.Count - 1; i >= 0; i--)
            {
                var p = m_Particles[i];
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    m_Particles.RemoveAt(i);
                    continue;
                }
                p.Velocity += Vector2.up * Gravity * dt;
                p.Velocity *= 1f - 1.6f * dt;
                p.Position += p.Velocity * dt;
                p.Rotation += p.Spin * dt;
                m_Particles[i] = p;
            }
        }
        MarkDirtyRepaint();
        if (m_Particles.Count == 0)
            m_Tick.Pause();
    }

    void Draw(MeshGenerationContext context)
    {
        if (m_Particles.Count == 0 || contentRect.width < 1f || contentRect.height < 1f)
            return;
        var painter = context.painter2D;
        foreach (var p in m_Particles)
        {
            var t = p.Age / p.Life;
            var size = p.Size * (t < 0.15f ? t / 0.15f : 1f - (t - 0.15f) * 0.6f);
            painter.fillColor = new Color(p.Color.r, p.Color.g, p.Color.b, p.Color.a * (1f - t * t));
            painter.BeginPath();
            for (var k = 0; k < 8; k++)
            {
                var radius = k % 2 == 0 ? size : size * 0.32f;
                var a = (p.Rotation + k * 45f) * Mathf.Deg2Rad;
                var point = p.Position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (k == 0)
                    painter.MoveTo(point);
                else
                    painter.LineTo(point);
            }
            painter.ClosePath();
            painter.Fill();
        }
    }

    float Range(float min, float max) => min + (float)m_Random.NextDouble() * (max - min);
}
