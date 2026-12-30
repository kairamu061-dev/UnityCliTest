using UnityEngine;
using UnityEngine.UIElements;

/// <summary>A transform for one layer of the character: offset (as a share of the picture's height), rotation, scale.</summary>
public struct AdvPose
{
    public Vector2 Offset;
    public float Rotate;
    public Vector2 Scale;

    public static readonly AdvPose Rest = new AdvPose { Offset = Vector2.zero, Rotate = 0f, Scale = Vector2.one };

    public static AdvPose Lerp(AdvPose a, AdvPose b, float t) => new AdvPose
    {
        Offset = Vector2.LerpUnclamped(a.Offset, b.Offset, t),
        Rotate = Mathf.LerpUnclamped(a.Rotate, b.Rotate, t),
        Scale = Vector2.LerpUnclamped(a.Scale, b.Scale, t),
    };

    public bool IsRest => Offset == Vector2.zero && Rotate == 0f && Scale == Vector2.one;

    public override string ToString() => $"offset {Offset.x:0.000},{Offset.y:0.000} rotate {Rotate:0.0} scale {Scale.x:0.000},{Scale.y:0.000}";
}

/// <summary>
/// The character's picture in the middle of the adventure screen, as nested elements with one job each, so motions
/// add up instead of overwriting each other:
/// <list type="bullet">
/// <item>slot: where it stands (left / centre / right) and its entrance and exit</item>
/// <item>action: one-shot motions (jump, nod, surprise …)</item>
/// <item>idle: the breathing and sway that never stop</item>
/// <item>image: the picture, its expression (cross-faded) and its tint (dimmed while someone else talks)</item>
/// </list>
/// Everything is driven from one scheduled tick with inline styles (no USS transitions on these properties), on panel
/// time, so UI tests can step it and read exact poses.
/// </summary>
public sealed class AdvCharacterView
{
    public const long EnterMs = 450;
    public const long ExitMs = 350;
    public const long MoveMs = 500;
    public const long ExpressionMs = 180;
    public const long TintMs = 200;
    /// <summary>A new action eases from the pose the previous one left, over this long.</summary>
    public const long BlendMs = 150;
    public const float BreathPeriodMs = 3200f;
    public const float SwayPeriodMs = 5200f;
    /// <summary>The picture's height as a share of the stage's, unless set otherwise.</summary>
    public const float DefaultHeightShare = 0.96f;
    static readonly Color DimTint = new Color(0.68f, 0.68f, 0.74f, 1f);

    readonly VisualElement m_Stage;
    readonly VisualElement m_Slot;
    readonly VisualElement m_Action;
    readonly VisualElement m_Idle;
    readonly VisualElement m_Back;
    readonly VisualElement m_Front;
    readonly IVisualElementScheduledItem m_Tick;

    AdvCharacter m_Character;
    float m_Time;
    // Slot: horizontal place (0–1 of the stage width), entrance/exit.
    float m_X = 0.5f, m_FromX = 0.5f, m_ToX = 0.5f, m_MoveElapsed = MoveMs;
    float m_Presence;          // 0 = gone, 1 = on stage
    float m_PresenceFrom, m_PresenceTo, m_PresenceElapsed, m_PresenceDuration;
    // Action.
    AdvAction m_ActionKind;
    float m_ActionElapsed;
    AdvPose m_ActionFrom = AdvPose.Rest;
    // Image.
    float m_ExpressionElapsed = ExpressionMs;
    bool m_Dim;
    float m_TintElapsed = TintMs;
    Color m_TintFrom = Color.white, m_TintTo = Color.white, m_Tint = Color.white;

    public AdvCharacterView(VisualElement stage, VisualElement root)
    {
        m_Stage = stage;
        m_Slot = root.Q("char-slot");
        m_Action = root.Q("char-action");
        m_Idle = root.Q("char-idle");
        m_Back = root.Q("char-image-back");
        m_Front = root.Q("char-image");
        m_Stage.RegisterCallback<GeometryChangedEvent>(_ => Layout());
        m_Tick = m_Stage.schedule.Execute(timer => Update(timer.deltaTime)).Every(16);
        m_Slot.style.display = DisplayStyle.None;
    }

