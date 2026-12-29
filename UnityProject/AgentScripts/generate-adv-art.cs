// Generates original placeholder art for the Adventure scene: one character in five expressions (768x1152, transparent)
// and three backgrounds (1920x1080). Plain shapes from signed distances, anti-aliased. Replace them with real art by
// assigning other sprites in the scenario asset; nothing depends on these files beyond that.
var folder = "Assets/Data/Adventure/Art";
System.IO.Directory.CreateDirectory(folder);
var log = new System.Collections.Generic.List<string>();

UnityEngine.Color C(string hex) { UnityEngine.ColorUtility.TryParseHtmlString(hex, out var c); return c; }
float Cov(float d) => UnityEngine.Mathf.Clamp01(0.5f - d);
float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
{
    var px = (x - cx) / rx; var py = (y - cy) / ry;
    var k = UnityEngine.Mathf.Sqrt(px * px + py * py);
    return (k - 1f) * UnityEngine.Mathf.Min(rx, ry);
}
float Box(float x, float y, float x0, float y0, float x1, float y1, float r)
{
    var cx = (x0 + x1) / 2f; var cy = (y0 + y1) / 2f;
    var hx = (x1 - x0) / 2f - r; var hy = (y1 - y0) / 2f - r;
    var qx = UnityEngine.Mathf.Abs(x - cx) - hx; var qy = UnityEngine.Mathf.Abs(y - cy) - hy;
    var ox = UnityEngine.Mathf.Max(qx, 0f); var oy = UnityEngine.Mathf.Max(qy, 0f);
    return UnityEngine.Mathf.Sqrt(ox * ox + oy * oy) + UnityEngine.Mathf.Min(UnityEngine.Mathf.Max(qx, qy), 0f) - r;
}
float Segment(float x, float y, float ax, float ay, float bx, float by, float r)
{
    var pax = x - ax; var pay = y - ay; var bax = bx - ax; var bay = by - ay;
    var h = UnityEngine.Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
    var dx = pax - bax * h; var dy = pay - bay * h;
    return UnityEngine.Mathf.Sqrt(dx * dx + dy * dy) - r;
}
// A polyline through points (as a flat array), with round ends: arcs, brows and mouths.
float Poly(float x, float y, float[] p, float r)
{
    var d = float.MaxValue;
    for (var i = 0; i + 3 < p.Length; i += 2)
        d = UnityEngine.Mathf.Min(d, Segment(x, y, p[i], p[i + 1], p[i + 2], p[i + 3], r));
    return d;
}
float[] Arc(float cx, float cy, float rx, float ry, float from, float to, int steps = 14)
{
    var p = new float[(steps + 1) * 2];
    for (var i = 0; i <= steps; i++)
    {
        var a = UnityEngine.Mathf.Lerp(from, to, i / (float)steps) * UnityEngine.Mathf.Deg2Rad;
        p[i * 2] = cx + UnityEngine.Mathf.Cos(a) * rx;
        p[i * 2 + 1] = cy + UnityEngine.Mathf.Sin(a) * ry;
    }
    return p;
}
UnityEngine.Color Over(UnityEngine.Color dst, UnityEngine.Color src, float a)
{
    a *= src.a;
    var outA = a + dst.a * (1f - a);
    if (outA <= 0f) return new UnityEngine.Color(0, 0, 0, 0);
    var rgb = ((UnityEngine.Vector4)src * a + (UnityEngine.Vector4)dst * dst.a * (1f - a)) / outA;
    return new UnityEngine.Color(rgb.x, rgb.y, rgb.z, outA);
}
void Save(UnityEngine.Color[] px, int w, int h, string name)
{
    var tex = new UnityEngine.Texture2D(w, h, UnityEngine.TextureFormat.RGBA32, false);
    // Texture rows go bottom-up; the drawing is top-down.
    var flipped = new UnityEngine.Color[px.Length];
    for (var y = 0; y < h; y++) System.Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
    tex.SetPixels(flipped);
    tex.Apply();
    System.IO.File.WriteAllBytes(folder + "/" + name + ".png", tex.EncodeToPNG());
    UnityEngine.Object.DestroyImmediate(tex);
    log.Add(name);
}

