#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

public class ChatScenarioGraphView : GraphView
{
    public const string DefaultPreviewLocaleCode = "ko";

    private const float MaxZoomScale = 3f;
    private const float PasteOffset = 34f;

    private static readonly List<ChatScenarioClipboardNode> clipboardNodes =
        new List<ChatScenarioClipboardNode>();

    private ChatScenarioSO scenario;
    private readonly Dictionary<string, ChatScenarioNodeView> nodeViewsById = new Dictionary<string, ChatScenarioNodeView>();
    private bool isPopulating;
    private int pasteCount;
    private string previewLocaleCode = DefaultPreviewLocaleCode;
    private StringTable previewStringTable;
    private bool previewTableResolved;
    private bool structureEditingEnabled = true;

    public event System.Action<ChatBeat> NodeSelected;
    public event System.Action ScenarioChanged;

    public string PreviewLocaleCode => previewLocaleCode;
    public bool StructureEditingEnabled => structureEditingEnabled;

    public void RaiseNodeSelected(ChatBeat beat)
    {
        NodeSelected?.Invoke(beat);
    }

    /// <summary>
    /// Changes only the graph preview language. This never changes LocalizationSettings.SelectedLocale
    /// or any serialized chat graph data.
    /// </summary>
    public void SetPreviewLocaleCode(string localeCode)
    {
        previewLocaleCode = string.IsNullOrWhiteSpace(localeCode)
            ? DefaultPreviewLocaleCode
            : localeCode.Trim();
        previewStringTable = FindExactPreviewTable(previewLocaleCode);
        previewTableResolved = true;
        structureEditingEnabled = IsKoreanPreviewLocale(previewLocaleCode);

        foreach (ChatScenarioNodeView nodeView in nodeViewsById.Values)
        {
            if (nodeView != null)
            {
                nodeView.SetStructureEditingEnabled(structureEditingEnabled);
                nodeView.RefreshVisual();
            }
        }

        edges.ForEach(ApplyEdgeEditingState);
    }

    public ChatScenarioGraphView()
    {
        style.flexGrow = 1f;
        focusable = true;

        SetupZoom(ContentZoomer.DefaultMinScale, MaxZoomScale);
        this.AddManipulator(new ContentDragger());
        this.AddManipulator(new SelectionDragger());
        this.AddManipulator(new RectangleSelector());

        var grid = new GridBackground();
        Insert(0, grid);
        grid.StretchToParentSize();

        graphViewChanged = OnGraphViewChanged;
        RegisterCallback<MouseDownEvent>(_ => Focus());
        RegisterCallback<KeyDownEvent>(HandleKeyDown);
        RegisterCallback<ValidateCommandEvent>(HandleValidateCommand);
        RegisterCallback<ExecuteCommandEvent>(HandleExecuteCommand);
    }

    public void Populate(ChatScenarioSO target)
    {
        scenario = target;

        isPopulating = true;
        graphViewChanged -= OnGraphViewChanged;
        DeleteElements(graphElements.ToList());
        graphViewChanged += OnGraphViewChanged;
        isPopulating = false;

        nodeViewsById.Clear();

        if (scenario == null)
            return;

        List<ChatBeat> beats = scenario.Editor_Beats;

        // 노드 생성
        for (int i = 0; i < beats.Count; i++)
        {
            ChatBeat beat = beats[i];

            if (beat == null || string.IsNullOrEmpty(beat.NodeId))
                continue;

            var nodeView = new ChatScenarioNodeView(
                scenario,
                beat,
                ResolvePreviewText,
                ResolveAttachmentPreviewText);
            nodeView.SetStructureEditingEnabled(structureEditingEnabled);
            AddElement(nodeView);
            nodeViewsById[beat.NodeId] = nodeView;
        }

        // 엣지 연결
        foreach (ChatScenarioNodeView nodeView in nodeViewsById.Values)
        {
            ChatBeat beat = nodeView.Beat;

            if (beat.HasBranch)
            {
                for (int c = 0; c < nodeView.BranchPorts.Count; c++)
                {
                    if (nodeView.BranchPorts[c].userData is not ChatBranchPortData data)
                        continue;

                    string targetNodeId = ResolveTargetNodeId(beat, data);
                    ConnectByNodeId(nodeView.BranchPorts[c], targetNodeId);
                }
            }
            else if (nodeView.DefaultOutputPort != null)
            {
                ConnectByNodeId(nodeView.DefaultOutputPort, beat.DefaultNextNodeId);
            }
        }
    }

