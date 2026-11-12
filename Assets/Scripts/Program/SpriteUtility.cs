using System.Collections.Generic;
using UnityEngine;

// 스프라이트 관련 공용 헬퍼. 정사각 센터 크롭 결과는 원본별로 캐시한다.
public static class SpriteUtility
{
    private static readonly Dictionary<Sprite, Sprite> CenterCroppedSquares = new Dictionary<Sprite, Sprite>();

    // 원본 스프라이트를 중앙 기준 정사각형으로 잘라 반환한다(이미 정사각이면 원본 그대로).
    public static Sprite GetCenterCroppedSquare(Sprite sprite)
    {
        if (sprite == null)
            return null;

        Rect sourceRect = sprite.textureRect;

        if (Mathf.Approximately(sourceRect.width, sourceRect.height))
            return sprite;

        if (CenterCroppedSquares.TryGetValue(sprite, out Sprite cached) && cached != null)
            return cached;

        float squareSize = Mathf.Min(sourceRect.width, sourceRect.height);
        Rect cropRect = new Rect(
            sourceRect.x + (sourceRect.width - squareSize) * 0.5f,
            sourceRect.y + (sourceRect.height - squareSize) * 0.5f,
            squareSize,
            squareSize);

        Sprite cropped = Sprite.Create(
            sprite.texture,
            cropRect,
            new Vector2(0.5f, 0.5f),
            sprite.pixelsPerUnit,
            0,
            SpriteMeshType.FullRect);
        cropped.name = sprite.name + "_CenterCrop";
        CenterCroppedSquares[sprite] = cropped;
        return cropped;
    }
}
