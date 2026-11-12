#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class StoryReactionGraphWindow : EditorWindow
{
    [SerializeField] private StoryReactionGraphSO graph;

    private StoryReactionGraphView graphView;
    private ScrollView inspectorPanel;
    private HelpBox validationBox;
    private string selectedRuleId;

    public static void Open(StoryReactionGraphSO target)
    {
        StoryReactionGraphWindow window = GetWindow<StoryReactionGraphWindow>();
        window.titleContent = new GUIContent("Story Reaction Graph");
        window.minSize = new Vector2(720f, 420f);
        window.graph = target;
        window.BuildUI();
        window.Focus();
    }

    [MenuItem("Window/Story/Reaction Graph")]
    private static void OpenFromMenu()
    {
        Open(Selection.activeObject as StoryReactionGraphSO);
    }

    [OnOpenAsset]
    private static bool OnOpenAsset(int instanceId, int line)
    {
        if (EditorUtility.EntityIdToObject(instanceId) is StoryReactionGraphSO target)
        {
            Open(target);
            return true;
        }

        return false;
    }

    private void OnEnable()
    {
        if (graph != null)
            BuildUI();
    }

    private void BuildUI()
    {
        rootVisualElement.Clear();

        Toolbar toolbar = new Toolbar();
        ObjectField graphField = new ObjectField
        {
            objectType = typeof(StoryReactionGraphSO),
            value = graph,
            allowSceneObjects = false,
            style = { minWidth = 260f }
        };
        graphField.RegisterValueChangedCallback(evt =>
        {
            graph = evt.newValue as StoryReactionGraphSO;
            BuildUI();
        });
        toolbar.Add(graphField);
        toolbar.Add(new ToolbarButton(AddRule) { text = "Add Rule" });
        toolbar.Add(new ToolbarButton(Save) { text = "Save" });
        toolbar.Add(new ToolbarButton(Reload) { text = "Reload" });
        rootVisualElement.Add(toolbar);

        validationBox = new HelpBox(string.Empty, HelpBoxMessageType.Warning)
        {
            style =
            {
                display = DisplayStyle.None,
                marginLeft = 4f,
                marginRight = 4f
            }
        };
        rootVisualElement.Add(validationBox);

        VisualElement body = new VisualElement
        {
            style =
            {
                flexDirection = FlexDirection.Row,
                flexGrow = 1f
            }
        };
        rootVisualElement.Add(body);

        graphView = new StoryReactionGraphView
        {
            style = { flexGrow = 1f }
        };
        graphView.RuleSelected += ShowRuleInspector;
        body.Add(graphView);

        inspectorPanel = new ScrollView
        {
            style =
            {
                width = 360f,
                flexShrink = 0f,
                paddingLeft = 6f,
                paddingRight = 6f,
                paddingTop = 6f,
                borderLeftWidth = 1f,
                borderLeftColor = new Color(0f, 0f, 0f, 0.35f)
            }
        };
        body.Add(inspectorPanel);

        graphView.Populate(graph);
        ShowRuleInspector(null);
        RefreshValidation();
    }

    private void AddRule()
    {
        if (graph == null)
            return;

        Undo.RecordObject(graph, "Add Story Reaction Rule");
        StoryReactionRule rule = graph.Editor_AddRule(new Vector2(120f, 120f));
        EditorUtility.SetDirty(graph);
        graphView?.Populate(graph);
        graphView?.SelectRule(rule);
        ShowRuleInspector(rule);
        RefreshValidation();
    }

    private void Save()
    {
        if (graph != null)
        {
            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssets();
        }
    }

    private void Reload()
    {
        BuildUI();
    }

    private void ShowRuleInspector(StoryReactionRule rule)
    {
        if (inspectorPanel == null)
            return;

        inspectorPanel.Clear();
        selectedRuleId = rule != null ? rule.RuleId : null;

        if (graph == null)
        {
            inspectorPanel.Add(new HelpBox("Select a StoryReactionGraphSO asset.", HelpBoxMessageType.Info));
            return;
        }

        if (rule == null)
        {
            inspectorPanel.Add(new HelpBox("Select a rule node to edit it.", HelpBoxMessageType.Info));
            return;
        }

        int index = graph.Editor_Rules.IndexOf(rule);
        if (index < 0)
            return;

        SerializedObject serializedObject = new SerializedObject(graph);
        SerializedProperty rulesProperty = serializedObject.FindProperty("rules");
        SerializedProperty ruleProperty = rulesProperty.GetArrayElementAtIndex(index);

        PropertyField field = new PropertyField(ruleProperty, "Reaction Rule");
        field.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
        {
            EditorUtility.SetDirty(graph);
            graphView.RefreshRuleNode(selectedRuleId);
            RefreshValidation();
        });
        inspectorPanel.Add(field);
        inspectorPanel.Bind(serializedObject);
    }

    private void RefreshValidation()
    {
        if (validationBox == null)
            return;

        if (graph == null)
        {
            validationBox.style.display = DisplayStyle.None;
            return;
        }

        string[] warnings = graph.ValidateGraph().ToArray();
        if (warnings.Length == 0)
        {
            validationBox.style.display = DisplayStyle.None;
            return;
        }

        validationBox.text = string.Join("\n", warnings);
        validationBox.style.display = DisplayStyle.Flex;
    }
}
#endif