    public AdvCharacter Character => m_Character;
    public string ExpressionId { get; private set; } = "";
    public AdvAction CurrentAction => m_ActionKind;
    public bool IsOnStage => m_PresenceTo > 0f;
    public float Presence => m_Presence;
    public float X => m_X;
    public bool IsDimmed => m_Dim;
    public AdvPose ActionPose { get; private set; } = AdvPose.Rest;
    public AdvPose IdlePose { get; private set; } = AdvPose.Rest;
    public bool IsActing => m_ActionKind != AdvAction.None;
    public VisualElement Slot => m_Slot;
    public VisualElement ActionLayer => m_Action;
    public VisualElement IdleLayer => m_Idle;
    public VisualElement Image => m_Front;
    /// <summary>The picture's height as a share of the stage's height (the home screen shows her smaller).</summary>
    public float HeightShare
    {
        get => m_HeightShare;
        set
        {
            m_HeightShare = value;
            Layout();
        }
    }
    float m_HeightShare = DefaultHeightShare;

    public void Dispose() => m_Tick.Pause();

    // ---- Commands ----

    public void Enter(AdvCharacter character, string expression, AdvStagePosition position)
    {
        m_Character = character;
        SetExpression(string.IsNullOrEmpty(expression) ? character.DefaultExpression : expression, false);
        if (position != AdvStagePosition.Keep)
            m_X = m_FromX = m_ToX = PositionX(position);
        m_MoveElapsed = MoveMs;
        // An entrance from wherever it is: a character that is already fading in or out carries on from there.
        StartPresence(1f, EnterMs);
        m_Slot.style.display = DisplayStyle.Flex;
        Layout();
    }

    public void Exit() => StartPresence(0f, ExitMs);

    public void MoveTo(AdvStagePosition position)
    {
        if (position == AdvStagePosition.Keep)
            return;
        m_FromX = m_X;
        m_ToX = PositionX(position);
        m_MoveElapsed = 0f;
    }

    /// <summary>Changes the picture; with <paramref name="fade"/> the old one fades out under the new one.</summary>
    public void SetExpression(string id, bool fade = true)
    {
        if (m_Character == null || string.IsNullOrEmpty(id))
            return;
        var sprite = m_Character.Expression(id);
        if (sprite == null)
            return;
        if (fade && id != ExpressionId && m_Front.style.backgroundImage.value.sprite != null)
        {
            m_Back.style.backgroundImage = m_Front.style.backgroundImage;
            m_Back.style.opacity = 1f;
            m_ExpressionElapsed = 0f;
            m_Front.style.opacity = 0f;
        }
        else
        {
            m_ExpressionElapsed = ExpressionMs;
            m_Back.style.opacity = 0f;
            m_Front.style.opacity = 1f;
        }
        m_Front.style.backgroundImage = new StyleBackground(sprite);
        ExpressionId = id;
        Layout();
    }

    /// <summary>Starts a one-shot motion, easing out of whatever pose the character is in now.</summary>
    public void Play(AdvAction action)
    {
        if (action == AdvAction.None)
            return;
        m_ActionFrom = ActionPose;
        m_ActionKind = action;
        m_ActionElapsed = 0f;
    }

    /// <summary>Dims the picture while someone else is talking.</summary>
    public void SetDimmed(bool dim)
    {
        if (dim == m_Dim)
            return;
        m_Dim = dim;
        m_TintFrom = m_Tint;
        m_TintTo = dim ? DimTint : Color.white;
        m_TintElapsed = 0f;
    }

    /// <summary>Gone at once, with nothing playing (a restart).</summary>
    public void Clear()
    {
        m_Character = null;
        ExpressionId = "";
        m_Presence = m_PresenceTo = 0f;
        m_PresenceElapsed = m_PresenceDuration = 0f;
        m_ActionKind = AdvAction.None;
        ActionPose = AdvPose.Rest;
        m_Dim = false;
        m_Tint = m_TintTo = Color.white;
        m_TintElapsed = TintMs;
        m_X = m_FromX = m_ToX = 0.5f;
        m_Slot.style.display = DisplayStyle.None;
        Apply();
    }

    public static float PositionX(AdvStagePosition position) => position switch
    {
        AdvStagePosition.Left => 0.3f,
        AdvStagePosition.Right => 0.7f,
        _ => 0.5f,
    };

    // ---- Motion ----

    void StartPresence(float to, float duration)
    {
        m_PresenceFrom = m_Presence;
        m_PresenceTo = to;
        m_PresenceElapsed = 0f;
        m_PresenceDuration = duration * Mathf.Abs(to - m_Presence);
    }

