using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements.TestFramework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The Story Map Editor with simulated mouse input, on an in-memory map (no asset is created, so the project's
/// map validation never sees it).
/// </summary>
public class StoryMapEditorWindowTest : EditorWindowUITestFixture<StoryMapEditorWindow>
{
    StoryMapAsset m_Map;

    [SetUp]
    public void SetUpMap()
    {
        m_Map = StoryMapEditorWindow.CreateTemplate("第9部");
        panelSize = new Vector2(1400, 800);
        window.SetMap(m_Map);
        simulate.FrameUpdate();
        simulate.FrameUpdate();
    }

    [TearDown]
    public void DestroyMap()
    {
        window.SetMap(null);
        Undo.ClearUndo(m_Map);
        Object.DestroyImmediate(m_Map);
    }

    // What the window edits: a copy of m_Map, written back only by Apply.
    StoryMapAsset Editing => window.Editing;
    VisualElement Q(string name) => rootVisualElement.Q(name);
    Vector2 Center(string name) => Q(name).worldBound.center;

    [Test]
    public void Template_IsValid_AndShownOnTheCanvas()
    {
        Assert.That(window.Issues, Is.Empty, string.Join("\n", window.Issues));
        Assert.That(Q("stage-handle-0"), Is.Not.Null);
        Assert.That(Q("stage-handle-1"), Is.Not.Null);
        Assert.That(Q("bend-1"), Is.Not.Null, "a bend handle on the route into stage 2");
        Assert.That(rootVisualElement.Q<Label>("issue-count").text, Is.EqualTo("問題なし"));
        Assert.That(window.Canvas.ViewScale, Is.InRange(0.2f, 1f), "the canvas is scaled to fit the window");
    }

    [Test]
    public void DraggingAStage_MovesIt_AndOneUndoPutsItBack()
    {
        var before = Editing.stages[0].position;
        var from = Center("stage-handle-0");
        simulate.DragAndDrop(from, from + new Vector2(60, -30));
        simulate.FrameUpdate();
        var after = Editing.stages[0].position;
        Debug.Log($"[UI check] stage drag {before} -> {after}");
        Assert.That(after.x, Is.GreaterThan(before.x + 0.02f));
        Assert.That(after.y, Is.LessThan(before.y - 0.02f));
        Assert.That(window.SelectedStage, Is.EqualTo(0), "pressing a stage selects it");

        Undo.PerformUndo();
        simulate.FrameUpdate();
        Assert.That(Vector2.Distance(Editing.stages[0].position, before), Is.LessThan(0.0001f), "the whole drag is one Undo step");
        Assert.That(Vector2.Distance(Q("stage-handle-0").worldBound.center, from), Is.LessThan(1f), "the canvas follows Undo");
    }

    [Test]
    public void DraggingTheBendHandle_BendsTheRoute()
    {
        var before = Editing.stages[1].routeBend;
        var from = Center("bend-1");
        // The template's route runs left to right, so moving the handle down bends it the other way round.
        simulate.DragAndDrop(from, from + new Vector2(0, 80));
        simulate.FrameUpdate();
        Debug.Log($"[UI check] bend {before} -> {Editing.stages[1].routeBend}");
        Assert.That(Editing.stages[1].routeBend, Is.Not.EqualTo(before).Within(0.05f));
        Assert.That(Vector2.Distance(Center("bend-1"), from + new Vector2(0, 80)), Is.LessThan(6f), "the handle stays under the pointer");
    }

    [Test]
    public void TerrainPoints_CanBeDraggedAddedAndDeleted()
    {
        window.SelectLayer(0);
        simulate.FrameUpdate();
        var count = Editing.terrain[0].points.Count;
        Assert.That(rootVisualElement.Query(className: "sme-point").ToList().Count, Is.EqualTo(count));

        var before = Editing.terrain[0].points[0];
        simulate.DragAndDrop(Center("point-0"), Center("point-0") + new Vector2(25, 0));
        simulate.FrameUpdate();
        Assert.That(Editing.terrain[0].points[0].x, Is.GreaterThan(before.x));

        // A double click on empty map adds a point to the selected layer, next to the nearest edge.
        var canvas = window.Canvas.worldBound;
        simulate.DoubleClick(new Vector2(canvas.x + canvas.width * 0.5f, canvas.y + canvas.height * 0.13f));
        simulate.FrameUpdate();
        Assert.That(Editing.terrain[0].points.Count, Is.EqualTo(count + 1));

        // Delete removes the selected point.
        simulate.KeyPress(KeyCode.Delete);
        simulate.FrameUpdate();
        Assert.That(Editing.terrain[0].points.Count, Is.EqualTo(count));
    }

    [Test]
    public void AStageMovedIntoTheSea_IsFlagged_AndTheWarningSelectsIt()
    {
        var canvas = window.Canvas.worldBound;
        simulate.DragAndDrop(Center("stage-handle-1"), new Vector2(canvas.xMax - 20, canvas.y + 20));
        simulate.FrameUpdate();
        Assert.That(window.Issues.Select(i => i.Message), Has.Some.Contains("陸の上にありません"));
        Assert.That(Q("stage-handle-1").ClassListContains("sme-stage--issue"), Is.True);
        Assert.That(rootVisualElement.Q<Label>("issue-count").text, Does.StartWith("問題"));

        window.SelectStage(0);
        simulate.FrameUpdate();
        var warning = rootVisualElement.Query<Button>(className: "sme-issue").ToList().First(b => b.text.Contains("陸の上"));
        simulate.Click(warning);
        simulate.FrameUpdate();
        Assert.That(window.SelectedStage, Is.EqualTo(1), "clicking the warning selects the stage it is about");
    }

    [Test]
    public void AddingAStage_StartsEmpty()
    {
        Editing.stages[1].lines[0].text = "前のステージの文章";
        var list = rootVisualElement.Q<ListView>("stage-list");
        simulate.Click(list.Q<Button>(className: "unity-list-view__add-button"));
        simulate.FrameUpdate();
        Assert.That(Editing.stages.Count, Is.EqualTo(3));
        var added = Editing.stages[2];
        Assert.That(added.title, Is.EqualTo("新しいステージ"), "not a copy of the stage before");
        Assert.That(added.lines.Count, Is.EqualTo(1));
        Assert.That(added.lines[0].text, Is.Not.EqualTo("前のステージの文章"));
        Assert.That(window.SelectedStage, Is.EqualTo(2));
        Assert.That(Q("stage-handle-2"), Is.Not.Null);
    }

    [Test]
    public void Edits_StayInTheCopy_UntilApply_AndRevertDropsThem()
    {
        m_Map.name = "CheckMap";
        var saved = m_Map.stages[0].position;
        var apply = rootVisualElement.Q<UnityEditor.UIElements.ToolbarButton>("apply");
        var revert = rootVisualElement.Q<UnityEditor.UIElements.ToolbarButton>("revert");
        Assert.That(Editing, Is.Not.SameAs(m_Map), "the window edits a copy");
        Assert.That(window.IsDirty, Is.False);
        Assert.That(apply.enabledSelf, Is.False, "nothing to apply yet");

        // An edit changes the copy only; the window shows it has unsaved changes.
        var from = Center("stage-handle-0");
        simulate.DragAndDrop(from, from + new Vector2(60, -30));
        simulate.FrameUpdate();
        Assert.That(Editing.stages[0].position, Is.Not.EqualTo(saved));
        Assert.That(m_Map.stages[0].position, Is.EqualTo(saved), "the map itself is untouched");
        Assert.That(window.IsDirty, Is.True);
        Assert.That(window.hasUnsavedChanges, Is.True, "closing the window asks first");
        Assert.That(window.titleContent.text, Does.EndWith("*"));
        Assert.That(apply.enabledSelf, Is.True);

        // Undoing back to the saved state is clean again.
        Undo.PerformUndo();
        simulate.FrameUpdate();
        Assert.That(window.IsDirty, Is.False);

        // Revert drops the edits.
        simulate.DragAndDrop(from, from + new Vector2(60, -30));
        simulate.FrameUpdate();
        Assert.That(window.IsDirty, Is.True);
        simulate.Click(revert);
        simulate.FrameUpdate();
        Assert.That(Editing.stages[0].position, Is.EqualTo(saved));
        Assert.That(window.IsDirty, Is.False);
        Assert.That(Q("stage-handle-0").worldBound.center, Is.EqualTo(from), "the canvas shows the saved state again");

        // Apply writes the copy into the map; the copy keeps its own identity.
        simulate.DragAndDrop(from, from + new Vector2(60, -30));
        simulate.FrameUpdate();
        var edited = Editing.stages[0].position;
        simulate.Click(apply);
        simulate.FrameUpdate();
        Debug.Log($"[UI check] apply: map {saved} -> {m_Map.stages[0].position}");
        Assert.That(m_Map.stages[0].position, Is.EqualTo(edited));
        Assert.That(m_Map.name, Is.EqualTo("CheckMap"), "Apply keeps the map's name");
        Assert.That(m_Map.hideFlags, Is.EqualTo(HideFlags.None), "and its flags (it must still save)");
        Assert.That(window.IsDirty, Is.False);
        Assert.That(window.hasUnsavedChanges, Is.False);
        Assert.That(window.titleContent.text, Does.Not.EndWith("*"));
        Assert.That(apply.enabledSelf, Is.False);
    }
}