// ---- The character ----
const int W = 768, H = 1152;
var hair = C("#3d2b52"); var hairLight = C("#5b4479"); var skin = C("#ffe4d6"); var skinShade = C("#f3c7b5");
var line = C("#2a1c33"); var navy = C("#2d3c6e"); var navyDark = C("#222d55"); var white = C("#f6f7fb");
var ribbon = C("#d9485c"); var iris = C("#7a55d6"); var irisDark = C("#3e2a7a"); var blush = new UnityEngine.Color(1f, 0.45f, 0.5f, 0.35f);
var mouthColor = C("#a8434f");

// Silhouette parts as distance functions: (x, y) -> distance, negative inside.
float BackHair(float x, float y) => UnityEngine.Mathf.Min(Ellipse(x, y, 384, 360, 240, 262), Box(x, y, 150, 360, 618, 860, 120));
float Neck(float x, float y) => Box(x, y, 338, 520, 430, 690, 30);
float Body(float x, float y)
{
    // Shoulders widening to the bottom edge.
    var t = UnityEngine.Mathf.Clamp01((y - 660f) / 420f);
    var half = UnityEngine.Mathf.Lerp(170f, 330f, UnityEngine.Mathf.Sqrt(t));
    var d = UnityEngine.Mathf.Abs(x - 384f) - half;
    return UnityEngine.Mathf.Max(d, 660f - y + (y < 760f ? 0f : 0f)) - 0f;
}
float Face(float x, float y) => Ellipse(x, y, 384, 410, 168, 196);
float Bangs(float x, float y)
{
    var d = Ellipse(x, y, 384, 300, 196, 120);
    // Fringe strands hanging over the forehead.
    d = UnityEngine.Mathf.Min(d, Ellipse(x, y, 300, 350, 70, 75));
    d = UnityEngine.Mathf.Min(d, Ellipse(x, y, 392, 345, 64, 70));
    d = UnityEngine.Mathf.Min(d, Ellipse(x, y, 476, 352, 66, 76));
    d = UnityEngine.Mathf.Min(d, Ellipse(x, y, 214, 430, 34, 150));
    d = UnityEngine.Mathf.Min(d, Ellipse(x, y, 554, 430, 34, 150));
    return d;
}

