using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public class OSProgramWindowFocusRelay : MonoBehaviour, IPointerDownHandler
{
    [SerializeField] private OSProgramWindow window;

    public void SetWindow(OSProgramWindow nextWindow)
    {
        window = nextWindow;
    }

    private void Awake()
    {
        CacheWindow();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        CacheWindow();
    }
#endif

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData == null)
            return;

        CacheWindow();

        if (window != null)
            window.BringToFront();
    }

    private void CacheWindow()
    {
        if (window == null)
            window = GetComponentInParent<OSProgramWindow>(true);
    }
}
