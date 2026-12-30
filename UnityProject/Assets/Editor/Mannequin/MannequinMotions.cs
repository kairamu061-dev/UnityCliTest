using UnityEngine;

/// <summary>
/// The mannequin's motions as poses over time. Angles are from the T-pose: for an arm, Z lowers it (+ on the left)
/// and Y swings it forward; for a leg, -X swings it forward and +X bends the knee; +X bends the spine and head
/// forward, and tips a foot's toes down. <see cref="MannequinPose.Both"/> mirrors Y and Z for the right side.
/// </summary>
public static class MannequinMotions
{
    const float Tau = Mathf.PI * 2f;

    static float Smooth(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

    /// <summary>Arms down at the sides with soft elbows; the legs as in the T-pose.</summary>
    public static MannequinPose StandingUpper()
    {
        return new MannequinPose()
            .Both("UpperArm", 0, 0, 78)
            .Both("UpperArm", -4, 0, 0)
            .Both("LowerArm", 0, 12, 0)
            .Both("Hand", 0, 0, 4);
    }

    /// <summary>Standing at rest: arms down at the sides with soft elbows.</summary>
    public static MannequinPose Standing()
    {
        return StandingUpper()
            .Both("UpperLeg", 0, 0, -2)
            .Both("Foot", 0, 0, 2);
    }

    public static MannequinPose Idle(float t)
    {
        var breath = Mathf.Sin(t / 4f * Tau * 2f); // two breaths in the loop
        var sway = Mathf.Sin(t / 4f * Tau);
        var p = Standing();
        p.HipsOffset = new Vector3(0.012f * sway, 0, 0);
        p.Rotate("Hips", 0, 0, 1.5f * sway);
        p.Rotate("Spine", 0, 0, -1.2f * sway);
        p.Rotate("UpperChest", -1.2f * breath, 0, -0.6f * sway);
        p.Rotate("Head", 1.5f * breath, 3f * Mathf.Sin(t / 4f * Tau + 1f), 0);
        p.Both("UpperArm", 0, 0, -1.5f * breath);
        // Legs follow the hips' sway so the feet stay put.
        p.Rotate("LeftUpperLeg", 0, 0, -1.5f * sway);
        p.Rotate("RightUpperLeg", 0, 0, -1.5f * sway);
        return p;
    }

    public const float WalkLength = 1.0f;
    /// <summary>The share of the cycle each foot is on the floor (both are, around each step).</summary>
    public const float Stance = 0.6f;
    /// <summary>How far in front of and behind the hip a foot is planted and lifted (m).</summary>
    public const float HalfStride = 0.3f;
    /// <summary>Over the ground: a planted foot slides back under the hips at this speed, so the body goes forward at it.</summary>
    public const float WalkSpeed = 2f * HalfStride / (Stance * WalkLength);
    const float Thigh = 0.41f, Shin = 0.405f, AnkleHeight = 0.085f, StepLift = 0.07f, ReachLimit = 0.81f; // legs are 0.815: about 12 degrees of knee left when planted

    /// <summary>
    /// The walk is built from where the feet go: a planted foot moves straight back under the hip at a steady speed,
    /// a lifted one swings forward over a low arc; each leg's hip and knee angles then come from the foot's place
    /// (two-bone IK), and the ankle keeps the foot flat. So moving the body forward at <see cref="WalkSpeed"/>
    /// leaves a planted foot where it is.
    /// </summary>
    public static MannequinPose Walk(float t)
    {
        var phase = Mathf.Repeat(t / WalkLength, 1f);
        var p = StandingUpper();
        // Where each foot is: planted ones slide back steadily, lifted ones swing forward over a low arc.
        var feet = new (float z, float y, float toesUp)[2];
        for (var f = 0; f < 2; f++)
        {
            var u = Mathf.Repeat(phase + f * 0.5f, 1f);
            if (u < Stance)
                feet[f] = (HalfStride * (1f - 2f * u / Stance), 0f, 0f);
            else
            {
                var s = (u - Stance) / (1f - Stance);
                feet[f] = (-HalfStride + 2f * HalfStride * Smooth(s), StepLift * Mathf.Sin(Mathf.PI * s), 14f * Mathf.Sin(Mathf.PI * s));
            }
        }
        // The hip joint rides as high as both legs allow with a little bend left: it rises over a planted foot and dips
        // as the legs spread (the body vaults over the standing leg).
        var hipY = float.MaxValue;
        foreach (var (z, y, _) in feet)
            hipY = Mathf.Min(hipY, AnkleHeight + y + Mathf.Sqrt(ReachLimit * ReachLimit - z * z));
        p.HipsOffset = new Vector3(0, hipY + 0.05f - 0.95f, 0);
        p.Rotate("Spine", 4f, 0, 0);
        p.Rotate("UpperChest", 0, 7f * Mathf.Cos(phase * Tau), 0);
        p.Rotate("Head", -3f, -4f * Mathf.Cos(phase * Tau), 0);
        for (var f = 0; f < 2; f++)
        {
            var side = f == 0 ? "Left" : "Right";
            var offset = f * 0.5f;
            var (z, y, toesUp) = feet[f];
            // The ankle's place from the hip joint, and the leg that reaches it with the knee in front.
            var dz = z;
            var dy = AnkleHeight + y - hipY;
            var reach = Mathf.Min(Mathf.Sqrt(dz * dz + dy * dy), Thigh + Shin - 0.002f);
            var bend = 180f - Mathf.Acos(Mathf.Clamp((Thigh * Thigh + Shin * Shin - reach * reach) / (2f * Thigh * Shin), -1f, 1f)) * Mathf.Rad2Deg;
            var toFoot = Mathf.Atan2(dz, -dy) * Mathf.Rad2Deg;
            var kneeOut = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + reach * reach - Shin * Shin) / (2f * Thigh * reach), -1f, 1f)) * Mathf.Rad2Deg;
            var thigh = -(toFoot + kneeOut); // forward is negative
            p.Rotate(side + "UpperLeg", thigh, 0, 0);
            p.Rotate(side + "LowerLeg", bend, 0, 0);
            p.Rotate(side + "Foot", -(thigh + bend) - toesUp, 0, 0);
            // The arm on this side swings with the other leg.
            var swing = Mathf.Cos((phase + offset) * Tau);
            p.Rotate(side + "UpperArm", 16f * swing, 0, 0);
            p.Rotate(side + "LowerArm", 0, (side == "Left" ? 1 : -1) * (10f + 8f * Mathf.Max(0f, -swing)), 0);
        }
        return p;
    }

    public static MannequinPose Wave(float t)
    {
        var e = Smooth(t / 0.5f) * (1f - Smooth((t - 2.05f) / 0.5f));
        var raised = Standing();
        // The right arm out and up, the forearm upright, waving from the elbow.
        raised.Rotate("RightUpperArm", 0, 0, 78f + 35f); // undo the rest pose, then 35 degrees above level
        raised.Rotate("RightUpperArm", 0, -22f, 0);
        raised.Rotate("RightLowerArm", 0, 0, 62f + 20f * Mathf.Sin((t - 0.3f) * Tau * 2.2f));
        raised.Rotate("RightLowerArm", 0, 0, 0);
        raised.Rotate("RightHand", 0, 0, 8f);
        raised.Rotate("UpperChest", 0, 6f, -3f);
        raised.Rotate("Head", 0, 8f, -5f);
        raised.Rotate("Spine", 0, 0, 2f);
        return MannequinPose.Lerp(Idle(t), raised, e);
    }

    public static MannequinPose Bow(float t)
    {
        var e = Smooth(t / 0.7f) * (1f - Smooth((t - 1.4f) / 0.7f));
        var bowed = Standing();
        bowed.Rotate("Hips", 10f, 0, 0);
        bowed.Both("UpperLeg", -10f, 0, 0);
        bowed.Rotate("Spine", 14f, 0, 0);
        bowed.Rotate("Chest", 10f, 0, 0);
        bowed.Rotate("UpperChest", 6f, 0, 0);
        bowed.Rotate("Neck", 6f, 0, 0);
        bowed.Rotate("Head", 8f, 0, 0);
        // Hands come together in front.
        bowed.Both("UpperArm", -16f, 0, -6f);
        bowed.Both("LowerArm", 0, 28f, 0);
        return MannequinPose.Lerp(Idle(t), bowed, e);
    }

    public static MannequinPose Jump(float t)
    {
        var stand = Standing();
        var crouch = Standing();
        crouch.Rotate("Spine", 14f, 0, 0).Rotate("Chest", 6f, 0, 0).Rotate("Head", -10f, 0, 0);
        crouch.Both("UpperLeg", -58f, 0, 0).Both("LowerLeg", 92f, 0, 0).Both("Foot", -34f, 0, 0);
        crouch.Both("UpperArm", 32f, 0, 0).Both("LowerArm", 0, 10f, 0);
        var reach = Standing();
        reach.Rotate("Spine", -4f, 0, 0).Rotate("Head", -8f, 0, 0);
        reach.Both("UpperArm", 0, 0, -78f - 62f); // up and out in a V
        reach.Both("LowerArm", 0, 0, -6f);
        reach.Both("Foot", 26f, 0, 0).Both("Toes", 10f, 0, 0);
        var tuck = Standing();
        tuck.Rotate("Head", -6f, 0, 0);
        tuck.Both("UpperArm", 0, 0, -78f - 66f);
        tuck.Both("UpperLeg", -28f, 0, 0).Both("LowerLeg", 46f, 0, 0).Both("Foot", 10f, 0, 0);

        MannequinPose pose;
        if (t < 0.38f) pose = MannequinPose.Lerp(stand, crouch, Smooth(t / 0.38f));
        else if (t < 0.52f) pose = MannequinPose.Lerp(crouch, reach, Smooth((t - 0.38f) / 0.14f));
        else if (t < 0.74f) pose = MannequinPose.Lerp(reach, tuck, Smooth((t - 0.52f) / 0.22f));
        else if (t < 0.96f) pose = MannequinPose.Lerp(tuck, reach, Smooth((t - 0.74f) / 0.22f));
        else if (t < 1.12f) pose = MannequinPose.Lerp(reach, crouch, Smooth((t - 0.96f) / 0.16f) * 0.7f);
        else pose = MannequinPose.Lerp(MannequinPose.Lerp(reach, crouch, 0.7f), stand, Smooth((t - 1.12f) / 0.38f));
        // In the air between take-off and landing: a parabola.
        if (t > 0.52f && t < 0.96f)
        {
            var u = (t - 0.52f) / 0.44f;
            pose.Lift = 4f * 0.32f * u * (1f - u);
        }
        return pose;
    }
}
