#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class StoryReactionGraphView : GraphView
{
    private StoryReactionGraphSO graph;
    private readonly Dictionary<string, StoryReactionRuleNodeView> nodesByRuleId = new Dictionary<string, StoryReactionRuleNodeView>();

    public event System.Action<StoryReactionRule> RuleSelected;

    public StoryReactionGraphView()
    {
        SetupZoom(ContentZoomer.DefaultMinScale, 2.5f);
        this.AddManipulator(new ContentDragger());
        this.AddManipulator(new SelectionDragger());
        this.AddManipulator(new RectangleSelector());

        GridBackground grid = new GridBackground();
        Insert(0, grid);
        grid.StretchToParentSize();

        graphViewChanged = OnGraphViewChanged;
    }

    public void Populate(StoryReactionGraphSO target)
    {
        graph = target;
        graphViewChanged -= OnGraphViewChanged;
        DeleteElements(graphElements.ToList());
        graphViewChanged += OnGraphViewChanged;
        nodesByRuleId.Clear();

        if (graph == null)
            return;

        IReadOnlyList<StoryReactionRule> rules = graph.Rules;
        for (int i = 0; i < rules.Count; i++)
        {
            StoryReactionRule rule = rules[i];
            if (rule == null)
                continue;

            EnsureRuleId(rule);
            StoryReactionRuleNodeView nodeView = new StoryReactionRuleNodeView(rule);
            nodeView.RuleSelected += HandleRuleSelected;
            AddElement(nodeView);
            nodesByRuleId[rule.RuleId] = nodeView;
        }
    }

    public void SelectRule(StoryReactionRule rule)
    {
        ClearSelection();
        if (rule != null && nodesByRuleId.TryGetValue(rule.RuleId, out StoryReactionRuleNodeView nodeView))
            AddToSelection(nodeView);
    }

    public void RefreshRuleNode(string ruleId)
    {
        if (string.IsNullOrEmpty(ruleId))
            return;

        if (nodesByRuleId.TryGetValue(ruleId, out StoryReactionRuleNodeView nodeView))
            nodeView.RefreshVisual();
    }

    public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
    {
        if (graph != null)
        {
            Vector2 position = contentViewContainer.WorldToLocal(evt.mousePosition);
            evt.menu.AppendAction("Add Reaction Rule", _ => CreateRule(position));
        }

        base.BuildContextualMenu(evt);
    }

    private void CreateRule(Vector2 position)
    {
        if (graph == null)
            return;

        Undo.RecordObject(graph, "Add Story Reaction Rule");
        StoryReactionRule rule = graph.Editor_AddRule(position);
        EditorUtility.SetDirty(graph);

        StoryReactionRuleNodeView nodeView = new StoryReactionRuleNodeView(rule);
        nodeView.RuleSelected += HandleRuleSelected;
        AddElement(nodeView);
        nodesByRuleId[rule.RuleId] = nodeView;
        HandleRuleSelected(rule);
    }

    private GraphViewChange OnGraphViewChanged(GraphViewChange change)
    {
        if (graph == null)
            return change;

        Undo.RecordObject(graph, "Edit Story Reaction Graph");

        if (change.elementsToRemove != null)
        {
            foreach (GraphElement element in change.elementsToRemove)
            {
                if (element is StoryReactionRuleNodeView nodeView)
                {
                    nodesByRuleId.Remove(nodeView.Rule.RuleId);
                    graph.Editor_RemoveRule(nodeView.Rule);
                }
            }
        }

        if (change.movedElements != null)
        {
            foreach (GraphElement element in change.movedElements)
            {
                if (element is StoryReactionRuleNodeView nodeView)
                    nodeView.Rule.Editor_SetEditorPosition(nodeView.GetPosition().position);
            }
        }

        EditorUtility.SetDirty(graph);
        return change;
    }

    private void HandleRuleSelected(StoryReactionRule rule)
    {
        RuleSelected?.Invoke(rule);
    }

    private static void EnsureRuleId(StoryReactionRule rule)
    {
        if (!string.IsNullOrWhiteSpace(rule.RuleId))
            return;

        rule.Editor_SetRuleId(System.Guid.NewGuid().ToString("N"));
    }
}
#endif
