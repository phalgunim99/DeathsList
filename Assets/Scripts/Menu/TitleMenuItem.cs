using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One title-menu entry: a word, nothing else. Pointed at or selected, it brightens and its letter spacing opens a
/// little, eased. Not interactable, it stays dim and is skipped by keyboard navigation.
/// </summary>
public class TitleMenuItem : Selectable, IPointerClickHandler, ISubmitHandler
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private Color restColour = new Color(0.86f, 0.85f, 0.82f, 0.55f);
    [SerializeField] private Color litColour = new Color(1f, 0.98f, 0.95f, 1f);
    [SerializeField] private Color unavailableColour = new Color(0.86f, 0.85f, 0.82f, 0.2f);
    [SerializeField] private float restSpacing = 38f;
    [SerializeField] private float litSpacing = 52f;
    [SerializeField] private float ease = 12f;

    public UnityEvent onClick = new UnityEvent();

    private bool lit;

    protected override void Awake()
    {
        base.Awake();
        transition = Transition.None;   // the label does its own thing; no tint, no box
    }

    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        base.DoStateTransition(state, instant);
        lit = state == SelectionState.Highlighted || state == SelectionState.Selected || state == SelectionState.Pressed;
        if (instant && label != null) Apply(1f);
    }

    private void Update()
    {
        if (label != null) Apply(1f - Mathf.Exp(-ease * Time.unscaledDeltaTime));
    }

    private void Apply(float k)
    {
        Color c = !IsInteractable() ? unavailableColour : lit ? litColour : restColour;
        float s = IsInteractable() && lit ? litSpacing : restSpacing;
        label.color = Color.Lerp(label.color, c, k);
        label.characterSpacing = Mathf.Lerp(label.characterSpacing, s, k);
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable()) onClick.Invoke();
    }

    public void OnSubmit(BaseEventData e)
    {
        if (IsActive() && IsInteractable()) onClick.Invoke();
    }

    /// <summary>Pointing at an item also selects it, so the mouse and the keyboard never show two lit items.</summary>
    public override void OnPointerEnter(PointerEventData e)
    {
        base.OnPointerEnter(e);
        if (IsInteractable() && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
    }
}