    public void RefreshAllEntryHighlights()
    {
        foreach (ChatScenarioNodeView nodeView in nodeViewsById.Values)
            nodeView.RefreshEntryHighlight();
    }

    public bool TryGetNodeView(string nodeId, out ChatScenarioNodeView nodeView)
    {
        if (string.IsNullOrEmpty(nodeId))
        {
            nodeView = null;
            return false;
        }

        return nodeViewsById.TryGetValue(nodeId, out nodeView) && nodeView != null;
    }

    public void SelectNodeById(string nodeId)
    {
        ClearSelection();

        if (TryGetNodeView(nodeId, out ChatScenarioNodeView nodeView))
            AddToSelection(nodeView);
    }

    public void SelectNodes(IReadOnlyList<string> nodeIds)
    {
        ClearSelection();
        ChatBeat lastSelectedBeat = null;

        if (nodeIds != null)
        {
            for (int i = 0; i < nodeIds.Count; i++)
            {
                if (!TryGetNodeView(nodeIds[i], out ChatScenarioNodeView nodeView))
                    continue;

                AddToSelection(nodeView);
                lastSelectedBeat = nodeView.Beat;
            }
        }

        NodeSelected?.Invoke(lastSelectedBeat);
    }

    public void RefreshNodeView(ChatBeat beat)
    {
        if (beat == null)
            return;

        if (!TryGetNodeView(beat.NodeId, out ChatScenarioNodeView nodeView))
            return;

        nodeView.RefreshVisual();
    }

    private void ConnectByNodeId(Port outputPort, string targetNodeId)
    {
        if (string.IsNullOrEmpty(targetNodeId))
            return;

        if (!nodeViewsById.TryGetValue(targetNodeId, out ChatScenarioNodeView targetView) || targetView == null)
            return;

        Edge edge = outputPort.ConnectTo(targetView.InputPort);
        ApplyEdgeEditingState(edge);
        AddElement(edge);
    }

    private void ApplyEdgeEditingState(Edge edge)
    {
        if (edge == null)
            return;

        if (structureEditingEnabled)
            edge.capabilities |= Capabilities.Deletable;
        else
            edge.capabilities &= ~Capabilities.Deletable;
    }

    public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
    {
        var compatible = new List<Port>();

        ports.ForEach(port =>
        {
            if (startPort == port)
                return;

            if (startPort.node == port.node)
                return;

            if (startPort.direction == port.direction)
                return;

            compatible.Add(port);
        });

        return compatible;
    }

