using NUnit.Framework;

public class StoryProgressTests
{
    static StoryProgress Create()
    {
        var chapters = new StoryChapter[5];
        for (var i = 0; i < chapters.Length; i++)
            chapters[i] = new StoryChapter("stage " + (i + 1), new UnityEngine.Vector2(i / 5f, 0.5f), new StoryLine("", "line"));
        return new StoryProgress(chapters);
    }

    [Test]
    public void Start_OnlyTheFirstStageIsPlayable()
    {
        var progress = Create();
        Assert.That(progress.Count, Is.EqualTo(5));
        Assert.That(progress.CurrentIndex, Is.EqualTo(0));
        Assert.That(progress.StateOf(0), Is.EqualTo(StoryStageState.Current));
        Assert.That(progress.StateOf(1), Is.EqualTo(StoryStageState.Locked));
    }

    [Test]
    public void Complete_UnlocksTheNextStage()
    {
        var progress = Create();
        var changes = 0;
        progress.Changed += () => changes++;
        Assert.That(progress.Complete(0), Is.True);
        Assert.That(progress.StateOf(0), Is.EqualTo(StoryStageState.Cleared));
        Assert.That(progress.StateOf(1), Is.EqualTo(StoryStageState.Current));
        Assert.That(changes, Is.EqualTo(1));
    }

    [Test]
    public void Complete_ReplayOrSkipAhead_ChangesNothing()
    {
        var progress = Create();
        progress.Complete(0);
        Assert.That(progress.Complete(0), Is.False, "replaying a cleared stage");
        Assert.That(progress.Complete(3), Is.False, "skipping ahead");
        Assert.That(progress.ClearedCount, Is.EqualTo(1));
    }

    [Test]
    public void LastStage_CompletesTheStory()
    {
        var progress = Create();
        for (var i = 0; i < progress.Count; i++)
            Assert.That(progress.Complete(i), Is.True);
        Assert.That(progress.IsComplete, Is.True);
        Assert.That(progress.CurrentIndex, Is.EqualTo(-1));
        Assert.That(progress.StateOf(4), Is.EqualTo(StoryStageState.Cleared));
        Assert.That(progress.Complete(4), Is.False);
    }

    [Test]
    public void Reset_StartsOver()
    {
        var progress = Create();
        progress.Complete(0);
        progress.Complete(1);
        progress.Reset();
        Assert.That(progress.ClearedCount, Is.EqualTo(0));
        Assert.That(progress.StateOf(0), Is.EqualTo(StoryStageState.Current));
    }
}
