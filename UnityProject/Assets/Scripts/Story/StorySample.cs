using UnityEngine;

/// <summary>Placeholder story for the verification scene: five chapters in a straight line across the map.</summary>
public static class StorySample
{
    public static StoryChapter[] Create() => new[]
    {
        new StoryChapter("旅立ちの朝", new Vector2(0.11f, 0.70f),
            new StoryLine("", "丘のふもとの小さな村に、朝の鐘が鳴りひびいた。"),
            new StoryLine("リオ", "今日こそ出発だ。星見の塔まで、地図の道をたどっていこう。"),
            new StoryLine("ミナ", "待って、リオ！　ひとりで行くつもりだったでしょう？"),
            new StoryLine("リオ", "……ばれてたか。じゃあ、ふたりで行こう。")),
        new StoryChapter("霧の森", new Vector2(0.30f, 0.34f),
            new StoryLine("", "森に入ると、白い霧があたりを包みこんだ。"),
            new StoryLine("ミナ", "道が見えない……。この光る苔をたどれば出られるかも。"),
            new StoryLine("リオ", "苔は北に続いてる。地図の印とも合ってるぞ。")),
        new StoryChapter("古い石橋", new Vector2(0.50f, 0.64f),
            new StoryLine("", "谷にかかる石橋は、ところどころ崩れかけていた。"),
            new StoryLine("橋守", "渡るなら、ひとりずつ、ゆっくりとな。"),
            new StoryLine("ミナ", "先に行くね。……大丈夫、ちゃんと渡れる！"),
            new StoryLine("リオ", "よし、次はおれの番だ。")),
        new StoryChapter("砂の遺跡", new Vector2(0.70f, 0.30f),
            new StoryLine("", "砂に埋もれた遺跡の奥で、古い石板が光っていた。"),
            new StoryLine("リオ", "塔の紋章と同じ形だ。ここに鍵があったんだ。"),
            new StoryLine("ミナ", "石板が言ってる。「星の見える夜に、扉はひらく」って。")),
        new StoryChapter("星見の塔", new Vector2(0.89f, 0.56f),
            new StoryLine("", "夜。塔の扉が、星の光を受けて静かにひらいた。"),
            new StoryLine("ミナ", "見て、リオ。空がこんなに近い……。"),
            new StoryLine("リオ", "ここまで来られたのは、ミナがいたからだよ。"),
            new StoryLine("", "ふたりの旅は、ひとまずここで幕を下ろす。")),
    };
}
