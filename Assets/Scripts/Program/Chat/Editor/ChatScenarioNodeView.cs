#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

// ChatBeat 하나를 그래프 노드로 표현한다. 입력 포트 1개와,
// 분기가 있으면 분기 종류에 맞는 출력 포트를, 없으면 기본 다음(default-next) 출력 포트 1개를 만든다.
public class ChatScenarioNodeView : Node
{
    public ChatScenarioSO Scenario { get; }
    public ChatBeat Beat { get; }
    public Port InputPort { get; private set; }
    public Port DefaultOutputPort { get; private set; }
    public readonly List<Port> BranchPorts = new List<Port>();

    private static readonly Color EntryColor = new Color(0.18f, 0.42f, 0.22f);
    private static readonly Color EndColor = new Color(0.48f, 0.18f, 0.18f);
    private static readonly Color MonologueColor = new Color(0.38f, 0.24f, 0.52f);
    private static readonly Color TextColor = new Color(0.24f, 0.28f, 0.34f);
    private static readonly Color PhotoColor = new Color(0.16f, 0.32f, 0.52f);
    private static readonly Color FileColor = new Color(0.46f, 0.34f, 0.14f);
    private readonly Func<string, string, string> previewTextResolver;
    private readonly Func<ChatLine, string> attachmentLabelResolver;
    private Capabilities editableCapabilities;
    private bool structureEditingEnabled = true;
    private Label previewLabel;

    public ChatScenarioNodeView(
        ChatScenarioSO scenario,
        ChatBeat beat,
        Func<string, string, string> previewTextResolver = null,
        Func<ChatLine, string> attachmentLabelResolver = null)
    {
        Scenario = scenario;
        Beat = beat;
        this.previewTextResolver = previewTextResolver;
        this.attachmentLabelResolver = attachmentLabelResolver;

        title = BuildTitle();

        InputPort = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(bool));
        InputPort.portName = "In";
        inputContainer.Add(InputPort);

        BuildBody();
        BuildOutputs();
        RefreshEntryHighlight();

        expanded = true;
        RefreshExpandedState();
        RefreshPorts();

