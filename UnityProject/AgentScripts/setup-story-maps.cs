// Builds the three story map assets under Assets/Data/StoryMaps and assigns them to the StoryMap scene.
var log = new System.Collections.Generic.List<string>();
const string folder = "Assets/Data/StoryMaps";
if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data")) UnityEditor.AssetDatabase.CreateFolder("Assets", "Data");
if (!UnityEditor.AssetDatabase.IsValidFolder(folder)) UnityEditor.AssetDatabase.CreateFolder("Assets/Data", "StoryMaps");

UnityEngine.Color C(string hex) { UnityEngine.ColorUtility.TryParseHtmlString(hex, out var c); return c; }
UnityEngine.Vector2 V(float x, float y) => new UnityEngine.Vector2(x, y);
StoryTerrainLayer L(StoryTerrainKind kind, string color, float size, params UnityEngine.Vector2[] points) =>
    new StoryTerrainLayer { kind = kind, color = C(color), size = size, points = new System.Collections.Generic.List<UnityEngine.Vector2>(points) };
StoryStageEntry S(string title, float x, float y, float bend, StoryRouteStyle style, params string[] lines)
{
    // lines: "speaker|text", or "|text" for narration.
    var stage = new StoryStageEntry { title = title, position = V(x, y), routeBend = bend, routeStyle = style };
    foreach (var line in lines)
    {
        var bar = line.IndexOf('|');
        stage.lines.Add(new StoryLineEntry { speaker = line.Substring(0, bar), text = line.Substring(bar + 1) });
    }
    return stage;
}
StorySpeaker P(string name, string color) => new StorySpeaker { name = name, color = C(color) };
var road = StoryRouteStyle.Road;
var sea = StoryRouteStyle.SeaRoute;

StoryMapAsset Save(string file, StoryMapAsset map)
{
    var path = folder + "/" + file + ".asset";
    var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapAsset>(path);
    if (existing != null)
    {
        UnityEditor.EditorUtility.CopySerialized(map, existing);
        existing.name = file; // CopySerialized also copies the new instance's empty name
        UnityEditor.EditorUtility.SetDirty(existing);
        UnityEngine.Object.DestroyImmediate(map);
        return existing;
    }
    UnityEditor.AssetDatabase.CreateAsset(map, path);
    return map;
}

// ---- 第1部: the original map, five stages across one continent ----
var m1 = UnityEngine.ScriptableObject.CreateInstance<StoryMapAsset>();
m1.partLabel = "第1部";
m1.title = "星見の塔へ";
m1.seaColor = C("#15303d");
m1.terrain.Add(L(StoryTerrainKind.Land, "#334a38", 1f,
    V(0.03f, 0.55f), V(0.06f, 0.30f), V(0.18f, 0.14f), V(0.34f, 0.12f), V(0.46f, 0.18f), V(0.60f, 0.10f), V(0.78f, 0.12f), V(0.93f, 0.22f),
    V(0.97f, 0.45f), V(0.95f, 0.74f), V(0.84f, 0.88f), V(0.66f, 0.84f), V(0.52f, 0.92f), V(0.36f, 0.86f), V(0.20f, 0.92f), V(0.07f, 0.82f)));
m1.terrain.Add(L(StoryTerrainKind.Area, "#786642", 1f,
    V(0.60f, 0.20f), V(0.72f, 0.16f), V(0.82f, 0.24f), V(0.80f, 0.40f), V(0.68f, 0.44f), V(0.59f, 0.36f)));
m1.terrain.Add(L(StoryTerrainKind.Trees, "#213826", 0.045f,
    V(0.22f, 0.24f), V(0.27f, 0.20f), V(0.33f, 0.23f), V(0.37f, 0.30f), V(0.24f, 0.44f), V(0.35f, 0.42f), V(0.20f, 0.34f), V(0.39f, 0.37f)));
m1.terrain.Add(L(StoryTerrainKind.River, "#599ecc", 7f,
    V(0.47f, 0.18f), V(0.44f, 0.34f), V(0.50f, 0.48f), V(0.47f, 0.60f), V(0.53f, 0.74f), V(0.52f, 0.92f)));
