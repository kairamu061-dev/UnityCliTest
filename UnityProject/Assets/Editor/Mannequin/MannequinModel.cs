using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The mannequin's design: a humanoid skeleton in T-pose (metres, facing +Z, every bone unrotated), and a body made
/// of rounded shapes (an egg head, chest, waist and pelvis volumes, tapered limbs, mitten hands, shoes) given as a
/// signed distance field. Neighbouring parts are blended smoothly; parts that don't touch in the body (the two
/// thighs, an arm and the chest) are not, so they don't web together.
/// </summary>
public static class MannequinModel
{
    public const float Height = 1.75f;

    public struct Bone
    {
        public string Name;
        public int Parent;
        public Vector3 Position; // T-pose, root space
        public HumanBodyBones Human;
    }

    public static readonly Bone[] Bones = BuildBones();

    static Bone[] BuildBones()
    {
        var list = new List<Bone>();
        int Add(string name, int parent, Vector3 p, HumanBodyBones human)
        {
            list.Add(new Bone { Name = name, Parent = parent, Position = p, Human = human });
            return list.Count - 1;
        }
        var hips = Add("Hips", -1, new Vector3(0, 0.95f, 0), HumanBodyBones.Hips);
        var spine = Add("Spine", hips, new Vector3(0, 1.04f, 0), HumanBodyBones.Spine);
        var chest = Add("Chest", spine, new Vector3(0, 1.17f, 0), HumanBodyBones.Chest);
        var upper = Add("UpperChest", chest, new Vector3(0, 1.30f, 0), HumanBodyBones.UpperChest);
        var neck = Add("Neck", upper, new Vector3(0, 1.47f, 0), HumanBodyBones.Neck);
        Add("Head", neck, new Vector3(0, 1.57f, 0), HumanBodyBones.Head);
        foreach (var side in new[] { -1, 1 })
        {
            var l = side < 0;
            var shoulder = Add(l ? "LeftShoulder" : "RightShoulder", upper, new Vector3(side * 0.05f, 1.42f, 0), l ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
            var arm = Add(l ? "LeftUpperArm" : "RightUpperArm", shoulder, new Vector3(side * 0.19f, 1.42f, 0), l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var fore = Add(l ? "LeftLowerArm" : "RightLowerArm", arm, new Vector3(side * 0.46f, 1.42f, 0), l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Add(l ? "LeftHand" : "RightHand", fore, new Vector3(side * 0.71f, 1.42f, 0), l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        }
        foreach (var side in new[] { -1, 1 })
        {
            var l = side < 0;
            var thigh = Add(l ? "LeftUpperLeg" : "RightUpperLeg", hips, new Vector3(side * 0.09f, 0.90f, 0), l ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            var shin = Add(l ? "LeftLowerLeg" : "RightLowerLeg", thigh, new Vector3(side * 0.09f, 0.49f, 0), l ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            var foot = Add(l ? "LeftFoot" : "RightFoot", shin, new Vector3(side * 0.09f, 0.085f, 0), l ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            Add(l ? "LeftToes" : "RightToes", foot, new Vector3(side * 0.09f, 0.03f, 0.13f), l ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
        }
        return list.ToArray();
    }

    public static int BoneIndex(string name)
    {
        for (var i = 0; i < Bones.Length; i++)
            if (Bones[i].Name == name)
                return i;
        throw new KeyNotFoundException(name);
    }

    // ---- The body ----

    internal enum Shape { RoundCone, Ellipsoid, RoundBox }

    public struct Part
    {
        internal Shape Shape;
        internal Vector3 A, B; // cone ends; ellipsoid / box centre in A
        internal float RA, RB; // cone radii; box rounding in RA
        internal Vector3 Radii; // ellipsoid radii; box half size
        public int Bone;
        public string Name;
    }

    public static readonly Part[] Parts;
    // Chains of parts blended in order (k: the blend size in metres for each step), and how each joins the core.
    static readonly (int[] parts, float[] k, float join)[] Groups;

    static MannequinModel()
    {
        var parts = new List<Part>();
        var byName = new Dictionary<string, int>();
        int Cone(string name, string bone, Vector3 a, Vector3 b, float ra, float rb)
        {
            parts.Add(new Part { Shape = Shape.RoundCone, A = a, B = b, RA = ra, RB = rb, Bone = BoneIndex(bone), Name = name });
            return byName[name] = parts.Count - 1;
        }
        int Ellipsoid(string name, string bone, Vector3 c, Vector3 r)
        {
            parts.Add(new Part { Shape = Shape.Ellipsoid, A = c, Radii = r, Bone = BoneIndex(bone), Name = name });
            return byName[name] = parts.Count - 1;
        }
        int Box(string name, string bone, Vector3 c, Vector3 half, float round)
        {
            parts.Add(new Part { Shape = Shape.RoundBox, A = c, Radii = half, RA = round, Bone = BoneIndex(bone), Name = name });
            return byName[name] = parts.Count - 1;
        }

        // Head: an egg, wider at the crown, on a slim neck.
        Ellipsoid("cranium", "Head", new Vector3(0, 1.672f, 0.005f), new Vector3(0.082f, 0.098f, 0.098f));
        Ellipsoid("jaw", "Head", new Vector3(0, 1.612f, 0.022f), new Vector3(0.062f, 0.068f, 0.072f));
        Cone("neck", "Neck", new Vector3(0, 1.43f, -0.005f), new Vector3(0, 1.58f, 0.0f), 0.052f, 0.043f);

        // Torso: chest, waist and pelvis volumes.
        Ellipsoid("chest", "UpperChest", new Vector3(0, 1.315f, 0.008f), new Vector3(0.165f, 0.135f, 0.105f));
        Ellipsoid("ribs", "Chest", new Vector3(0, 1.19f, 0.005f), new Vector3(0.14f, 0.11f, 0.095f));
        Ellipsoid("waist", "Spine", new Vector3(0, 1.065f, 0), new Vector3(0.125f, 0.09f, 0.085f));
        Ellipsoid("pelvis", "Hips", new Vector3(0, 0.935f, -0.005f), new Vector3(0.158f, 0.105f, 0.10f));
        // Shoulders: a rounded yoke from the neck out to the arm.
        foreach (var s in new[] { -1, 1 })
        {
            var side = s < 0 ? "L" : "R";
            var shoulderBone = s < 0 ? "LeftShoulder" : "RightShoulder";
            var armBone = s < 0 ? "LeftUpperArm" : "RightUpperArm";
            var foreBone = s < 0 ? "LeftLowerArm" : "RightLowerArm";
            var handBone = s < 0 ? "LeftHand" : "RightHand";
            Cone("yoke" + side, shoulderBone, new Vector3(s * 0.05f, 1.405f, 0), new Vector3(s * 0.17f, 1.41f, 0), 0.06f, 0.058f);
            Ellipsoid("delt" + side, armBone, new Vector3(s * 0.195f, 1.412f, 0), new Vector3(0.062f, 0.06f, 0.06f));
            Cone("arm" + side, armBone, new Vector3(s * 0.2f, 1.415f, 0), new Vector3(s * 0.455f, 1.42f, 0), 0.05f, 0.04f);
            Cone("fore" + side, foreBone, new Vector3(s * 0.46f, 1.42f, 0), new Vector3(s * 0.70f, 1.42f, 0), 0.04f, 0.028f);
            // A mitten hand with a thumb.
            Ellipsoid("palm" + side, handBone, new Vector3(s * 0.775f, 1.418f, 0.004f), new Vector3(0.075f, 0.022f, 0.042f));
            Cone("thumb" + side, handBone, new Vector3(s * 0.73f, 1.415f, 0.03f), new Vector3(s * 0.775f, 1.412f, 0.068f), 0.015f, 0.012f);
        }

        // Legs: tapered thighs and shins with a calf, and simple shoes.
        foreach (var s in new[] { -1, 1 })
        {
            var side = s < 0 ? "L" : "R";
            var thighBone = s < 0 ? "LeftUpperLeg" : "RightUpperLeg";
            var shinBone = s < 0 ? "LeftLowerLeg" : "RightLowerLeg";
            var footBone = s < 0 ? "LeftFoot" : "RightFoot";
            var toeBone = s < 0 ? "LeftToes" : "RightToes";
            Cone("thigh" + side, thighBone, new Vector3(s * 0.088f, 0.89f, 0), new Vector3(s * 0.09f, 0.50f, 0.005f), 0.08f, 0.05f);
            Cone("shin" + side, shinBone, new Vector3(s * 0.09f, 0.49f, 0.005f), new Vector3(s * 0.09f, 0.1f, 0), 0.048f, 0.032f);
            Ellipsoid("calf" + side, shinBone, new Vector3(s * 0.09f, 0.37f, -0.012f), new Vector3(0.048f, 0.1f, 0.05f));
            Box("heel" + side, footBone, new Vector3(s * 0.09f, 0.036f, 0.025f), new Vector3(0.03f, 0.036f, 0.075f), 0.02f);
            Box("toe" + side, toeBone, new Vector3(s * 0.09f, 0.022f, 0.13f), new Vector3(0.031f, 0.022f, 0.045f), 0.016f);
        }
        // How the parts blend: the core (torso, neck, shoulder yokes) is one smooth chain; the head, each arm and
        // each leg are chains of their own, each blended onto the core. Two limbs only meet with a plain union, so
        // the thighs and an arm and the chest never web together.
        (int[], float[]) Chain(params (string name, float k)[] steps) =>
            (System.Array.ConvertAll(steps, s => byName[s.name]), System.Array.ConvertAll(steps, s => s.k));
        var groups = new List<(int[] parts, float[] k, float join)>();
        var core = Chain(("pelvis", 0), ("waist", 0.06f), ("ribs", 0.06f), ("chest", 0.06f), ("neck", 0.05f), ("yokeL", 0.05f), ("yokeR", 0.05f));
        groups.Add((core.Item1, core.Item2, 0));
        void Limb(float join, params (string, float)[] steps) { var c = Chain(steps); groups.Add((c.Item1, c.Item2, join)); }
        Limb(0.03f, ("cranium", 0), ("jaw", 0.05f));
        foreach (var side in new[] { "L", "R" })
        {
            Limb(0.04f, ("delt" + side, 0), ("arm" + side, 0.04f), ("fore" + side, 0.03f), ("palm" + side, 0.03f), ("thumb" + side, 0.02f));
            Limb(0.05f, ("thigh" + side, 0), ("shin" + side, 0.03f), ("calf" + side, 0.04f), ("heel" + side, 0.04f), ("toe" + side, 0.03f));
        }
        Groups = groups.ToArray();
        Parts = parts.ToArray();
    }

    public static float PartDistance(int i, Vector3 p)
    {
        var part = Parts[i];
        switch (part.Shape)
        {
            case Shape.RoundCone: return RoundCone(p, part.A, part.B, part.RA, part.RB);
            case Shape.Ellipsoid: return Ellipsoid(p - part.A, part.Radii);
            default: return RoundBox(p - part.A, part.Radii, part.RA);
        }
    }

    /// <summary>Distance to the body's surface (negative inside), and each part's own distance in <paramref name="each"/>.</summary>
    public static float Distance(Vector3 p, float[] each)
    {
        for (var i = 0; i < Parts.Length; i++)
            each[i] = PartDistance(i, p);
        float Run(int g)
        {
            var (parts, k, _) = Groups[g];
            var v = each[parts[0]];
            for (var s = 1; s < parts.Length; s++)
                v = SmoothMin(v, each[parts[s]], k[s]);
            return v;
        }
        var core = Run(0);
        var d = core;
        for (var g = 1; g < Groups.Length; g++)
            d = Mathf.Min(d, SmoothMin(core, Run(g), Groups[g].join));
        return d;
    }

    public static Vector3 Gradient(Vector3 p, float[] scratch)
    {
        const float e = 0.0015f;
        return new Vector3(
            Distance(p + new Vector3(e, 0, 0), scratch) - Distance(p - new Vector3(e, 0, 0), scratch),
            Distance(p + new Vector3(0, e, 0), scratch) - Distance(p - new Vector3(0, e, 0), scratch),
            Distance(p + new Vector3(0, 0, e), scratch) - Distance(p - new Vector3(0, 0, e), scratch)).normalized;
    }

    static float SmoothMin(float a, float b, float k)
    {
        var h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
        return Mathf.Min(a, b) - h * h * k * 0.25f;
    }

    static float RoundCone(Vector3 p, Vector3 a, Vector3 b, float r1, float r2)
    {
        var ba = b - a;
        var l2 = Vector3.Dot(ba, ba);
        var rr = r1 - r2;
        var a2 = l2 - rr * rr;
        var il2 = 1f / l2;
        var pa = p - a;
        var y = Vector3.Dot(pa, ba);
        var z = y - l2;
        var x2 = (pa * l2 - ba * y).sqrMagnitude;
        var y2 = y * y * l2;
        var z2 = z * z * l2;
        var k = Mathf.Sign(rr) * rr * rr * x2;
        if (Mathf.Sign(z) * a2 * z2 > k) return Mathf.Sqrt(x2 + z2) * il2 - r2;
        if (Mathf.Sign(y) * a2 * y2 < k) return Mathf.Sqrt(x2 + y2) * il2 - r1;
        return (Mathf.Sqrt(x2 * a2 * il2) + y * rr) * il2 - r1;
    }

    static float Ellipsoid(Vector3 p, Vector3 r)
    {
        var k0 = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z).magnitude;
        var k1 = new Vector3(p.x / (r.x * r.x), p.y / (r.y * r.y), p.z / (r.z * r.z)).magnitude;
        return k1 < 1e-6f ? -Mathf.Min(r.x, Mathf.Min(r.y, r.z)) : k0 * (k0 - 1f) / k1;
    }

    static float RoundBox(Vector3 p, Vector3 half, float r)
    {
        var q = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - half + Vector3.one * r;
        var outside = new Vector3(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0), Mathf.Max(q.z, 0)).magnitude;
        return outside + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - r;
    }

    // ---- Meshing and skinning ----

    /// <summary>
    /// Meshes the body with surface nets on a grid of <paramref name="cell"/> metres, moves each vertex onto the
    /// surface, takes normals from the field, and skins every vertex to at most four bones: the bone of the part it
    /// lies on, blended only with that bone's parent and children.
    /// </summary>
    public static Mesh BuildMesh(float cell, Transform[] bones, Transform root)
    {
        var min = new Vector3(-0.9f, -0.02f, -0.17f);
        var max = new Vector3(0.9f, 1.8f, 0.22f);
        var nx = Mathf.CeilToInt((max.x - min.x) / cell) + 1;
        var ny = Mathf.CeilToInt((max.y - min.y) / cell) + 1;
        var nz = Mathf.CeilToInt((max.z - min.z) / cell) + 1;
        var field = new float[nx * ny * nz];
        var scratch = new float[Parts.Length];
        int Id(int i, int j, int k) => i + nx * (j + ny * k);
        Vector3 At(int i, int j, int k) => min + new Vector3(i, j, k) * cell;
        for (var k = 0; k < nz; k++)
        for (var j = 0; j < ny; j++)
        for (var i = 0; i < nx; i++)
            field[Id(i, j, k)] = Distance(At(i, j, k), scratch);

        // One vertex per cell that the surface crosses, at the mean of its edge crossings.
        var cellVertex = new int[(nx - 1) * (ny - 1) * (nz - 1)];
        int Cell(int i, int j, int k) => i + (nx - 1) * (j + (ny - 1) * k);
        var positions = new List<Vector3>();
        var corner = new float[8];
        for (var k = 0; k < nz - 1; k++)
        for (var j = 0; j < ny - 1; j++)
        for (var i = 0; i < nx - 1; i++)
        {
            var inside = 0;
            for (var c = 0; c < 8; c++)
            {
                corner[c] = field[Id(i + (c & 1), j + ((c >> 1) & 1), k + ((c >> 2) & 1))];
                if (corner[c] < 0)
                    inside++;
            }
            if (inside == 0 || inside == 8)
            {
                cellVertex[Cell(i, j, k)] = -1;
                continue;
            }
            var sum = Vector3.zero;
            var count = 0;
            for (var c = 0; c < 8; c++)
            for (var axis = 0; axis < 3; axis++)
            {
                var n = c | (1 << axis);
                if (n == c)
                    continue;
                if ((corner[c] < 0) == (corner[n] < 0))
                    continue;
                var t = corner[c] / (corner[c] - corner[n]);
                var a = new Vector3(c & 1, (c >> 1) & 1, (c >> 2) & 1);
                var b = new Vector3(n & 1, (n >> 1) & 1, (n >> 2) & 1);
                sum += Vector3.Lerp(a, b, t);
                count++;
            }
            var p = min + (new Vector3(i, j, k) + sum / count) * cell;
            // Onto the surface: a few steps along the field.
            for (var step = 0; step < 3; step++)
            {
                var d = Distance(p, scratch);
                p -= Gradient(p, scratch) * d;
            }
            cellVertex[Cell(i, j, k)] = positions.Count;
            positions.Add(p);
        }

        // A quad for every grid edge the surface crosses, joining the four cells around it.
        var triangles = new List<int>();
        void Quad(int v0, int v1, int v2, int v3)
        {
            if (v0 < 0 || v1 < 0 || v2 < 0 || v3 < 0)
                return;
            // Split along the shorter diagonal.
            if ((positions[v0] - positions[v2]).sqrMagnitude <= (positions[v1] - positions[v3]).sqrMagnitude)
            {
                triangles.Add(v0); triangles.Add(v1); triangles.Add(v2);
                triangles.Add(v0); triangles.Add(v2); triangles.Add(v3);
            }
            else
            {
                triangles.Add(v0); triangles.Add(v1); triangles.Add(v3);
                triangles.Add(v1); triangles.Add(v2); triangles.Add(v3);
            }
        }
        for (var k = 1; k < nz - 1; k++)
        for (var j = 1; j < ny - 1; j++)
        for (var i = 1; i < nx - 1; i++)
        {
            var inside = field[Id(i, j, k)] < 0;
            // Edge along x to (i+1, j, k): cells (i, j-1..j, k-1..k).
            if (i < nx - 1 && inside != field[Id(i + 1, j, k)] < 0)
            {
                int a = cellVertex[Cell(i, j - 1, k - 1)], b = cellVertex[Cell(i, j, k - 1)], c = cellVertex[Cell(i, j, k)], d = cellVertex[Cell(i, j - 1, k)];
                if (inside) Quad(a, b, c, d); else Quad(a, d, c, b);
            }
            if (j < ny - 1 && inside != field[Id(i, j + 1, k)] < 0)
            {
                int a = cellVertex[Cell(i - 1, j, k - 1)], b = cellVertex[Cell(i - 1, j, k)], c = cellVertex[Cell(i, j, k)], d = cellVertex[Cell(i, j, k - 1)];
                if (inside) Quad(a, b, c, d); else Quad(a, d, c, b);
            }
            if (k < nz - 1 && inside != field[Id(i, j, k + 1)] < 0)
            {
                int a = cellVertex[Cell(i - 1, j - 1, k)], b = cellVertex[Cell(i, j - 1, k)], c = cellVertex[Cell(i, j, k)], d = cellVertex[Cell(i - 1, j, k)];
                if (inside) Quad(a, b, c, d); else Quad(a, d, c, b);
            }
        }

        // Normals from the field; triangles that face inwards are turned round (the quad order above is a guess).
        var normals = new Vector3[positions.Count];
        for (var v = 0; v < positions.Count; v++)
            normals[v] = Gradient(positions[v], scratch);
        var flipped = 0;
        for (var t = 0; t < triangles.Count; t += 3)
        {
            var a = positions[triangles[t]];
            var face = Vector3.Cross(positions[triangles[t + 1]] - a, positions[triangles[t + 2]] - a);
            var outward = normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]];
            if (Vector3.Dot(face, outward) < 0)
            {
                (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                flipped++;
            }
        }
        LastFlipped = flipped;

        var mesh = new Mesh { name = "Mannequin" };
        mesh.indexFormat = positions.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.boneWeights = Weights(positions, scratch);
        var bind = new Matrix4x4[bones.Length];
        for (var b = 0; b < bones.Length; b++)
            bind[b] = bones[b].worldToLocalMatrix * root.localToWorldMatrix;
        mesh.bindposes = bind;
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    public static int LastFlipped { get; private set; }

    // How far (metres) the blend between two bones reaches past the point where their parts meet.
    const float WeightFalloff = 0.016f;

    static BoneWeight[] Weights(List<Vector3> positions, float[] scratch)
    {
        var weights = new BoneWeight[positions.Count];
        var perBone = new float[Bones.Length];
        for (var v = 0; v < positions.Count; v++)
        {
            Distance(positions[v], scratch);
            var owner = 0;
            for (var i = 1; i < Parts.Length; i++)
                if (scratch[i] < scratch[owner])
                    owner = i;
            var ownerBone = Parts[owner].Bone;
            var dMin = scratch[owner];
            System.Array.Clear(perBone, 0, perBone.Length);
            for (var i = 0; i < Parts.Length; i++)
            {
                var bone = Parts[i].Bone;
                if (bone != ownerBone && Bones[bone].Parent != ownerBone && Bones[ownerBone].Parent != bone)
                    continue;
                var w = Mathf.Exp(-(scratch[i] - dMin) / WeightFalloff);
                if (w > perBone[bone])
                    perBone[bone] = w;
            }
            // The four largest, normalised.
            var best = new int[] { -1, -1, -1, -1 };
            for (var b = 0; b < perBone.Length; b++)
            {
                if (perBone[b] < 0.01f)
                    continue;
                for (var s = 0; s < 4; s++)
                {
                    if (best[s] < 0 || perBone[b] > perBone[best[s]])
                    {
                        for (var m = 3; m > s; m--)
                            best[m] = best[m - 1];
                        best[s] = b;
                        break;
                    }
                }
            }
            float W(int s) => best[s] < 0 ? 0f : perBone[best[s]];
            var total = W(0) + W(1) + W(2) + W(3);
            weights[v] = new BoneWeight
            {
                boneIndex0 = Mathf.Max(best[0], 0), weight0 = W(0) / total,
                boneIndex1 = Mathf.Max(best[1], 0), weight1 = W(1) / total,
                boneIndex2 = Mathf.Max(best[2], 0), weight2 = W(2) / total,
                boneIndex3 = Mathf.Max(best[3], 0), weight3 = W(3) / total,
            };
        }
        return weights;
    }
}
