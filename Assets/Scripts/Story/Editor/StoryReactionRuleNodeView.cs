#if UNITY_EDITOR
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class StoryReactionRuleNodeView : Node
{
    private Label previewLabel;

    public StoryReactionRule Rule { get; }
    public event System.Action<StoryReactionRule> RuleSelected;

    public StoryReactionRuleNodeView(StoryReactionRule rule)
    {
        Rule = rule;
        title = BuildTitle();
        capabilities |= Capabilities.Movable | Capabilities.Deletable | Capabilities.Selectable;

        previewLabel = new Label(BuildPreview())
        {
            style =
            {
                whiteSpace = WhiteSpace.Normal,
                marginLeft = 6f,
                marginRight = 6f,
                marginTop = 5f,
                marginBottom = 5f,
                maxWidth = 240f
            }
        };
        extensionContainer.Add(previewLabel);

        SetPosition(new Rect(rule.EditorPosition, new Vector2(260f, 130f)));
        RefreshExpandedState();
    }

    public override void OnSelected()
    {
        base.OnSelected();
        RuleSelected?.Invoke(Rule);
    }

    public void RefreshVisual()
    {
        title = BuildTitle();
        if (previewLabel != null)
            previewLabel.text = BuildPreview();
    }

    private string BuildTitle()
    {
        if (Rule == null)
            return "Missing Rule";

        if (!string.IsNullOrWhiteSpace(Rule.DisplayName))
            return Rule.DisplayName;

        return Rule.TriggerEvent != null ? Rule.TriggerEvent.DisplayName : "Reaction Rule";
    }

    private string BuildPreview()
    {
        if (Rule == null)
            return "Missing rule data.";

        string trigger = Rule.TriggerEvent != null ? Rule.TriggerEvent.DisplayName : "Missing trigger";
        string subject = string.IsNullOrWhiteSpace(Rule.SubjectFilter) ? "any subject" : Rule.SubjectFilter;
        return $"Trigger: {trigger}\nSubject: {subject}\nPriority: {Rule.Priority}\nConditions: {Rule.Conditions.Count}\nActions: {Rule.Actions.Count}";
    }
}
#endif