m1.terrain.Add(L(StoryTerrainKind.Peaks, "#5c616b", 0.07f, V(0.86f, 0.36f), V(0.91f, 0.40f), V(0.82f, 0.42f), V(0.88f, 0.70f)));
m1.speakers.Add(P("リオ", "#3d7fd6"));
m1.speakers.Add(P("ミナ", "#d65a8f"));
m1.speakers.Add(P("橋守", "#6f6a5c"));
m1.stages.Add(S("旅立ちの朝", 0.11f, 0.70f, 0f, road,
    "|丘のふもとの小さな村に、朝の鐘が鳴りひびいた。",
    "リオ|今日こそ出発だ。星見の塔まで、地図の道をたどっていこう。",
    "ミナ|待って、リオ！　ひとりで行くつもりだったでしょう？",
    "リオ|……ばれてたか。じゃあ、ふたりで行こう。"));
m1.stages.Add(S("霧の森", 0.30f, 0.34f, 0.16f, road,
    "|森に入ると、白い霧があたりを包みこんだ。",
    "ミナ|道が見えない……。この光る苔をたどれば出られるかも。",
    "リオ|苔は北に続いてる。地図の印とも合ってるぞ。"));
m1.stages.Add(S("古い石橋", 0.50f, 0.64f, -0.16f, road,
    "|谷にかかる石橋は、ところどころ崩れかけていた。",
    "橋守|渡るなら、ひとりずつ、ゆっくりとな。",
    "ミナ|先に行くね。……大丈夫、ちゃんと渡れる！",
    "リオ|よし、次はおれの番だ。"));
m1.stages.Add(S("砂の遺跡", 0.70f, 0.30f, 0.16f, road,
    "|砂に埋もれた遺跡の奥で、古い石板が光っていた。",
    "リオ|塔の紋章と同じ形だ。ここに鍵があったんだ。",
    "ミナ|石板が言ってる。「星の見える夜に、扉はひらく」って。"));
m1.stages.Add(S("星見の塔", 0.89f, 0.56f, -0.16f, road,
    "|夜。塔の扉が、星の光を受けて静かにひらいた。",
    "ミナ|見て、リオ。空がこんなに近い……。",
    "リオ|ここまで来られたのは、ミナがいたからだよ。",
    "|ふたりの旅は、ひとまずここで幕を下ろす。"));

// ---- 第2部: an archipelago, seven stages; crossings between islands are sea routes ----
var m2 = UnityEngine.ScriptableObject.CreateInstance<StoryMapAsset>();
m2.partLabel = "第2部";
m2.title = "群島をめぐる航海";
m2.seaColor = C("#123b52");
m2.terrain.Add(L(StoryTerrainKind.Trees, "#1b4a63", 0.012f,
    V(0.30f, 0.80f), V(0.33f, 0.84f), V(0.62f, 0.86f), V(0.66f, 0.40f), V(0.45f, 0.18f), V(0.92f, 0.20f), V(0.05f, 0.40f)));
m2.terrain.Add(L(StoryTerrainKind.Land, "#3f5b3a", 1f,
    V(0.04f, 0.62f), V(0.10f, 0.52f), V(0.20f, 0.55f), V(0.25f, 0.68f), V(0.18f, 0.84f), V(0.07f, 0.81f)));
m2.terrain.Add(L(StoryTerrainKind.Land, "#3f5b3a", 1f,
    V(0.13f, 0.17f), V(0.24f, 0.09f), V(0.34f, 0.16f), V(0.33f, 0.32f), V(0.21f, 0.37f), V(0.12f, 0.29f)));
m2.terrain.Add(L(StoryTerrainKind.Land, "#3f5b3a", 1f,
    V(0.33f, 0.42f), V(0.46f, 0.34f), V(0.59f, 0.43f), V(0.61f, 0.63f), V(0.53f, 0.78f), V(0.38f, 0.72f), V(0.31f, 0.56f)));
m2.terrain.Add(L(StoryTerrainKind.Land, "#3f5b3a", 1f,
    V(0.62f, 0.12f), V(0.74f, 0.07f), V(0.83f, 0.15f), V(0.79f, 0.31f), V(0.65f, 0.31f)));