    public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
    {
        if (scenario != null)
        {
            Vector2 localMousePosition = contentViewContainer.WorldToLocal(evt.mousePosition);
            DropdownMenuAction.Status editStatus = structureEditingEnabled
                ? DropdownMenuAction.Status.Normal
                : DropdownMenuAction.Status.Disabled;
            evt.menu.AppendAction(
                "대사 노드 추가",
                _ => CreateNode(localMousePosition, ChatNodeKind.Dialogue),
                _ => editStatus);
            evt.menu.AppendAction(
                "혼잣말 노드 추가",
                _ => CreateNode(localMousePosition, ChatNodeKind.Monologue),
                _ => editStatus);
            evt.menu.AppendAction(
                "종료 노드 추가",
                _ => CreateNode(localMousePosition, ChatNodeKind.End),
                _ => editStatus);
            evt.menu.AppendSeparator();
            evt.menu.AppendAction("복사", _ => CopySelectionToClipboard(), CanCopySelection() ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
            evt.menu.AppendAction(
                "붙여넣기",
                _ => PasteClipboard(),
                structureEditingEnabled && clipboardNodes.Count > 0
                    ? DropdownMenuAction.Status.Normal
                    : DropdownMenuAction.Status.Disabled);
        }

        base.BuildContextualMenu(evt);
    }

    private void CreateNode(Vector2 position, ChatNodeKind kind)
    {
        if (!structureEditingEnabled)
            return;

        string undoName = kind switch
        {
            ChatNodeKind.End => "Add Chat End Node",
            ChatNodeKind.Monologue => "Add Chat Monologue Node",
            _ => "Add Chat Node"
        };
        Undo.RecordObject(scenario, undoName);
        ChatBeat beat = scenario.Editor_AddNode(position, kind);

        var nodeView = new ChatScenarioNodeView(
            scenario,
            beat,
            ResolvePreviewText,
            ResolveAttachmentPreviewText);
        nodeView.SetStructureEditingEnabled(structureEditingEnabled);
        AddElement(nodeView);
        nodeViewsById[beat.NodeId] = nodeView;

        EditorUtility.SetDirty(scenario);
        ScenarioChanged?.Invoke();
    }

    private string ResolvePreviewText(string localizationKey, string sourceText)
    {
        sourceText ??= string.Empty;

        if (string.IsNullOrWhiteSpace(sourceText) || IsKoreanPreviewLocale(previewLocaleCode))
            return sourceText;

        if (!previewTableResolved)
        {
            previewStringTable = FindExactPreviewTable(previewLocaleCode);
            previewTableResolved = true;
        }

        StringTableEntry entry = string.IsNullOrWhiteSpace(localizationKey)
            ? null
            : previewStringTable?.GetEntry(localizationKey);
        string translatedText = entry?.Value;

        return string.IsNullOrWhiteSpace(translatedText)
            ? $"⚠ 미번역: {sourceText}"
            : translatedText;
    }

    private string ResolveAttachmentPreviewText(ChatLine line)
    {
        if (line == null)
            return string.Empty;

        OSFileNodeSO fileNode = line.AttachmentFileNode;
        if (fileNode == null)
        {
            string programName = line.AttachmentProgram != null
                ? line.AttachmentProgram.name
                : string.Empty;
            return IsKoreanPreviewLocale(previewLocaleCode) || string.IsNullOrWhiteSpace(programName)
                ? programName
                : $"⚠ 미번역: {programName}";
        }

        string fallback = fileNode.DisplayNameFallback;
        var localizedDisplayName = fileNode.LocalizedDisplayName;
        if (localizedDisplayName == null || localizedDisplayName.IsEmpty)
        {
            return IsKoreanPreviewLocale(previewLocaleCode)
                ? fallback
                : $"⚠ 미번역: {fallback}";
        }

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(
            localizedDisplayName.TableReference);
        StringTable table = FindExactLocaleTable(collection, previewLocaleCode);
        StringTableEntry entry = table?.GetEntryFromReference(localizedDisplayName.TableEntryReference);
        string localizedValue = entry?.Value;

        if (!string.IsNullOrWhiteSpace(localizedValue))
            return localizedValue;

        return IsKoreanPreviewLocale(previewLocaleCode)
            ? fallback
            : $"⚠ 미번역: {fallback}";
    }

    private static StringTable FindExactPreviewTable(string localeCode)
    {
        if (string.IsNullOrWhiteSpace(localeCode) || IsKoreanPreviewLocale(localeCode))
            return null;

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(ChatTextResolver.TableName);
        if (collection == null)
            return null;

        return FindExactLocaleTable(collection, localeCode);
    }

    private static StringTable FindExactLocaleTable(
        StringTableCollection collection,
        string localeCode)
    {
        if (collection == null || string.IsNullOrWhiteSpace(localeCode))
            return null;

        IReadOnlyList<StringTable> tables = collection.StringTables;
        for (int i = 0; i < tables.Count; i++)
        {
            StringTable table = tables[i];
            if (table != null
                && string.Equals(table.LocaleIdentifier.Code, localeCode, StringComparison.OrdinalIgnoreCase))
            {
                return table;
            }
        }

        return null;
    }

    private static bool IsKoreanPreviewLocale(string localeCode)
    {
        return string.Equals(localeCode, DefaultPreviewLocaleCode, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(localeCode)
                && localeCode.StartsWith(DefaultPreviewLocaleCode + "-", StringComparison.OrdinalIgnoreCase));
    }

    private void HandleKeyDown(KeyDownEvent evt)
    {
        if (!evt.ctrlKey && !evt.commandKey)
            return;

        switch (evt.keyCode)
        {
            case KeyCode.C:
                CopySelectionToClipboard();
                StopShortcutEvent(evt);
                break;

            case KeyCode.V:
                if (structureEditingEnabled)
                    PasteClipboard();
                StopShortcutEvent(evt);
                break;

            case KeyCode.Z:
                if (evt.shiftKey)
                    Undo.PerformRedo();
                else
                    Undo.PerformUndo();
                StopShortcutEvent(evt);
                break;

            case KeyCode.Y:
                Undo.PerformRedo();
                StopShortcutEvent(evt);
                break;
        }
    }

    private void HandleValidateCommand(ValidateCommandEvent evt)
    {
        if (IsSupportedCommand(evt.commandName))
            StopShortcutEvent(evt);
    }

    private void HandleExecuteCommand(ExecuteCommandEvent evt)
    {
        switch (evt.commandName)
        {
            case "Copy":
                CopySelectionToClipboard();
                StopShortcutEvent(evt);
                break;

            case "Paste":
                if (structureEditingEnabled)
                    PasteClipboard();
                StopShortcutEvent(evt);
                break;

            case "Undo":
                Undo.PerformUndo();
                StopShortcutEvent(evt);
                break;

            case "Redo":
                Undo.PerformRedo();
                StopShortcutEvent(evt);
                break;
        }
    }

    private static bool IsSupportedCommand(string commandName)
    {
        return commandName == "Copy"
            || commandName == "Paste"
            || commandName == "Undo"
            || commandName == "Redo";
    }

    private static void StopShortcutEvent(EventBase evt)
    {
        evt.StopImmediatePropagation();
    }

    private bool CanCopySelection()
    {
        return selection.OfType<ChatScenarioNodeView>().Any(node => node.Beat != null);
    }

    private void CopySelectionToClipboard()
    {
        List<ChatScenarioNodeView> selectedNodes = selection
            .OfType<ChatScenarioNodeView>()
            .Where(node => node.Beat != null)
            .GroupBy(node => node.Beat.NodeId, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToList();

        if (selectedNodes.Count == 0)
            return;

        Vector2 minPosition = selectedNodes[0].Beat.EditorPosition;
        for (int i = 1; i < selectedNodes.Count; i++)
            minPosition = Vector2.Min(minPosition, selectedNodes[i].Beat.EditorPosition);

        clipboardNodes.Clear();

        for (int i = 0; i < selectedNodes.Count; i++)
        {
            ChatBeat beat = selectedNodes[i].Beat;
            clipboardNodes.Add(new ChatScenarioClipboardNode(
                beat.NodeId,
                beat.Editor_CloneForClipboard(beat.EditorPosition - minPosition)));
        }

        pasteCount = 0;
    }

    private void PasteClipboard()
    {
        if (!structureEditingEnabled || scenario == null || clipboardNodes.Count == 0)
            return;

        Undo.RecordObject(scenario, "Paste Chat Scenario Nodes");

        pasteCount++;
        Vector2 origin = GetPasteOrigin() + Vector2.one * PasteOffset * Mathf.Max(0, pasteCount - 1);
        Dictionary<string, string> nodeIdMap = new Dictionary<string, string>(StringComparer.Ordinal);
        List<ChatBeat> pastedNodes = new List<ChatBeat>();
        List<string> pastedNodeIds = new List<string>();

        for (int i = 0; i < clipboardNodes.Count; i++)
        {
            ChatScenarioClipboardNode clipboardNode = clipboardNodes[i];
            ChatBeat pastedNode = clipboardNode.Template.Editor_CloneWithNewId(origin + clipboardNode.Template.EditorPosition);
            scenario.Editor_AddNode(pastedNode);
            nodeIdMap[clipboardNode.SourceNodeId] = pastedNode.NodeId;
            pastedNodes.Add(pastedNode);
            pastedNodeIds.Add(pastedNode.NodeId);
        }

        for (int i = 0; i < pastedNodes.Count; i++)
            RemapPastedNodeTargets(pastedNodes[i], nodeIdMap);

        EditorUtility.SetDirty(scenario);
        Populate(scenario);
        SelectNodes(pastedNodeIds);
        ScenarioChanged?.Invoke();
    }

    private Vector2 GetPasteOrigin()
    {
        return contentViewContainer.WorldToLocal(worldBound.center);
    }

    private static void RemapPastedNodeTargets(ChatBeat beat, Dictionary<string, string> nodeIdMap)
    {
        if (beat == null || nodeIdMap == null)
            return;

        if (!beat.HasBranch)
        {
            beat.Editor_SetDefaultNextNodeId(ResolvePastedTarget(beat.DefaultNextNodeId, nodeIdMap));
            return;
        }

        ChatBranch branch = beat.Editor_Branch;

        if (branch == null)
            return;

        if (branch.IsChoice)
        {
            List<ChatChoice> choices = branch.Editor_Choices;
            for (int i = 0; i < choices.Count; i++)
            {
                ChatChoice choice = choices[i];

                if (choice == null)
                    continue;

                choice.Editor_SetTargetNodeId(ResolvePastedTarget(choice.TargetNodeId, nodeIdMap));
                choice.Editor_SetFailTargetNodeId(ResolvePastedTarget(choice.FailTargetNodeId, nodeIdMap));
            }
        }
        else if (branch.IsPictureSubmission)
        {
            List<ChatPictureSubmissionRoute> routes = branch.Editor_PictureRoutes;
            for (int i = 0; i < routes.Count; i++)
            {
                if (routes[i] != null)
                    routes[i].Editor_SetTargetNodeId(ResolvePastedTarget(routes[i].TargetNodeId, nodeIdMap));
            }

            branch.Editor_SetPictureOtherTargetNodeId(ResolvePastedTarget(branch.PictureOtherTargetNodeId, nodeIdMap));
        }
        else if (branch.IsOrgChartSubmission)
        {
            branch.Editor_SetOrgChartCorrectTargetNodeId(ResolvePastedTarget(branch.OrgChartCorrectTargetNodeId, nodeIdMap));
            branch.Editor_SetOrgChartIncorrectTargetNodeId(ResolvePastedTarget(branch.OrgChartIncorrectTargetNodeId, nodeIdMap));
        }
        else if (branch.IsTextAnswer)
        {
            branch.Editor_SetTextAnswerTargetNodeId(ResolvePastedTarget(branch.TextAnswerTargetNodeId, nodeIdMap));
        }
    }

    private static string ResolvePastedTarget(string sourceTargetNodeId, Dictionary<string, string> nodeIdMap)
    {
        if (string.IsNullOrWhiteSpace(sourceTargetNodeId))
            return string.Empty;

        return nodeIdMap.TryGetValue(sourceTargetNodeId, out string pastedTargetNodeId)
            ? pastedTargetNodeId
            : string.Empty;
    }

    private GraphViewChange OnGraphViewChanged(GraphViewChange change)
    {
        if (isPopulating || scenario == null)
            return change;

        if (!structureEditingEnabled)
        {
            change.elementsToRemove = null;
            change.edgesToCreate = null;
            change.movedElements = null;
            return change;
        }

        Undo.RecordObject(scenario, "Edit Chat Scenario Graph");

        // 삭제 먼저 처리 (엣지 끊기 → 참조 비우기, 노드 삭제)
        if (change.elementsToRemove != null)
        {
            foreach (GraphElement element in change.elementsToRemove)
            {
                if (element is Edge edge)
                    ClearEdgeTarget(edge);
            }

            foreach (GraphElement element in change.elementsToRemove)
            {
                if (element is ChatScenarioNodeView nodeView)
                {
                    nodeViewsById.Remove(nodeView.Beat.NodeId);
                    scenario.Editor_RemoveNode(nodeView.Beat);
                }
            }
        }

        // 생성된 엣지 반영
        if (change.edgesToCreate != null)
        {
            foreach (Edge edge in change.edgesToCreate)
                ApplyEdgeTarget(edge);
        }

        // 이동한 노드 위치 저장
        if (change.movedElements != null)
        {
            foreach (GraphElement element in change.movedElements)
            {
                if (element is ChatScenarioNodeView nodeView)
                    nodeView.Beat.Editor_SetEditorPosition(nodeView.GetPosition().position);
            }
        }

        EditorUtility.SetDirty(scenario);
        ScenarioChanged?.Invoke();
        return change;
    }

    private void ApplyEdgeTarget(Edge edge)
    {
        if (edge.output?.node is not ChatScenarioNodeView sourceView)
            return;

        if (edge.input?.node is not ChatScenarioNodeView targetView)
            return;

        string targetNodeId = targetView.Beat.NodeId;

        if (edge.output.userData is ChatBranchPortData data)
        {
            ApplyBranchTarget(sourceView.Beat, data, targetNodeId);
        }
        else if (edge.output == sourceView.DefaultOutputPort)
        {
            sourceView.Beat.Editor_SetDefaultNextNodeId(targetNodeId);
        }
    }

    private void ClearEdgeTarget(Edge edge)
    {
        if (edge.output?.node is not ChatScenarioNodeView sourceView)
            return;

        if (edge.output.userData is ChatBranchPortData data)
        {
            ApplyBranchTarget(sourceView.Beat, data, string.Empty);
        }
        else if (edge.output == sourceView.DefaultOutputPort)
        {
            sourceView.Beat.Editor_SetDefaultNextNodeId(string.Empty);
        }
    }

    private static string ResolveTargetNodeId(ChatBeat beat, ChatBranchPortData data)
    {
        if (data == null)
            return string.Empty;

        if (data.Choice != null)
            return data.IsFail ? data.Choice.FailTargetNodeId : data.Choice.TargetNodeId;

        ChatBranch branch = beat != null ? beat.Branch : null;

        if (branch == null)
            return string.Empty;

        switch (data.RouteKind)
        {
            case ChatBranchRouteKind.PictureMatch:
                if (data.RouteIndex >= 0 && data.RouteIndex < branch.PictureRoutes.Count && branch.PictureRoutes[data.RouteIndex] != null)
                    return branch.PictureRoutes[data.RouteIndex].TargetNodeId;

                return string.Empty;

            case ChatBranchRouteKind.PictureOther:
                return branch.PictureOtherTargetNodeId;

            case ChatBranchRouteKind.OrgChartCorrect:
                return branch.OrgChartCorrectTargetNodeId;

            case ChatBranchRouteKind.OrgChartIncorrect:
                return branch.OrgChartIncorrectTargetNodeId;

            case ChatBranchRouteKind.TextAnswerCorrect:
                return branch.TextAnswerTargetNodeId;

            default:
                return string.Empty;
        }
    }

    private static void ApplyBranchTarget(ChatBeat beat, ChatBranchPortData data, string targetNodeId)
    {
        if (beat == null || data == null)
            return;

        if (data.Choice != null)
        {
            if (data.IsFail)
                data.Choice.Editor_SetFailTargetNodeId(targetNodeId);
            else
                data.Choice.Editor_SetTargetNodeId(targetNodeId);
            return;
        }

        ChatBranch branch = beat.Editor_Branch;

        if (branch == null)
            return;

        switch (data.RouteKind)
        {
            case ChatBranchRouteKind.PictureMatch:
                if (data.RouteIndex >= 0 && data.RouteIndex < branch.Editor_PictureRoutes.Count && branch.Editor_PictureRoutes[data.RouteIndex] != null)
                    branch.Editor_PictureRoutes[data.RouteIndex].Editor_SetTargetNodeId(targetNodeId);
                break;

            case ChatBranchRouteKind.PictureOther:
                branch.Editor_SetPictureOtherTargetNodeId(targetNodeId);
                break;

            case ChatBranchRouteKind.OrgChartCorrect:
                branch.Editor_SetOrgChartCorrectTargetNodeId(targetNodeId);
                break;

            case ChatBranchRouteKind.OrgChartIncorrect:
                branch.Editor_SetOrgChartIncorrectTargetNodeId(targetNodeId);
                break;

            case ChatBranchRouteKind.TextAnswerCorrect:
                branch.Editor_SetTextAnswerTargetNodeId(targetNodeId);
                break;
        }
    }
}

public sealed class ChatScenarioClipboardNode
{
    public ChatScenarioClipboardNode(string sourceNodeId, ChatBeat template)
    {
        SourceNodeId = sourceNodeId;
        Template = template;
    }

    public string SourceNodeId { get; }
    public ChatBeat Template { get; }
}
#endif