    void Update(long deltaMs)
    {
        if (deltaMs <= 0)
            return;
        var dt = (float)deltaMs;
        m_Time += dt;

        if (m_MoveElapsed < MoveMs)
        {
            m_MoveElapsed = Mathf.Min(MoveMs, m_MoveElapsed + dt);
            m_X = Mathf.Lerp(m_FromX, m_ToX, Smooth(m_MoveElapsed / MoveMs));
        }
        if (m_PresenceElapsed < m_PresenceDuration)
        {
            m_PresenceElapsed = Mathf.Min(m_PresenceDuration, m_PresenceElapsed + dt);
            m_Presence = Mathf.Lerp(m_PresenceFrom, m_PresenceTo, Smooth(m_PresenceElapsed / m_PresenceDuration));
        }
        else
        {
            m_Presence = m_PresenceTo;
        }
        if (m_Presence <= 0f && m_PresenceTo <= 0f && m_Slot.style.display != DisplayStyle.None)
        {
            m_Slot.style.display = DisplayStyle.None;
            m_ActionKind = AdvAction.None;
            ActionPose = AdvPose.Rest;
        }

        if (m_ActionKind != AdvAction.None)
        {
            m_ActionElapsed += dt;
            var duration = Duration(m_ActionKind);
            if (m_ActionElapsed >= duration)
            {
                m_ActionKind = AdvAction.None;
                ActionPose = AdvPose.Rest;
            }
            else
            {
                var pose = Pose(m_ActionKind, m_ActionElapsed);
                var blend = Mathf.Clamp01(m_ActionElapsed / BlendMs);
                ActionPose = blend < 1f ? AdvPose.Lerp(m_ActionFrom, pose, Smooth(blend)) : pose;
            }
        }

        IdlePose = Idle(m_Time);

        if (m_ExpressionElapsed < ExpressionMs)
        {
            m_ExpressionElapsed = Mathf.Min(ExpressionMs, m_ExpressionElapsed + dt);
            var t = m_ExpressionElapsed / ExpressionMs;
            m_Front.style.opacity = t;
            if (t >= 1f)
                m_Back.style.opacity = 0f;
        }
        if (m_TintElapsed < TintMs)
        {
            m_TintElapsed = Mathf.Min(TintMs, m_TintElapsed + dt);
            m_Tint = Color.Lerp(m_TintFrom, m_TintTo, Smooth(m_TintElapsed / TintMs));
        }
        Apply();
    }

    void Apply()
    {
        var h = m_Stage.contentRect.height * HeightShare;
        var w = m_Stage.contentRect.width;
        // The entrance rises a little as it fades in; the exit sinks as it fades out.
        m_Slot.style.opacity = m_Presence;
        m_Slot.style.translate = new Translate(w * (m_X - 0.5f), h * 0.04f * (1f - m_Presence));
        Set(m_Action, ActionPose, h);
        Set(m_Idle, IdlePose, h);
        m_Front.style.unityBackgroundImageTintColor = m_Tint;
        m_Back.style.unityBackgroundImageTintColor = m_Tint;
    }

    static void Set(VisualElement element, AdvPose pose, float height)
    {
        element.style.translate = new Translate(pose.Offset.x * height, pose.Offset.y * height);
        element.style.rotate = new Rotate(pose.Rotate);
        element.style.scale = new Scale(new Vector3(pose.Scale.x, pose.Scale.y, 1f));
    }

    // The picture's size follows the screen's height, so it fits any aspect.
    void Layout()
    {
        var h = m_Stage.contentRect.height * HeightShare;
        if (h <= 0f)
            return;
        var sprite = m_Front.style.backgroundImage.value.sprite;
        var aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 2f / 3f;
        m_Slot.style.width = h * aspect;
        m_Slot.style.height = h;
        m_Slot.style.marginLeft = -h * aspect / 2f;
        Apply();
    }

    static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    // ---- The motions, as functions of time (tests read them too) ----

    /// <summary>The idle layer never stops: a slow breath (stretching up from the feet) and a slight sway.</summary>
    public static AdvPose Idle(float timeMs) => new AdvPose
    {
        Offset = Vector2.zero,
        Rotate = 0.35f * Mathf.Sin(timeMs / SwayPeriodMs * Mathf.PI * 2f),
        Scale = new Vector2(1f, 1f + 0.007f * Mathf.Sin(timeMs / BreathPeriodMs * Mathf.PI * 2f)),
    };

    public static float Duration(AdvAction action) => action switch
    {
        AdvAction.Jump => 560f,
        AdvAction.Hop => 900f,
        AdvAction.Nod => 760f,
        AdvAction.ShakeHead => 820f,
        AdvAction.Surprise => 760f,
        AdvAction.Tremble => 900f,
        AdvAction.LeanIn => 1500f,
        AdvAction.Droop => 1500f,
        AdvAction.Spin => 760f,
        _ => 0f,
    };

