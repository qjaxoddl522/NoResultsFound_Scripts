using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Gallery Image Library")]
public class GalleryImageLibrarySO : ScriptableObject
{
    [SerializeField] private List<Sprite> initialImages = new List<Sprite>();

    public IReadOnlyList<Sprite> InitialImages => initialImages;
}