var basePx = new UnityEngine.Color[W * H];
for (var y = 0; y < H; y++)
for (var x = 0; x < W; x++)
{
    var c = new UnityEngine.Color(0, 0, 0, 0);
    float fx = x + 0.5f, fy = y + 0.5f;
    var silhouette = UnityEngine.Mathf.Min(UnityEngine.Mathf.Min(BackHair(fx, fy), Body(fx, fy)), UnityEngine.Mathf.Min(Face(fx, fy), Neck(fx, fy)));
    c = Over(c, line, Cov(silhouette - 5f)); // outline
    c = Over(c, hair, Cov(BackHair(fx, fy)));
    c = Over(c, skin, Cov(Neck(fx, fy)));
    c = Over(c, skinShade, Cov(UnityEngine.Mathf.Max(Neck(fx, fy), Ellipse(fx, fy, 384, 560, 120, 50))));
    var body = Body(fx, fy);
    c = Over(c, line, Cov(body - 4f) * Cov(-silhouette + 6f));
    c = Over(c, navy, Cov(body));
    c = Over(c, navyDark, Cov(UnityEngine.Mathf.Max(body, -Box(fx, fy, 230, 0, 538, 1200, 0))) * 0.6f);
    // Sailor collar: a white V with a navy stripe, and a ribbon.
    // The V neckline points down to the ribbon: skin inside, a white band along its edges.
    var dx = UnityEngine.Mathf.Abs(fx - 384f);
    var vWhite = UnityEngine.Mathf.Max(body, UnityEngine.Mathf.Max(dx - (840f - fy) * 0.78f, 650f - fy));
    c = Over(c, white, Cov(vWhite));
    var vSkin = UnityEngine.Mathf.Max(body + 4f, UnityEngine.Mathf.Max(dx - (800f - fy) * 0.62f, 640f - fy));
    c = Over(c, skin, Cov(vSkin));
    c = Over(c, navy, Cov(UnityEngine.Mathf.Max(UnityEngine.Mathf.Abs(dx - (826f - fy) * 0.72f) - 3f, UnityEngine.Mathf.Max(body + 2f, 660f - fy))));
    c = Over(c, line, Cov(Ellipse(fx, fy, 384, 812, 34, 30) - 3f));
    c = Over(c, ribbon, Cov(Ellipse(fx, fy, 384, 812, 34, 30)));
    c = Over(c, line, Cov(Ellipse(fx, fy, 318, 800, 62, 34) - 3f));
    c = Over(c, ribbon, Cov(Ellipse(fx, fy, 318, 800, 62, 34)));
    c = Over(c, line, Cov(Ellipse(fx, fy, 450, 800, 62, 34) - 3f));
    c = Over(c, ribbon, Cov(Ellipse(fx, fy, 450, 800, 62, 34)));
    c = Over(c, ribbon, Cov(Ellipse(fx, fy, 384, 812, 34, 30)));
    // Face, then the fringe over it, with a highlight band.
    c = Over(c, skin, Cov(Face(fx, fy)));
    var bangs = UnityEngine.Mathf.Max(Bangs(fx, fy), -BackHair(fx, fy) - 0f);
    c = Over(c, line, Cov(Bangs(fx, fy) - 3f) * Cov(-Face(fx, fy) + 40f));
    c = Over(c, hair, Cov(Bangs(fx, fy)));
    c = Over(c, hairLight, Cov(UnityEngine.Mathf.Max(Bangs(fx, fy) + 10f, UnityEngine.Mathf.Max(UnityEngine.Mathf.Abs(Ellipse(fx, fy, 384, 300, 150, 92)) - 6f, UnityEngine.Mathf.Max(fy - 285f, fx - 430f)))));
    basePx[y * W + x] = c;
}

