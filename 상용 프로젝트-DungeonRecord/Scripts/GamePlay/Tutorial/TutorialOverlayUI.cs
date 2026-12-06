using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

public class TutorialOverlayUI : SingletonLoadAsset<TutorialOverlayUI>, GlobalEvent<TutorialContentsParam>.IEventHandler
{
    [SerializeField] private CanvasGroup m_CanvasGroup;
    [SerializeField] private TutorialHoleMesh m_HoleMesh;
    [SerializeField] private GameObject m_ClickAdvanceRoot;
    [SerializeField] private GameObject m_PageRoot;
    [SerializeField] private Text m_DescriptionText;
    [SerializeField] private Text m_PageIndicatorText;
    [SerializeField] private Button m_NextButton;
    [SerializeField] private GameObject m_CornerTextRoot;
    [SerializeField] private Text m_CornerText;
    [SerializeField] private Text m_ExtraText;

    private bool m_IsShown;
    private Tween m_FadeTween;
    private RectTransform m_CornerTextRect;
    private Vector2 m_CornerTextRightPos;
    private Vector2 m_ExtraTextRightPos;

    private void Awake()
    {
        m_CornerTextRect = (RectTransform)m_CornerTextRoot.transform;
        m_CornerTextRightPos = m_CornerTextRect.anchoredPosition;
        m_ExtraTextRightPos = m_ExtraText.rectTransform.anchoredPosition;
        m_CanvasGroup.gameObject.SetActive(false);
        ContentsManager.Instance.Get<TutorialContents>().RegisterHandler(this);
    }

    private void OnDestroy()
    {
        ContentsManager.Instance.Get<TutorialContents>().UnRegisterHandler(this);
    }

    private void Show()
    {
        m_IsShown = true;
        m_FadeTween.Stop();
        if (!m_CanvasGroup.gameObject.activeSelf)
        {
            m_CanvasGroup.gameObject.SetActive(true);
            m_CanvasGroup.alpha = 0f;
        }
        m_FadeTween = Tween.Alpha(m_CanvasGroup, 1f, 0.2f);
    }

    private void RefreshStep(TutorialContentsParam param)
    {
        bool wasHidden = !m_IsShown;
        if (wasHidden)
            Show();

        var step = param.Step;
        bool isClickAnywhere = step.Advance == ETutorialAdvanceType.ClickAnywhere;
        bool isPages = step.Advance == ETutorialAdvanceType.Pages;

        RefreshHoleMesh(step, isClickAnywhere || isPages, wasHidden);
        m_ClickAdvanceRoot.SetActive(isClickAnywhere);
        m_ExtraText.gameObject.SetActive(isClickAnywhere);
        RefreshCornerText(step);
        RefreshCornerSide(step);
        RefreshCenterPage(step, isPages, param.PageIndex);
    }

    private void RefreshCornerSide(TutorialStep step)
    {
        SetCornerSide(false);

        var anchor = step.HasHighlight ? TutorialAnchor.Find(step.HighlightAnchor) : null;
        if (anchor == null)
            return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(m_CornerTextRect);
        Rect targetRect = m_HoleMesh.CalcLocalRect(anchor.Rect);
        bool isOverlapped = IsOverlapped(m_CornerTextRect, targetRect)
            || IsOverlapped(m_ExtraText.rectTransform, targetRect);
        SetCornerSide(isOverlapped);
    }

    private bool IsOverlapped(RectTransform rect, Rect targetRect)
    {
        if (!rect.gameObject.activeSelf)
            return false;

        return m_HoleMesh.CalcLocalRect(rect).Overlaps(targetRect);
    }

    private void SetCornerSide(bool isLeft)
    {
        ApplySide(m_CornerTextRect, m_CornerTextRightPos, isLeft);
        ApplySide(m_ExtraText.rectTransform, m_ExtraTextRightPos, isLeft);
    }

    private void ApplySide(RectTransform rect, Vector2 rightPos, bool isLeft)
    {
        float x = isLeft ? 0f : 1f;
        rect.anchorMin = new Vector2(x, rect.anchorMin.y);
        rect.anchorMax = new Vector2(x, rect.anchorMax.y);
        rect.pivot = new Vector2(x, rect.pivot.y);
        rect.anchoredPosition = isLeft ? new Vector2(-rightPos.x, rightPos.y) : rightPos;
    }

    private void RefreshHoleMesh(TutorialStep step, bool needsFullDim, bool snap)
    {
        var anchor = step.HasHighlight ? TutorialAnchor.Find(step.HighlightAnchor) : null;
        if (anchor == null)
        {
            m_HoleMesh.ClearHole();
            m_HoleMesh.gameObject.SetActive(needsFullDim);
            return;
        }

        m_HoleMesh.gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        m_HoleMesh.SetRectHole(anchor.Rect, snap ? 0f : 0.25f);
    }

    private void RefreshCornerText(TutorialStep step)
    {
        bool hasText = !string.IsNullOrEmpty(step.CornerText);
        m_CornerTextRoot.SetActive(hasText);
        if (hasText)
            m_CornerText.text = step.CornerText;
    }

    private void RefreshCenterPage(TutorialStep step, bool isPages, int pageIndex)
    {
        m_PageRoot.SetActive(isPages);
        if (isPages)
            RefreshPage(step, pageIndex);
    }

    private void RefreshPage(TutorialStep step, int pageIndex)
    {
        m_DescriptionText.text = step.Pages[pageIndex];

        bool hasMultiPage = step.Pages.Length > 1;
        m_PageIndicatorText.gameObject.SetActive(hasMultiPage);
        if (hasMultiPage)
            m_PageIndicatorText.text = $"{pageIndex + 1} / {step.Pages.Length}";

        m_NextButton.gameObject.SetActive(true);
    }

    public void OnClickEvent_AdvanceStep()
    {
        ContentsManager.Instance.Get<TutorialContents>().AdvancePage();
    }

    private void Hide()
    {
        if (!m_IsShown)
            return;

        m_IsShown = false;
        m_FadeTween.Stop();
        m_FadeTween = Tween.Alpha(m_CanvasGroup, 0f, 0.2f).OnComplete(() =>
        {
            m_CanvasGroup.gameObject.SetActive(false);
            m_HoleMesh.ClearHole();
            m_ClickAdvanceRoot.SetActive(false);
            m_CornerTextRoot.SetActive(false);
            m_ExtraText.gameObject.SetActive(false);
            m_PageRoot.SetActive(false);
        });
    }

    public void OnEvent(TutorialContentsParam param)
    {
        switch (param.Type)
        {
            case TutorialContentsParam.EType.RefreshStep:
                RefreshStep(param);
                break;
            case TutorialContentsParam.EType.Wait:
            case TutorialContentsParam.EType.Hide:
                Hide();
                break;
        }
    }

#if UNITY_EDITOR
    [Space(20)]
    [SerializeField] private ETutorialID m_TestTutorialID;

    [Button("Force Trigger Tutorial")]
    private void ForceTriggerTutorial()
    {
        if (!Application.isPlaying)
            return;

        ContentsManager.Instance.Get<TutorialContents>().ForceTrigger(m_TestTutorialID);
    }
#endif
}
