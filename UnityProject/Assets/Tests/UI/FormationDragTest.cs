using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.UIElements.TestFramework;

/// <summary>Drag and drop between the unit list and the six formation slots, with simulated mouse input.</summary>
public class FormationDragTest : RuntimeUITestFixture
{
    const string CaptureFolder = "Temp/UIStates";

    Camera m_Camera;
    UnitListScreenController m_Screen;

    [UnityTest]
    public IEnumerator DragAndDropFormation()
    {
        DebugStatsOverlay.Instance?.SetVisible(false);
        m_Camera = new GameObject("Background").AddComponent<Camera>();
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = new Color(0.06f, 0.06f, 0.06f);
        var go = new GameObject("UnitListUI");
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        m_Screen = go.AddComponent<UnitListScreenController>();
#if UNITY_EDITOR
        panel.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
        panel.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UnitList/UnitListScreen.uxml");
        m_Screen.CardTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UnitList/UnitCard.uxml");
#endif
        go.SetActive(true);
        yield return null;
        SetPanelRenderer(panel);
        m_Screen.SetUnits(UnitRoster.CreateSample(150, 7));
        for (var i = 0; i < 6; i++)
            simulate.FrameUpdate();

        var formation = m_Screen.Formation;
        var slots = m_Screen.FormationBar.Slots;
        var list = rootVisualElement.Q<ListView>("unit-list");

        VisualElement RowFor(int index) => list.Query(className: "unit-card-host").ToList()
            .First(r => r.userData == m_Screen.List.Items[index]);

        // 1. List row → empty slot: placed, and the row gets the 編成中 badge.
        var first = m_Screen.List.Items[0];
        simulate.DragAndDrop(RowFor(0).worldBound.center, slots[0].worldBound.center);
        simulate.FrameUpdate();
        Assert.That(formation[0], Is.EqualTo(first.Id), "drop on slot 1");
        Assert.That(m_Screen.FormationBar.Drag.IsDragging, Is.False);
        Assert.That(m_Screen.List.IsMarked(first.Id), Is.True);
        Assert.That(RowFor(0).Q("marked-badge").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        Assert.That(slots[0].ClassListContains("formation-slot--filled"), Is.True);
        Assert.That(slots[0].Q<Label>("name").text, Is.EqualTo(first.Name));

        // 2. Another row onto the same slot replaces it.
        var second = m_Screen.List.Items[1];
        simulate.DragAndDrop(RowFor(1).worldBound.center, slots[0].worldBound.center);
        simulate.FrameUpdate();
        Assert.That(formation[0], Is.EqualTo(second.Id));
        Assert.That(formation.Contains(first.Id), Is.False);

        // 3. Slot → slot moves (or swaps).
        simulate.DragAndDrop(slots[0].worldBound.center, slots[3].worldBound.center);
        simulate.FrameUpdate();
        Assert.That(formation[3], Is.EqualTo(second.Id));
        Assert.That(formation[0], Is.Null);

        // 4. Dragging an already placed unit from the list to another slot moves it: no duplicates.
        simulate.DragAndDrop(RowFor(1).worldBound.center, slots[5].worldBound.center);
        simulate.FrameUpdate();
        Assert.That(formation[5], Is.EqualTo(second.Id));
        Assert.That(formation[3], Is.Null);
        Assert.That(formation.Count, Is.EqualTo(1));

        // 5. Slot dropped outside the slots (onto the list) is removed.
        simulate.DragAndDrop(slots[5].worldBound.center, list.worldBound.center);
        simulate.FrameUpdate();
        Assert.That(formation.Count, Is.EqualTo(0));
        Assert.That(m_Screen.List.IsMarked(second.Id), Is.False);

        // 6. A list row let go off the slots does nothing.
        simulate.DragAndDrop(RowFor(2).worldBound.center, rootVisualElement.Q("detail-pane").worldBound.center);
        simulate.FrameUpdate();
        Assert.That(formation.Count, Is.EqualTo(0));

        // 7. Cost limit: fill close to 80 through the API, then a drop that would exceed it is refused.
        var byCost = m_Screen.List.Items.OrderByDescending(u => u.Cost).ToList();
        var total = 0;
        var slot = 0;
        foreach (var unit in byCost)
        {
            if (slot == 4 || total + unit.Cost > 74)
                continue;
            Assert.That(m_Screen.PlaceInSlot(slot++, unit.Id), Is.True);
            total += unit.Cost;
        }
        var tooExpensive = byCost.First(u => !formation.Contains(u.Id) && total + u.Cost > FormationBar.CostLimit);
        Debug.Log($"[UI check] formation cost {formation.TotalCost}/{FormationBar.CostLimit}, trying cost {tooExpensive.Cost}");
        m_Screen.List.ScrollToIndex(m_Screen.List.Items.ToList().IndexOf(tooExpensive));
        simulate.FrameUpdate();
        var expensiveRow = list.Query(className: "unit-card-host").ToList().First(r => r.userData == tooExpensive);
        // Hover first, to see the invalid highlight, then release.
        simulate.MouseDown(expensiveRow.worldBound.center);
        simulate.MouseMove(expensiveRow.worldBound.center, slots[5].worldBound.center);
        simulate.FrameUpdate();
        Assert.That(m_Screen.FormationBar.Drag.IsDragging, Is.True);
        Assert.That(slots[5].ClassListContains(FormationDragController.DropInvalidClass), Is.True);
        Assert.That(m_Screen.FormationBar.Drag.Ghost.ClassListContains("drag-ghost--invalid"), Is.True);
        var ghost = m_Screen.FormationBar.Drag.Ghost.worldBound;
        var layerBound = m_Screen.Root.Q("drag-layer").worldBound;
        Debug.Log($"[UI check] ghost {ghost} in layer {layerBound}");
        Assert.That(ghost.xMax, Is.LessThanOrEqualTo(layerBound.xMax + 0.5f), "the ghost stays on screen at the right edge");
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save(CaptureFolder, "formation-drag-invalid");
        simulate.MouseUp(slots[5].worldBound.center);
        simulate.FrameUpdate();
        Assert.That(formation[5], Is.Null, "over the cost limit: not placed");
        Assert.That(m_Screen.FormationBar.LastMessage, Does.Contain("コスト上限"));
        Assert.That(formation.TotalCost, Is.LessThanOrEqualTo(FormationBar.CostLimit));

        // 8. A click without moving still selects the row (the drag never starts).
        m_Screen.List.ScrollToIndex(0);
        simulate.FrameUpdate();
        simulate.Click(RowFor(0));
        simulate.FrameUpdate();
        Assert.That(m_Screen.Selected, Is.EqualTo(m_Screen.List.Items[0]));
        Assert.That(m_Screen.FormationBar.Drag.IsDragging, Is.False);

        // Captures: a valid hover mid-drag, and the filled formation.
        // Free some cost first: step 7 left the formation close to the limit.
        m_Screen.RemoveFromSlot(0);
        var cheap = m_Screen.List.Items.Where(u => !formation.Contains(u.Id)).OrderBy(u => u.Cost).First();
        Assert.That(formation.CanPlace(4, cheap), Is.True, "the cheapest unit fits after freeing slot 0");
        m_Screen.List.ScrollToIndex(m_Screen.List.Items.ToList().IndexOf(cheap));
        simulate.FrameUpdate();
        var cheapRow = list.Query(className: "unit-card-host").ToList().First(r => r.userData == cheap);
        simulate.MouseDown(cheapRow.worldBound.center);
        simulate.MouseMove(cheapRow.worldBound.center, slots[4].worldBound.center + new Vector2(10, 10));
        simulate.FrameUpdate();
        var drag = m_Screen.FormationBar.Drag;
        Debug.Log($"[UI check] valid hover: dragging {drag.IsDragging}, hover {drag.HoverSlot}, row {cheapRow.worldBound}, list {list.worldBound}, slot4 classes {string.Join(",", slots[4].GetClasses())}");
        Assert.That(slots[4].ClassListContains(FormationDragController.DropTargetClass), Is.True);
        Assert.That(m_Screen.Root.Q("formation-toast").ClassListContains("formation-toast--visible"), Is.False, "a new drag hides the old reject toast");
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save(CaptureFolder, "formation-drag-valid");
        simulate.MouseUp(slots[4].worldBound.center);
        for (var i = 0; i < 4; i++)
            simulate.FrameUpdate();
        Assert.That(formation[4], Is.EqualTo(cheap.Id));
        yield return new WaitForEndOfFrame();
        UiCaptureUtility.Save(CaptureFolder, "formation-filled");

        // Reset clears the formation for the other tests.
        m_Screen.ResetState();
        Assert.That(formation.Count, Is.EqualTo(0));
        DebugStatsOverlay.Instance?.SetVisible(false); // back to the default (off)
        Object.Destroy(go);
        Object.Destroy(m_Camera.gameObject);
    }
}
