using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_InputField))]
public sealed class ProgramMemoSubmitBlocker : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    [SerializeField] private TMP_InputField inputField;

    private InputSystemUIInputModule uiInputModule;
    private InputActionReference cachedSubmitAction;
    private bool submitBlocked;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();

        if (inputField != null && inputField.isFocused)
            BlockSubmit();
    }

    private void OnDisable()
    {
        RestoreSubmit();
    }

    private void OnDestroy()
    {
        RestoreSubmit();
    }

    public void OnSelect(BaseEventData eventData)
    {
        BlockSubmit();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        RestoreSubmit();
    }

    private void CacheReferences()
    {
        if (inputField == null)
            inputField = GetComponent<TMP_InputField>();
    }

    private void BlockSubmit()
    {
        if (submitBlocked)
            return;

        uiInputModule = EventSystem.current != null
            ? EventSystem.current.currentInputModule as InputSystemUIInputModule
            : null;

        if (uiInputModule == null || uiInputModule.submit == null)
            return;

        cachedSubmitAction = uiInputModule.submit;
        uiInputModule.submit = null;
        submitBlocked = true;
    }

    private void RestoreSubmit()
    {
        if (!submitBlocked)
            return;

        if (uiInputModule != null && uiInputModule.submit == null)
            uiInputModule.submit = cachedSubmitAction;

        cachedSubmitAction = null;
        uiInputModule = null;
        submitBlocked = false;
    }
}