    /// <summary>The action layer's pose <paramref name="ms"/> into an action. Every action starts and ends at rest.</summary>
    public static AdvPose Pose(AdvAction action, float ms)
    {
        var duration = Duration(action);
        var u = duration > 0f ? Mathf.Clamp01(ms / duration) : 1f;
        var pose = AdvPose.Rest;
        switch (action)
        {
            case AdvAction.Jump:
                pose = Bounce(u, 0.09f);
                break;
            case AdvAction.Hop:
                pose = Bounce(u < 0.5f ? u * 2f : u * 2f - 1f, 0.05f);
                break;
            case AdvAction.Nod:
            {
                // Two dips of the whole figure, the second smaller.
                var dip = Mathf.Pow(Mathf.Sin(u * Mathf.PI * 2f), 2f) * (u < 0.5f ? 1f : 0.6f);
                pose.Offset = new Vector2(0f, 0.012f * dip);
                pose.Scale = new Vector2(1f, 1f - 0.012f * dip);
                pose.Rotate = 0f;
                break;
            }
            case AdvAction.ShakeHead:
            {
                var envelope = Mathf.Sin(u * Mathf.PI);
                var wave = Mathf.Sin(u * Mathf.PI * 6f);
                pose.Offset = new Vector2(0.018f * wave * envelope, 0f);
                pose.Rotate = 1.2f * wave * envelope;
                break;
            }
            case AdvAction.Surprise:
            {
                // Up fast, hold, settle; a quick shiver while up.
                var up = u < 0.12f ? EaseOut(u / 0.12f) : 1f - Smooth((u - 0.45f) / 0.55f);
                var shiver = u < 0.4f ? Mathf.Sin(ms * 0.09f) * (1f - u / 0.4f) : 0f;
                pose.Offset = new Vector2(0.004f * shiver * up, -0.035f * up);
                pose.Scale = new Vector2(1f + 0.03f * up, 1f + 0.03f * up);
                break;
            }
            case AdvAction.Tremble:
            {
                var envelope = Mathf.Sin(u * Mathf.PI);
                pose.Offset = new Vector2(0.006f * Mathf.Sin(ms * 0.22f) * envelope, 0.002f * Mathf.Sin(ms * 0.31f) * envelope);
                break;
            }
            case AdvAction.LeanIn:
            {
                var hold = Hold(u, 0.2f, 0.3f);
                pose.Offset = new Vector2(0f, 0.05f * hold);
                pose.Scale = Vector2.one * (1f + 0.12f * hold);
                break;
            }
            case AdvAction.Droop:
            {
                var hold = Hold(u, 0.25f, 0.35f);
                pose.Offset = new Vector2(0f, 0.03f * hold);
                pose.Scale = new Vector2(1f + 0.01f * hold, 1f - 0.03f * hold);
                pose.Rotate = -1.5f * hold;
                break;
            }
            case AdvAction.Spin:
            {
                // UI Toolkit can't turn a picture in 3D: its width goes through cos(angle), mirrored half-way round.
                var angle = Smooth(u) * Mathf.PI * 2f;
                var lift = Mathf.Sin(u * Mathf.PI);
                pose.Offset = new Vector2(0f, -0.03f * lift);
                pose.Scale = new Vector2(Mathf.Cos(angle), 1f);
                break;
            }
        }
        if (u >= 1f)
            return AdvPose.Rest;
        return pose;
    }

    // A jump: crouch, up and down on a parabola, land squashed, settle.
    static AdvPose Bounce(float u, float height)
    {
        var pose = AdvPose.Rest;
        const float crouch = 0.15f, land = 0.8f;
        if (u < crouch)
        {
            var c = Mathf.Sin(u / crouch * Mathf.PI);
            pose.Scale = new Vector2(1f + 0.03f * c, 1f - 0.04f * c);
        }
        else if (u < land)
        {
            var a = (u - crouch) / (land - crouch);
            pose.Offset = new Vector2(0f, -height * 4f * a * (1f - a));
            pose.Scale = new Vector2(1f - 0.015f * Mathf.Sin(a * Mathf.PI), 1f + 0.025f * Mathf.Sin(a * Mathf.PI));
        }
        else
        {
            var s = Mathf.Sin((u - land) / (1f - land) * Mathf.PI);
            pose.Scale = new Vector2(1f + 0.035f * s, 1f - 0.045f * s);
        }
        return pose;
    }

    // 0 → 1 over `rise`, held, then back to 0 over the last `fall` of the action.
    static float Hold(float u, float rise, float fall)
    {
        if (u < rise)
            return Smooth(u / rise);
        if (u > 1f - fall)
            return 1f - Smooth((u - (1f - fall)) / fall);
        return 1f;
    }

    static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
}