// The face for each expression, drawn over the base in the face's box only.
void Eye(ref UnityEngine.Color c, float fx, float fy, float cx, float cy, float open, float slant, bool left)
{
    // An oval eye; `open` scales its height, `slant` lowers the outer (sad) or inner (angry) top edge.
    var d = Ellipse(fx, fy, cx, cy, 34, 42 * open);
    var side = left ? -1f : 1f;
    var lid = cy - 42f * open + 6f + slant * ((fx - cx) * side) * 0.5f;
    d = UnityEngine.Mathf.Max(d, lid - fy);
    c = Over(c, line, Cov(d - 4f));
    c = Over(c, white, Cov(d));
    var irisD = UnityEngine.Mathf.Max(Ellipse(fx, fy, cx, cy + 4, 25, 33 * UnityEngine.Mathf.Max(open, 0.6f)), d);
    c = Over(c, iris, Cov(irisD));
    c = Over(c, irisDark, Cov(UnityEngine.Mathf.Max(Ellipse(fx, fy, cx, cy + 6, 12, 16), d)));
    c = Over(c, white, Cov(UnityEngine.Mathf.Max(Ellipse(fx, fy, cx - 9, cy - 10, 8, 9), d)));
    c = Over(c, line, Cov(UnityEngine.Mathf.Max(UnityEngine.Mathf.Abs(fy - lid) - 3.5f, Ellipse(fx, fy, cx, cy, 40, 50 * open))));
}
var expressions = new[] { "normal", "smile", "surprised", "angry", "sad" };
foreach (var expr in expressions)
{
    var px = (UnityEngine.Color[])basePx.Clone();
    for (var y = 330; y < 600; y++)
    for (var x = 220; x < 550; x++)
    {
        float fx = x + 0.5f, fy = y + 0.5f;
        var c = px[y * W + x];
        if (Face(fx, fy) > 0f) continue;
        switch (expr)
        {
            case "normal":
                Eye(ref c, fx, fy, 318, 440, 1f, 0f, true); Eye(ref c, fx, fy, 450, 440, 1f, 0f, false);
                c = Over(c, line, Cov(Poly(fx, fy, new float[] { 280, 378, 318, 370, 352, 376 }, 4.5f)));
                c = Over(c, line, Cov(Poly(fx, fy, new float[] { 416, 376, 450, 370, 488, 378 }, 4.5f)));
                c = Over(c, mouthColor, Cov(Poly(fx, fy, Arc(384, 518, 22, 8, 20, 160), 3.5f)));
                break;
            case "smile":
                // Closed, happy eyes (upward arcs), raised brows, an open smile and blush.
                c = Over(c, line, Cov(Poly(fx, fy, Arc(318, 452, 32, 26, 200, 340), 5f)));
                c = Over(c, line, Cov(Poly(fx, fy, Arc(450, 452, 32, 26, 200, 340), 5f)));
                c = Over(c, line, Cov(Poly(fx, fy, new float[] { 282, 372, 318, 362, 352, 370 }, 4.5f)));
                c = Over(c, line, Cov(Poly(fx, fy, new float[] { 416, 370, 450, 362, 486, 372 }, 4.5f)));
                c = Over(c, blush, Cov(Ellipse(fx, fy, 280, 492, 34, 16)));
                c = Over(c, blush, Cov(Ellipse(fx, fy, 488, 492, 34, 16)));
                var smile = UnityEngine.Mathf.Max(Ellipse(fx, fy, 384, 506, 34, 30), 506 - fy);
                c = Over(c, line, Cov(smile - 3.5f));
                c = Over(c, mouthColor, Cov(smile));
                c = Over(c, C("#e8828c"), Cov(UnityEngine.Mathf.Max(Ellipse(fx, fy, 384, 530, 20, 10), smile)));
                break;
            case "surprised":
                Eye(ref c, fx, fy, 318, 436, 1.18f, 0f, true); Eye(ref c, fx, fy, 450, 436, 1.18f, 0f, false);
                c = Over(c, line, Cov(Poly(fx, fy, Arc(318, 380, 34, 14, 200, 340), 4.5f)));
                c = Over(c, line, Cov(Poly(fx, fy, Arc(450, 380, 34, 14, 200, 340), 4.5f)));
                var o = Ellipse(fx, fy, 384, 524, 16, 20);
                c = Over(c, line, Cov(o - 3.5f));
                c = Over(c, mouthColor, Cov(o));
                break;
            case "angry":
                Eye(ref c, fx, fy, 318, 444, 0.85f, -0.9f, true); Eye(ref c, fx, fy, 450, 444, 0.85f, -0.9f, false);
                c = Over(c, line, Cov(Poly(fx, fy, new float[] { 280, 372, 350, 398 }, 6f)));
                c = Over(c, line, Cov(Poly(fx, fy, new float[] { 418, 398, 488, 372 }, 6f)));
                c = Over(c, mouthColor, Cov(Poly(fx, fy, Arc(384, 538, 24, 12, 200, 340), 4f)));
                break;
            case "sad":
                Eye(ref c, fx, fy, 318, 446, 0.8f, 0.9f, true); Eye(ref c, fx, fy, 450, 446, 0.8f, 0.9f, false);
                c = Over(c, line, Cov(Poly(fx, fy, new float[] { 284, 384, 350, 368 }, 4.5f)));
                c = Over(c, line, Cov(Poly(fx, fy, new float[] { 418, 368, 484, 384 }, 4.5f)));
                c = Over(c, mouthColor, Cov(Poly(fx, fy, new float[] { 362, 532, 374, 526, 384, 530, 394, 526, 406, 532 }, 3.5f)));
                c = Over(c, new UnityEngine.Color(0.55f, 0.75f, 1f, 0.8f), Cov(Ellipse(fx, fy, 352, 500, 7, 13)));
                break;
        }
        px[y * W + x] = c;
    }
    Save(px, W, H, "mina_" + expr);
}

