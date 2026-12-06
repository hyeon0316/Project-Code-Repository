using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 튜토리얼 스텝이 강조할 대상을 알리는 앵커. 활성화되어 있는 동안 항상 레지스트리에 올라가며,
/// 같은 ID가 여럿이면 먼저 활성화된 앵커가 조회된다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class TutorialAnchor : MonoBehaviour
{
    public static event Action<ETutorialAnchorID> OnAnchorAdded;
    public static event Action<ETutorialAnchorID> OnAnchorRemoved;

    private static readonly Dictionary<ETutorialAnchorID, List<TutorialAnchor>> s_Registry = new();

    public RectTransform Rect
    {
        get { return (RectTransform)transform; }
    }

    [SerializeField] protected ETutorialAnchorID m_AnchorID;

    protected virtual void OnEnable()
    {
        AddSelf();
    }

    protected virtual void OnDisable()
    {
        RemoveSelf();
    }

    /// <summary>
    /// 공유 프리팹처럼 ID를 미리 박을 수 없는 경우 주입한다.
    /// 프리팹에는 None으로 저장해두고 소유자가 생성 시 호출한다.
    /// </summary>
    public void SetAnchorID(ETutorialAnchorID id)
    {
        if (m_AnchorID == id)
            return;

        if (isActiveAndEnabled)
            RemoveSelf();

        m_AnchorID = id;

        if (isActiveAndEnabled)
            AddSelf();
    }

    private void AddSelf()
    {
        if (m_AnchorID == ETutorialAnchorID.None)
            return;

        if (!s_Registry.TryGetValue(m_AnchorID, out var list))
        {
            list = new List<TutorialAnchor>();
            s_Registry[m_AnchorID] = list;
        }

        list.Add(this);
        OnAnchorAdded?.Invoke(m_AnchorID);
    }

    private void RemoveSelf()
    {
        if (m_AnchorID == ETutorialAnchorID.None)
            return;

        if (!s_Registry.TryGetValue(m_AnchorID, out var list) || !list.Remove(this))
            return;

        OnAnchorRemoved?.Invoke(m_AnchorID);
    }

    public static TutorialAnchor Find(ETutorialAnchorID id)
    {
        if (!s_Registry.TryGetValue(id, out var list))
            return null;

        //static 레지스트리라 도메인 리로드를 끈 에디터 재생 등에서 파괴된 참조가 남을 수 있다.
        list.RemoveAll(anchor => anchor == null);
        return list.Count > 0 ? list[0] : null;
    }
}
