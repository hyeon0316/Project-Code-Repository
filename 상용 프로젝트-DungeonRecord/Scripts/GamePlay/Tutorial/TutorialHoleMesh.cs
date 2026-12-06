using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class TutorialHoleMesh : MaskableGraphic, ICanvasRaycastFilter
{
    private bool m_HasHole = false;
    private Rect m_HoleRect = new Rect();
    private Tween m_Tween;

    public void SetRectHole(RectTransform target, float duration = 0f)
    {
        Rect targetRect = CalcLocalRect(target);

        if (duration <= 0f || !m_HasHole)
        {
            m_HoleRect = targetRect;
            m_HasHole = true;
            SetVerticesDirty();
            return;
        }

        Rect startRect = m_HoleRect;
        m_Tween.Stop();
        m_Tween = Tween.Custom(this, 0f, 1f, duration, (self, t) =>
        {
            self.m_HoleRect = Rect.MinMaxRect(
                Mathf.Lerp(startRect.xMin, targetRect.xMin, t),
                Mathf.Lerp(startRect.yMin, targetRect.yMin, t),
                Mathf.Lerp(startRect.xMax, targetRect.xMax, t),
                Mathf.Lerp(startRect.yMax, targetRect.yMax, t));
            self.SetVerticesDirty();
        });
    }

    public void ClearHole()
    {
        m_Tween.Stop();
        m_HasHole = false;
        m_HoleRect = new Rect();
        SetVerticesDirty();
    }

    /// <summary>
    /// false이면 대상 anchor rect 안의 영역 클릭
    /// </summary>
    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!m_HasHole)
            return true;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform, screenPoint, eventCamera, out var localPoint);
        return !m_HoleRect.Contains(localPoint);
    }

    public Rect CalcLocalRect(RectTransform target)
    {
        if (target == null)
            return new Rect();

        var corners = new Vector3[4];
        target.GetWorldCorners(corners);

        Vector2 min = rectTransform.InverseTransformPoint(corners[0]);
        Vector2 max = min;
        for (int i = 1; i < 4; i++)
        {
            Vector2 local = rectTransform.InverseTransformPoint(corners[i]);
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }

        return new Rect(min, max - min);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect full = rectTransform.rect;

        if (!m_HasHole)
        {
            AddQuad(vh, full.min, full.max);
            return;
        }

        Vector2 holeMin = Vector2.Max(Vector2.Min(m_HoleRect.min, full.max), full.min);
        Vector2 holeMax = Vector2.Max(Vector2.Min(m_HoleRect.max, full.max), full.min);

        AddQuad(vh, full.min, new Vector2(holeMin.x, full.yMax));
        AddQuad(vh, new Vector2(holeMax.x, full.yMin), full.max);
        AddQuad(vh, new Vector2(holeMin.x, full.yMin), new Vector2(holeMax.x, holeMin.y));
        AddQuad(vh, new Vector2(holeMin.x, holeMax.y), new Vector2(holeMax.x, full.yMax));
    }

    private void AddVertex(VertexHelper vh, Vector2 pos)
    {
        var vert = new UIVertex();
        vert.position = pos;
        vert.color = color;
        vh.AddVert(vert);
    }

    private void AddQuad(VertexHelper vh, Vector2 min, Vector2 max)
    {
        int i = vh.currentVertCount;
        AddVertex(vh, new Vector2(min.x, min.y));
        AddVertex(vh, new Vector2(min.x, max.y));
        AddVertex(vh, new Vector2(max.x, max.y));
        AddVertex(vh, new Vector2(max.x, min.y));
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}