        SetPosition(new Rect(beat.EditorPosition, new Vector2(240f, 140f)));
        editableCapabilities = capabilities;
    }

    public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
    {
        if (Scenario != null)
        {
            evt.menu.AppendAction(
                "시작 노드로 지정",
                _ =>
                {
                    if (!structureEditingEnabled)
                        return;

                    Undo.RecordObject(Scenario, "Set Entry Node");
                    Scenario.Editor_SetEntryNodeId(Beat.NodeId);
                    EditorUtility.SetDirty(Scenario);
                    GetFirstAncestorOfType<ChatScenarioGraphView>()?.RefreshAllEntryHighlights();
                },
                _ => structureEditingEnabled
                    ? DropdownMenuAction.Status.Normal
                    : DropdownMenuAction.Status.Disabled);
            evt.menu.AppendSeparator();
        }

        base.BuildContextualMenu(evt);
    }

    public void SetStructureEditingEnabled(bool enabled)
    {
        structureEditingEnabled = enabled;
        capabilities = enabled
            ? editableCapabilities
            : editableCapabilities & ~(Capabilities.Movable | Capabilities.Deletable);

        InputPort?.SetEnabled(enabled);
        DefaultOutputPort?.SetEnabled(enabled);
        for (int i = 0; i < BranchPorts.Count; i++)
            BranchPorts[i]?.SetEnabled(enabled);
    }

    public void RefreshEntryHighlight()
    {
        bool isEntry = Scenario != null && Scenario.EntryNode == Beat;
        titleContainer.style.backgroundColor = new StyleColor(ResolveNodeColor(isEntry));
        title = isEntry ? "▶ " + BuildTitle() : BuildTitle();
    }

    public void RefreshVisual()
    {
        title = BuildTitle();

        if (previewLabel != null)
            previewLabel.text = BuildLinePreview();

        RefreshChoicePortLabels();
        RefreshEntryHighlight();
        expanded = true;
        RefreshExpandedState();
        RefreshPorts();
    }

    private string BuildTitle()
    {
        if (Beat.IsEndNode)
        {
            string actionId = Beat.EndNode != null ? Beat.EndNode.ActionId : string.Empty;
            return string.IsNullOrWhiteSpace(actionId) ? "■ End" : "■ End: " + Shorten(actionId, 18);
        }

        ChatLine line = Beat.Line;
        string prefix = Beat.IsMonologueNode ? "◇ 혼잣말: " : string.Empty;

        if (line != null && line.MessageKind == ChatMessageKind.Photo)
            return prefix + (line.Picture != null ? Shorten(GetPictureFileName(line.Picture), 22) : "(사진 없음)");

        if (line != null && line.MessageKind == ChatMessageKind.File)
        {
            string attachmentLabel = ResolveAttachmentLabel(line);
            return prefix + (string.IsNullOrEmpty(attachmentLabel)
                ? "(파일 없음)"
                : Shorten(attachmentLabel, 22));
        }

        if (line != null && !string.IsNullOrWhiteSpace(line.SourceText))
            return prefix + Shorten(ResolvePreviewText(line.LocalizationKey, line.SourceText), 22);

        if (Beat.IsMonologueNode)
            return "◇ 혼잣말";

        return string.IsNullOrEmpty(Beat.NodeId) ? "Node" : "Node " + Beat.NodeId.Substring(0, Mathf.Min(6, Beat.NodeId.Length));
    }

    private Color ResolveNodeColor(bool isEntry)
    {
        if (isEntry)
            return EntryColor;

        if (Beat.IsEndNode)
            return EndColor;

        if (Beat.IsMonologueNode)
            return MonologueColor;

        ChatLine line = Beat.Line;
        if (line == null)
            return TextColor;

        switch (line.MessageKind)
        {
            case ChatMessageKind.Photo:
                return PhotoColor;

            case ChatMessageKind.File:
                return FileColor;

            default:
                return TextColor;
        }
    }

    private void BuildBody()
    {
        previewLabel = new Label(BuildLinePreview())
        {
            style =
            {
                whiteSpace = WhiteSpace.Normal,
                marginLeft = 6,
                marginRight = 6,
                marginTop = 4,
                marginBottom = 4,
                maxWidth = 220
            }
        };
        extensionContainer.Add(previewLabel);
    }

    public override void OnSelected()
    {
        base.OnSelected();
        GetFirstAncestorOfType<ChatScenarioGraphView>()?.RaiseNodeSelected(Beat);
    }

    private string BuildLinePreview()
    {
        if (Beat.IsEndNode)
        {
            ChatEndNode endNode = Beat.EndNode;

            if (endNode == null)
                return "시나리오 종료";

            var parts = new List<string>();

            if (endNode.ActionStartDelay > 0f)
                parts.Add($"Delay: {endNode.ActionStartDelay:0.##}s");

            if (endNode.ActivateTempEnd)
                parts.Add("TempEnd");

            if (!string.IsNullOrWhiteSpace(endNode.ActionId))
                parts.Add("Action: " + endNode.ActionId);

            return parts.Count > 0 ? string.Join(" · ", parts) : "시나리오 종료";
        }

        ChatLine line = Beat.Line;

        if (line == null)
            return "(빈 노드)";

        if (Beat.IsMonologueNode)
            return "혼잣말 · " + BuildMessageKindLabel(line.MessageKind);

        return BuildMessageKindLabel(line.MessageKind);
    }

    private static string BuildMessageKindLabel(ChatMessageKind messageKind)
    {
        switch (messageKind)
        {
            case ChatMessageKind.Photo:
                return "사진";

            case ChatMessageKind.File:
                return "파일";

            default:
                return "텍스트";
        }
    }

    private static string GetPictureFileName(Sprite picture)
    {
        string assetPath = picture != null ? AssetDatabase.GetAssetPath(picture) : string.Empty;
        return string.IsNullOrEmpty(assetPath) ? picture.name : Path.GetFileName(assetPath);
    }

    private void BuildOutputs()
    {
        if (Beat.IsEndNode)
        {
            titleContainer.style.backgroundColor = new StyleColor(EndColor);
            return;
        }

        if (Beat.HasBranch)
        {
            ChatBranch branch = Beat.Branch;

            if (branch != null && branch.IsChoice)
            {
                IReadOnlyList<ChatChoice> choices = branch.Choices;

                for (int i = 0; i < choices.Count; i++)
                {
                    ChatChoice choice = choices[i];
                    AddChoicePort(choice, BuildChoiceLabel(choice, i, false), false);

                    if (choice != null && choice.HasConditions)
                        AddChoicePort(choice, BuildChoiceLabel(choice, i, true), true);
                }
            }
            else if (branch != null && branch.IsPictureSubmission)
            {
                IReadOnlyList<ChatPictureSubmissionRoute> pictureRoutes = branch.PictureRoutes;

                for (int i = 0; i < pictureRoutes.Count; i++)
                {
                    ChatPictureSubmissionRoute route = pictureRoutes[i];
                    string label = BuildPictureRouteLabel(route, i);
                    AddBranchPort(ChatBranchRouteKind.PictureMatch, label, i);
                }

                AddBranchPort(ChatBranchRouteKind.PictureOther, "📷 기타");
            }
            else if (branch != null && branch.IsOrgChartSubmission)
            {
                AddBranchPort(ChatBranchRouteKind.OrgChartCorrect, "📄 정답");
                AddBranchPort(ChatBranchRouteKind.OrgChartIncorrect, "📄 오답");
            }
            else if (branch != null && branch.IsTextAnswer)
            {
                AddBranchPort(ChatBranchRouteKind.TextAnswerCorrect, "⌨ 정답");
            }

            return;
        }

        DefaultOutputPort = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Single, typeof(bool));
        DefaultOutputPort.portName = "다음";
        DefaultOutputPort.userData = null;
        outputContainer.Add(DefaultOutputPort);
    }

    private void AddChoicePort(ChatChoice choice, string label, bool isFail)
    {
        Port port = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Single, typeof(bool));
        port.portName = label;
        port.userData = new ChatBranchPortData(choice, isFail);
        outputContainer.Add(port);
        BranchPorts.Add(port);
    }

    private void AddBranchPort(ChatBranchRouteKind routeKind, string label, int routeIndex = -1)
    {
        Port port = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Single, typeof(bool));
        port.portName = label;
        port.userData = new ChatBranchPortData(routeKind, routeIndex);
        outputContainer.Add(port);
        BranchPorts.Add(port);
    }

    private static string BuildPictureRouteLabel(ChatPictureSubmissionRoute route, int index)
    {
        string pictureName = route != null && route.Picture != null
            ? Shorten(route.Picture.name, 14)
            : $"사진 {index + 1}";

        return "📷 " + pictureName;
    }

    private string BuildChoiceLabel(ChatChoice choice, int index, bool isFail)
    {
        string text = choice != null && !string.IsNullOrWhiteSpace(choice.SourceText)
            ? Shorten(ResolvePreviewText(choice.LocalizationKey, choice.SourceText), 16)
            : $"입력 {index + 1}";

        if (choice != null && choice.HasConditions)
            return (isFail ? "실패: " : "성공: ") + text;

        return text;
    }

    private void RefreshChoicePortLabels()
    {
        ChatBranch branch = Beat != null && !Beat.IsEndNode ? Beat.Branch : null;
        if (branch == null || !branch.IsChoice)
            return;

        IReadOnlyList<ChatChoice> choices = branch.Choices;
        for (int i = 0; i < BranchPorts.Count; i++)
        {
            if (BranchPorts[i]?.userData is not ChatBranchPortData data || data.Choice == null)
                continue;

            int choiceIndex = IndexOfChoice(choices, data.Choice);
            if (choiceIndex >= 0)
                BranchPorts[i].portName = BuildChoiceLabel(data.Choice, choiceIndex, data.IsFail);
        }
    }

    private static int IndexOfChoice(IReadOnlyList<ChatChoice> choices, ChatChoice target)
    {
        if (choices == null || target == null)
            return -1;

        for (int i = 0; i < choices.Count; i++)
        {
            if (ReferenceEquals(choices[i], target))
                return i;
        }

        return -1;
    }

    private string ResolvePreviewText(string localizationKey, string sourceText)
    {
        sourceText ??= string.Empty;
        return previewTextResolver != null
            ? previewTextResolver(localizationKey, sourceText)
            : sourceText;
    }

    private string ResolveAttachmentLabel(ChatLine line)
    {
        if (attachmentLabelResolver != null)
            return attachmentLabelResolver(line) ?? string.Empty;

        if (line?.AttachmentFileNode != null)
            return line.AttachmentFileNode.DisplayNameFallback;

        return line?.AttachmentProgram != null ? line.AttachmentProgram.name : string.Empty;
    }

    private static string Shorten(string value, int max)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        value = value.Replace("\n", " ").Replace("\r", " ");
        return value.Length <= max ? value : value.Substring(0, max) + "…";
    }
}

public enum ChatBranchRouteKind
{
    ChoicePass,
    ChoiceFail,
    PictureMatch,
    PictureOther,
    OrgChartCorrect,
    OrgChartIncorrect,
    TextAnswerCorrect
}

// 출력 포트가 어떤 분기 경로인지 식별하기 위한 userData.
public class ChatBranchPortData
{
    public ChatBranchPortData(ChatChoice choice, bool isFail)
    {
        Choice = choice;
        IsFail = isFail;
        RouteKind = isFail ? ChatBranchRouteKind.ChoiceFail : ChatBranchRouteKind.ChoicePass;
    }

    public ChatBranchPortData(ChatBranchRouteKind routeKind, int routeIndex = -1)
    {
        RouteKind = routeKind;
        RouteIndex = routeIndex;
    }

    public ChatChoice Choice { get; }
    public bool IsFail { get; }
    public ChatBranchRouteKind RouteKind { get; }
    public int RouteIndex { get; }
}
#endif