m2.terrain.Add(L(StoryTerrainKind.Land, "#3f5b3a", 1f,
    V(0.73f, 0.50f), V(0.86f, 0.43f), V(0.97f, 0.55f), V(0.96f, 0.82f), V(0.84f, 0.90f), V(0.73f, 0.75f)));
m2.terrain.Add(L(StoryTerrainKind.Area, "#b8a36e", 1f,
    V(0.40f, 0.66f), V(0.47f, 0.70f), V(0.53f, 0.74f), V(0.44f, 0.75f)));
m2.terrain.Add(L(StoryTerrainKind.Area, "#b8a36e", 1f,
    V(0.08f, 0.76f), V(0.15f, 0.79f), V(0.12f, 0.83f), V(0.06f, 0.80f)));
m2.terrain.Add(L(StoryTerrainKind.Trees, "#25402a", 0.03f,
    V(0.44f, 0.44f), V(0.49f, 0.42f), V(0.56f, 0.50f), V(0.36f, 0.58f), V(0.58f, 0.56f), V(0.27f, 0.20f), V(0.30f, 0.27f)));
m2.terrain.Add(L(StoryTerrainKind.Peaks, "#4d413a", 0.085f, V(0.89f, 0.58f)));
m2.speakers.Add(P("リオ", "#3d7fd6"));
m2.speakers.Add(P("ミナ", "#d65a8f"));
m2.speakers.Add(P("船長", "#c9853a"));
m2.speakers.Add(P("灯台守", "#7a8f9c"));
m2.stages.Add(S("港町", 0.13f, 0.66f, 0f, road,
    "|塔の扉の向こうには、まだ知らない海が広がっていた。",
    "船長|おまえたちが星見の塔の旅人か。乗りな、島々を案内してやる。",
    "ミナ|海の地図、はじめて見た……島がいっぱい！"));
m2.stages.Add(S("灯台の岬", 0.22f, 0.24f, -0.20f, sea,
    "|岬の灯台は、昼でもかすかに光っていた。",
    "灯台守|この灯りは、迷った船のためのものさ。",
    "リオ|次の島への道しるべにもなりそうだ。"));
m2.stages.Add(S("珊瑚の浜", 0.41f, 0.47f, 0.18f, sea,
    "|白い浜辺に、色とりどりの珊瑚が打ち寄せられていた。",
    "ミナ|この珊瑚、地図と同じ模様が刻まれてる。",
    "リオ|島の奥へ続く道があるな。"));
m2.stages.Add(S("椰子の森", 0.52f, 0.63f, -0.30f, road,
    "|椰子の葉が揺れるたびに、木漏れ日が地面で踊った。",
    "ミナ|森の真ん中に、古い祠がある。",
    "リオ|祠の印は北東の島を指してる。"));
m2.stages.Add(S("風の見張り台", 0.72f, 0.19f, 0.22f, sea,
    "|強い風の中、見張り台の上から海を見渡した。",
    "船長|見ろ、東の島に煙が上がってる。",
    "ミナ|火山……？　それとも、だれかの合図？"));
m2.stages.Add(S("沈没船の入江", 0.81f, 0.55f, -0.18f, sea,
    "|入江の浅瀬に、古い帆船が横たわっていた。",
    "リオ|船倉に日誌が残ってる。「竜の眠る島」……。",
    "船長|昔話だと思っていたがな。"));
m2.stages.Add(S("竜の眠る島", 0.86f, 0.78f, 0.25f, road,
    "|火山のふもとで、岩のような竜が静かに眠っていた。",
    "ミナ|起こさないように、そっと……。",
    "リオ|竜のうろこが、星の光で道を照らしてる。次は山だ。",
    "|航海は、ここでひと区切り。"));

// ---- 第3部: a snowy mountain, four stages that zigzag up to the summit ----
var m3 = UnityEngine.ScriptableObject.CreateInstance<StoryMapAsset>();
m3.partLabel = "第3部";
m3.title = "雪嶺の頂へ";
m3.seaColor = C("#151a26");
m3.terrain.Add(L(StoryTerrainKind.Peaks, "#262c3a", 0.16f, V(0.10f, 0.30f), V(0.90f, 0.26f), V(0.97f, 0.46f)));
m3.terrain.Add(L(StoryTerrainKind.Land, "#4a5260", 1f,
    V(0.03f, 0.98f), V(0.10f, 0.62f), V(0.24f, 0.42f), V(0.40f, 0.18f), V(0.56f, 0.03f), V(0.72f, 0.10f), V(0.84f, 0.36f),
    V(0.93f, 0.62f), V(0.98f, 0.98f)));
