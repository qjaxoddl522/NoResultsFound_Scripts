using UnityEngine;
using UnityEngine.UI;

// Small navigation symbols drawn on a pixel grid, independent of font glyph coverage.
[AddComponentMenu("")]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class FakebookIconGraphic : MaskableGraphic
{
    public enum Symbol { Back, Close, Send }
    public Symbol symbol;
    private static readonly string[] Back = { "00011", "00110", "01100", "11000", "01100", "00110", "00011" };
    private static readonly string[] Close = { "1100011", "1110111", "0111110", "0011100", "0111110", "1110111", "1100011" };
    private static readonly string[] Send = { "00011000", "00111100", "01111110", "11111111", "11011011", "00011000", "00011000", "00011000" };

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var rows = symbol == Symbol.Back ? Back : symbol == Symbol.Close ? Close : Send;
        const float pixel = 2;
        Vector2 origin = rectTransform.rect.center + new Vector2(-rows[0].Length * pixel / 2, rows.Length * pixel / 2);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] != '1') continue;
                int end = x + 1;
                while (end < rows[y].Length && rows[y][end] == '1') end++;
                float left = origin.x + x * pixel, right = origin.x + end * pixel;
                float top = origin.y - y * pixel;
                int start = vh.currentVertCount;
                vh.AddVert(new Vector2(left, top - pixel), color, Vector2.zero);
                vh.AddVert(new Vector2(left, top), color, Vector2.zero);
                vh.AddVert(new Vector2(right, top), color, Vector2.zero);
                vh.AddVert(new Vector2(right, top - pixel), color, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
                x = end - 1;
            }
        }
    }
}