// ---- Backgrounds ----
const int BW = 1920, BH = 1080;
UnityEngine.Color Grad(UnityEngine.Color a, UnityEngine.Color b, float t) => UnityEngine.Color.Lerp(a, b, UnityEngine.Mathf.Clamp01(t));
float Hash(int x, int y) { var n = x * 374761393 + y * 668265263; n = (n ^ (n >> 13)) * 1274126177; return ((n ^ (n >> 16)) & 0xffff) / 65535f; }

UnityEngine.Color[] Background(System.Func<float, float, UnityEngine.Color> shade)
{
    var px = new UnityEngine.Color[BW * BH];
    for (var y = 0; y < BH; y++)
    for (var x = 0; x < BW; x++)
        px[y * BW + x] = shade(x + 0.5f, y + 0.5f);
    return px;
}

// 1. A classroom after school: warm light through the windows, a blackboard, desks.
Save(Background((x, y) =>
{
    var c = Grad(C("#c98a5a"), C("#8a5a3e"), y / 760f);
    for (var i = 0; i < 3; i++)
    {
        var x0 = 980f + i * 300f;
        var win = Box(x, y, x0, 130, x0 + 250, 560, 6);
        var sky = Grad(C("#ffd08a"), C("#f07a52"), (y - 130f) / 430f);
        c = Over(c, C("#5a3a28"), Cov(win - 12f));
        c = Over(c, sky, Cov(win));
        c = Over(c, C("#5a3a28"), Cov(UnityEngine.Mathf.Max(win, UnityEngine.Mathf.Abs(x - (x0 + 125f)) - 6f)));
    }
    c = Over(c, C("#4a2f22"), Cov(Box(x, y, 120, 170, 860, 590, 8) - 14f));
    c = Over(c, C("#2f4d3c"), Cov(Box(x, y, 120, 170, 860, 590, 8)));
    c = Over(c, new UnityEngine.Color(1, 1, 1, 0.35f), Cov(Poly(x, y, new float[] { 220, 300, 420, 290, 560, 310 }, 4f)));
    c = Over(c, new UnityEngine.Color(1, 1, 1, 0.3f), Cov(Poly(x, y, new float[] { 220, 380, 380, 372, 470, 390 }, 4f)));
    c = Over(c, Grad(C("#7a4a30"), C("#4e2e1e"), (y - 760f) / 320f), Cov(760f - y));
    for (var i = 0; i < 5; i++)
    {
        var dx = 80f + i * 380f;
        c = Over(c, C("#3a2418"), Cov(Box(x, y, dx, 800, dx + 300, 840, 8)));
        c = Over(c, C("#2c1a12"), Cov(Box(x, y, dx + 20, 840, dx + 40, 1000, 4)));
        c = Over(c, C("#2c1a12"), Cov(Box(x, y, dx + 260, 840, dx + 280, 1000, 4)));
    }
    // Light falling in from the windows.
    var beam = UnityEngine.Mathf.Clamp01(1f - UnityEngine.Mathf.Abs((x - 1300f) - (y - 560f) * 0.6f) / 520f) * UnityEngine.Mathf.Clamp01((y - 560f) / 300f);
    return Over(c, new UnityEngine.Color(1f, 0.8f, 0.5f, 1f), beam * 0.18f);
}), BW, BH, "bg_classroom");

