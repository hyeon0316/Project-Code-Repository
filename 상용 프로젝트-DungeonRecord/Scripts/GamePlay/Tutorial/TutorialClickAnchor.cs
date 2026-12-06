using System;
using UnityEngine.EventSystems;

/// <summary>
/// ClickTarget 스텝에서 클릭으로 튜토리얼을 진행시키는 앵커.
/// </summary>
public class TutorialClickAnchor : TutorialAnchor, IPointerDownHandler, IPointerClickHandler
{
    public static event Action<ETutorialAnchorID> OnAnchorClicked;

    private ETutorialAnchorID m_PressedAnchorID;

    public void OnPointerDown(PointerEventData eventData)
    {
        m_PressedAnchorID = m_AnchorID;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        OnAnchorClicked?.Invoke(m_PressedAnchorID);
    }
}
