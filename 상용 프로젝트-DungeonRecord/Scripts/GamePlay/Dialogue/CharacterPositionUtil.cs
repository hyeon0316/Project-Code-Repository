using UnityEngine;

public static class CharacterPositionUtil
{
    public static Vector3 GetOverHeadPos(Renderer renderer)
    {
        if (renderer is SpriteRenderer spriteRenderer && spriteRenderer.sprite != null)
        {
            return ToOverHeadPos(spriteRenderer, GetOverHeadOffset(spriteRenderer));
        }

        var bounds = renderer.bounds;
        return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
    }

    public static Vector3 GetOverHeadOffset(SpriteRenderer renderer)
    {
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        foreach (var vertex in renderer.sprite.vertices)
        {
            minX = Mathf.Min(minX, vertex.x);
            maxX = Mathf.Max(maxX, vertex.x);
            maxY = Mathf.Max(maxY, vertex.y);
        }
        return new Vector3((minX + maxX) * 0.5f, maxY, 0f);
    }

    public static Vector3 ToOverHeadPos(SpriteRenderer renderer, Vector3 offset)
    {
        if (renderer.flipX)
        {
            offset.x = -offset.x;
        }
        return renderer.transform.TransformPoint(offset);
    }
}
