using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// UI effects demo: double-click a unit to open a detail modal over a blurred list;
/// adding it to favorites bursts sparkles from the button.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class UiEffectsScreenController : MonoBehaviour, IUnitRosterTarget
{
    public const long ModalCloseMs = 280;
    public const int SparkleCount = 40;

    [SerializeField] VisualTreeAsset rowTemplate;
    [SerializeField] AudioSource openSound;
    [SerializeField] AudioSource favoriteSound;

    readonly List<UnitData> m_Units = new List<UnitData>();
    readonly HashSet<int> m_Favorites = new HashSet<int>();
    readonly List<IVisualElementScheduledItem> m_Motions = new List<IVisualElementScheduledItem>();

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    VisualElement m_Content;
    VisualElement m_ModalLayer;
    Button m_FavoriteButton;
    IVisualElementScheduledItem m_HideModal;

    public VisualElement Root { get; private set; }
    public UnitListPresenter List { get; private set; }
    public SparkleBurst Sparkles { get; private set; }
    public UnitData CurrentUnit { get; private set; }
    public bool IsModalOpen { get; private set; }
    public bool IsFavorite(int unitId) => m_Favorites.Contains(unitId);

    public VisualTreeAsset RowTemplate
    {
        get => rowTemplate;
        set => rowTemplate = value;
    }

    void Awake()
    {
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnDestroy()
    {
        if (m_PanelRenderer)
            m_PanelRenderer.UnregisterUIReloadCallback(OnUIReload);
        if (List != null)
        {
            List.ItemChosen -= OpenModal;
            List.Detach();
        }
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion || !rowTemplate)
            return;
        m_UIVersion = version;

        if (List != null)
        {
            List.ItemChosen -= OpenModal;
            List.Detach();
        }
        Root = root;
        m_Content = root.Q("effects-content");
        m_ModalLayer = root.Q("modal-layer");
        m_FavoriteButton = root.Q<Button>("favorite-button");
        Sparkles = root.Q<SparkleBurst>("sparkle-burst");

        List = new UnitListPresenter(root.Q<ListView>("effects-list"), rowTemplate);
        List.ItemChosen += OpenModal;
        List.SetItems(m_Units);

        root.Q<Button>("close-button").clicked += CloseModal;
        m_FavoriteButton.clicked += ToggleFavorite;
        root.Q("modal-dim").RegisterCallback<ClickEvent>(_ => CloseModal());
        root.RegisterCallback<NavigationCancelEvent>(_ => { if (IsModalOpen) CloseModal(); });

        HideModalNow();
    }

    public void SetUnits(IEnumerable<UnitData> units)
    {
        m_Units.Clear();
        m_Units.AddRange(units);
        List?.SetItems(m_Units);
    }

    public void OpenModal(UnitData unit)
    {
        if (Root == null || unit == null)
            return;
        CurrentUnit = unit;
        IsModalOpen = true;
        if (openSound) openSound.Play();

        UnitRowBinder.ApplyIcon(Root.Q("modal-icon"), Root.Q<Label>("modal-icon-label"), unit);
        UnitRowBinder.ApplyRarity(Root.Q<Label>("modal-rarity"), unit.Rarity);
        var card = Root.Q("modal-card");
        for (var r = 1; r <= 4; r++)
            card.EnableInClassList("rarity--" + r, r == unit.Rarity);
        Root.Q<RarityAura>("modal-aura").Show(unit.Rarity);
        Root.Q<Label>("modal-name").text = unit.Name;
        Root.Q<Label>("modal-meta").text = $"{UnitLabels.Role(unit.Role)}  ·  {UnitLabels.Element(unit.Element)}属性  ·  Lv {unit.Level}";
        UpdateFavoriteButton();

        m_HideModal?.Pause();
        m_ModalLayer.style.display = DisplayStyle.Flex;
        Track(UiMotion.PlayFrom(m_ModalLayer, "modal-layer--closed"));
        m_Content.AddToClassList("effects-content--blurred");
        Track(UiMotion.CountUp(Root.Q<Label>("modal-hp"), 0, unit.Hp, 500));
        Track(UiMotion.CountUp(Root.Q<Label>("modal-attack"), 0, unit.Attack, 500));
        Track(UiMotion.CountUp(Root.Q<Label>("modal-defense"), 0, unit.Defense, 500));
        m_FavoriteButton.Focus();
    }

    public void CloseModal()
    {
        if (!IsModalOpen)
            return;
        IsModalOpen = false;
        m_ModalLayer.AddToClassList("modal-layer--closed");
        m_Content.RemoveFromClassList("effects-content--blurred");
        // display can't transition: hide the layer once the fade-out has played.
        m_HideModal = m_ModalLayer.schedule.Execute(HideModalNow).StartingIn(ModalCloseMs);
    }

    public void ToggleFavorite()
    {
        if (CurrentUnit == null)
            return;
        var added = m_Favorites.Add(CurrentUnit.Id);
        if (!added)
            m_Favorites.Remove(CurrentUnit.Id);
        UpdateFavoriteButton();
        if (!added)
            return;

        if (favoriteSound) favoriteSound.Play();
        Track(UiMotion.PlayFrom(m_FavoriteButton, "favorite-button--pop"));
        var origin = Sparkles.WorldToLocal(m_FavoriteButton.worldBound.center);
        Sparkles.Emit(origin, SparkleCount, new[]
        {
            new Color(1f, 0.82f, 0.30f),
            new Color(1f, 0.45f, 0.62f),
            new Color(1f, 1f, 1f),
            new Color(0.55f, 0.80f, 1f),
        });
    }

    public void ResetState()
    {
        foreach (var motion in m_Motions)
            motion.Pause();
        m_Motions.Clear();
        m_Favorites.Clear();
        Sparkles?.ClearParticles();
        if (Root == null)
            return;
        IsModalOpen = false;
        CurrentUnit = null;
        m_Content.RemoveFromClassList("effects-content--blurred");
        HideModalNow();
        List.ClearSelection();
        List.ScrollToIndex(0);
    }

    void HideModalNow()
    {
        m_HideModal?.Pause();
        m_ModalLayer.AddToClassList("modal-layer--closed");
        m_ModalLayer.style.display = DisplayStyle.None;
        Root.Q<RarityAura>("modal-aura")?.Stop();
    }

    void UpdateFavoriteButton()
    {
        var favorite = CurrentUnit != null && m_Favorites.Contains(CurrentUnit.Id);
        m_FavoriteButton.text = favorite ? "お気に入り登録済み" : "お気に入りに追加";
        m_FavoriteButton.EnableInClassList("is-favorite", favorite);
    }

    void Track(IVisualElementScheduledItem item)
    {
        if (m_Motions.Count > 100)
            m_Motions.RemoveAll(m => !m.isActive);
        m_Motions.Add(item);
    }
}