m3.terrain.Add(L(StoryTerrainKind.Area, "#d4dbe6", 1f,
    V(0.42f, 0.24f), V(0.54f, 0.08f), V(0.70f, 0.14f), V(0.78f, 0.34f), V(0.62f, 0.30f), V(0.50f, 0.36f)));
m3.terrain.Add(L(StoryTerrainKind.Area, "#b9c3d1", 1f,
    V(0.20f, 0.44f), V(0.32f, 0.32f), V(0.42f, 0.40f), V(0.36f, 0.50f), V(0.22f, 0.52f)));
m3.terrain.Add(L(StoryTerrainKind.River, "#a9d6f0", 10f, V(0.74f, 0.38f), V(0.70f, 0.48f), V(0.73f, 0.58f), V(0.70f, 0.70f)));
m3.terrain.Add(L(StoryTerrainKind.Trees, "#22382d", 0.03f,
    V(0.10f, 0.88f), V(0.14f, 0.92f), V(0.30f, 0.86f), V(0.36f, 0.91f), V(0.44f, 0.84f), V(0.80f, 0.86f), V(0.86f, 0.90f), V(0.56f, 0.90f)));
m3.speakers.Add(P("リオ", "#3d7fd6"));
m3.speakers.Add(P("ミナ", "#d65a8f"));
m3.speakers.Add(P("案内人", "#5c9a6e"));
m3.stages.Add(S("麓の山小屋", 0.22f, 0.80f, 0f, road,
    "|山小屋の暖炉で、凍えた手をあたためた。",
    "案内人|竜の島から来たのか。頂上へは、ジグザグの道しかないぞ。",
    "ミナ|ジグザグでも、のぼればいつか着くよね。"));
m3.stages.Add(S("氷の滝", 0.66f, 0.62f, 0.25f, road,
    "|凍りついた滝が、青白く光っていた。",
    "リオ|氷の中に、星の形の石が閉じこめられてる。",
    "ミナ|割らずに持っていけないかな……あ、溶けてきた！"));
m3.stages.Add(S("吹雪の尾根", 0.30f, 0.37f, -0.25f, road,
    "|尾根に出ると、吹雪で前がほとんど見えなくなった。",
    "案内人|ロープを離すなよ！",
    "リオ|ミナ、星の石が光ってる。道を教えてくれてるんだ。"));
m3.stages.Add(S("雪嶺の頂", 0.60f, 0.15f, 0.22f, road,
    "|頂上に着いたとき、雲の切れ間から朝日がのぼった。",
    "ミナ|ここからなら、今まで通ってきた道が全部見える。",
    "リオ|塔も、島も、ちゃんとつながってたんだな。",
    "|三つの旅が、ひとつの地図になった。"));

var maps = new[] { Save("Part1_StarTower", m1), Save("Part2_Archipelago", m2), Save("Part3_SnowPeak", m3) };
var paths = System.Array.ConvertAll(maps, UnityEditor.AssetDatabase.GetAssetPath);
UnityEditor.AssetDatabase.SaveAssets();
log.Add("maps=" + string.Join(",", System.Array.ConvertAll(maps, m => m.name + ":" + m.stages.Count)));

// Assign them to the scene's controller. OpenScene unloads the assets loaded above, so load them again by path afterwards.
UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Verification/StoryMap.unity");
var controller = UnityEngine.Object.FindAnyObjectByType<StoryMapScreenController>();
var so = new UnityEditor.SerializedObject(controller);
var list = so.FindProperty("maps");
list.arraySize = maps.Length;
for (var i = 0; i < maps.Length; i++)
    list.GetArrayElementAtIndex(i).objectReferenceValue = UnityEditor.AssetDatabase.LoadAssetAtPath<StoryMapAsset>(paths[i]);
so.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
log.Add("scene saved=" + UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene) + " maps in scene=" + string.Join(",", System.Linq.Enumerable.Select(controller.Maps, m => m != null ? m.name : "null")));
return string.Join(" | ", log);
