using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Program/Todo/Task Definition")]
public class TodoTaskDefinitionSO : ScriptableObject
{
    [SerializeField] private string taskId;
    [SerializeField] private string title;
    [TextArea(2, 6)]
    [SerializeField] private string description;
    [SerializeField] private Color noteColor = new Color(1f, 0.92f, 0.55f, 1f);
    [SerializeField] private bool editable;
    [SerializeField] private bool deletable;

    public string TaskId => taskId;
    public string Title => title;
    public string Description => description;
    public Color NoteColor => noteColor;
    public bool Editable => editable;
    public bool Deletable => deletable;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(taskId))
            taskId = Guid.NewGuid().ToString("N");
    }
#endif
}