// 2. A street at night: stars, buildings with lit windows, a street lamp.
Save(Background((x, y) =>
{
    var c = Grad(C("#0b1230"), C("#2a2350"), y / 700f);
    if (Hash((int)x / 3, (int)y / 3) > 0.9985f && y < 600f) c = Over(c, C("#ffffff"), 0.8f);
    for (var i = 0; i < 9; i++)
    {
        var bx = i * 230f - 40f;
        var top = 300f + Hash(i, 7) * 260f;
        var building = Box(x, y, bx, top, bx + 210f, 1200f, 4);
        c = Over(c, C("#141a33"), Cov(building));
        var wx = (int)((x - bx - 24f) / 46f); var wy = (int)((y - top - 30f) / 60f);
        var inWin = Box(x, y, bx + 24f + wx * 46f, top + 30f + wy * 60f, bx + 24f + wx * 46f + 26f, top + 30f + wy * 60f + 34f, 3);
        if (building < -10f && wx >= 0 && wx < 4 && wy >= 0 && Hash(i * 31 + wx, wy) > 0.55f)
            c = Over(c, C("#ffd27a"), Cov(inWin) * 0.9f);
    }
    c = Over(c, C("#1c1f2e"), Cov(880f - y));
    var lamp = UnityEngine.Mathf.Sqrt((x - 1500f) * (x - 1500f) + (y - 430f) * (y - 430f));
    c = Over(c, new UnityEngine.Color(1f, 0.85f, 0.55f, 1f), UnityEngine.Mathf.Clamp01(1f - lamp / 420f) * 0.35f);
    c = Over(c, C("#0d0f18"), Cov(Box(x, y, 1490, 430, 1510, 900, 4)));
    c = Over(c, C("#fff1c4"), Cov(Ellipse(x, y, 1500, 430, 26, 18)));
    return c;
}), BW, BH, "bg_street_night");

// 3. A school rooftop by day: sky, clouds, a fence.
Save(Background((x, y) =>
{
    var c = Grad(C("#4f9be8"), C("#bfe2ff"), y / 760f);
    foreach (var (cx, cy, s) in new[] { (360f, 220f, 1f), (1220f, 160f, 1.3f), (1650f, 330f, 0.8f), (760f, 380f, 0.7f) })
    {
        var cloud = UnityEngine.Mathf.Min(Ellipse(x, y, cx, cy, 160 * s, 60 * s), UnityEngine.Mathf.Min(Ellipse(x, y, cx - 90 * s, cy + 20 * s, 100 * s, 50 * s), Ellipse(x, y, cx + 80 * s, cy - 20 * s, 110 * s, 70 * s)));
        c = Over(c, new UnityEngine.Color(1, 1, 1, 0.92f), UnityEngine.Mathf.Clamp01(-cloud / 18f));
    }
    c = Over(c, C("#9aa3ad"), Cov(820f - y));
    c = Over(c, C("#7e8792"), Cov(UnityEngine.Mathf.Abs(y - 820f) - 6f));
    var fence = UnityEngine.Mathf.Min(UnityEngine.Mathf.Abs(((x + 1000f) % 60f) - 30f) - 2.5f, UnityEngine.Mathf.Abs(((x + y + 2000f) % 60f) - 30f) - 2f);
    c = Over(c, C("#4b5560"), Cov(UnityEngine.Mathf.Max(fence, UnityEngine.Mathf.Max(560f - y, y - 820f))) * 0.85f);
    c = Over(c, C("#3a434d"), Cov(UnityEngine.Mathf.Abs(y - 560f) - 7f));
    return c;
}), BW, BH, "bg_rooftop");

UnityEditor.AssetDatabase.Refresh();
foreach (var name in log)
{
    var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(folder + "/" + name + ".png");
    importer.textureType = UnityEditor.TextureImporterType.Sprite;
    importer.spriteImportMode = UnityEditor.SpriteImportMode.Single;
    importer.alphaIsTransparency = true;
    importer.mipmapEnabled = false;
    importer.maxTextureSize = 2048;
    importer.SaveAndReimport();
}
return "generated " + string.Join(", ", log);
