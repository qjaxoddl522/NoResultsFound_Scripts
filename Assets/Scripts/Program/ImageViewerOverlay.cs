using UnityEngine;
using UnityEngine.UI;

// 이미지 뷰어 오버레이 프리팹이 노출하는 파트들. ImageViewer가 이 참조들로 줌인/줌아웃을 구동한다.
// 인스펙터에서 자유롭게 배치·수정하고, 비어 있는 참조는 ImageViewer가 안전하게 무시한다.
public class ImageViewerOverlay : MonoBehaviour
{
    [Tooltip("창 전체를 덮는 루트(stretch). 비우면 이 오브젝트 자신을 사용")]
    public RectTransform Root;
    [Tooltip("배경(어둡게). 클릭 시 닫기 대상이기도 함")]
    public Image Backdrop;
    [Tooltip("확대/축소되는 사진 이미지")]
    public Image ZoomImage;
    [Tooltip("누르면 닫히는 버튼들(보통 배경, 사진)")]
    public Button[] CloseButtons;
    [Tooltip("(선택) 갤러리에 저장 버튼. 저장 동작이 연결될 때만 표시됨")]
    public Button SaveButton;

    [Tooltip("드래그 이동 시 가장자리 너머로 허용할 여유(사진 크기 대비 비율). 0.1 = 사진 크기의 10%")]
    [Range(0f, 1f)]
    public float PanPaddingRatio = 0.1f;

    public RectTransform ResolveRoot()
    {
        return Root != null ? Root : transform as RectTransform;
    }
}
