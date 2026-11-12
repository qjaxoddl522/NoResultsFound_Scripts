#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class StoryTriggerBoardWindow : EditorWindow
{
    [SerializeField] private StoryTriggerBoardProfileSO profile;

    private StoryTriggerBoardGraphView graphView;
    private IMGUIContainer inspectorContainer;
    private string selectedNodeId;

    [MenuItem("Window/Story/Trigger Board")]
    public static void Open()
    {
        StoryTriggerBoardWindow window = GetWindow<StoryTriggerBoardWindow>();
        window.titleContent = new GUIContent("스토리 트리거 보드");
        window.minSize = new Vector2(980f, 560f);
        window.BuildUI();
        window.Focus();
    }

    [OnOpenAsset]
    private static bool OnOpenAsset(int instanceId, int line)
    {
        if (EditorUtility.EntityIdToObject(instanceId) is StoryTriggerBoardProfileSO target)
        {
            StoryTriggerBoardWindow window = GetWindow<StoryTriggerBoardWindow>();
            window.titleContent = new GUIContent("스토리 트리거 보드");
            window.profile = target;
            window.BuildUI();
            window.Focus();
            return true;
        }

        return false;
    }

    private void OnEnable()
    {
        Undo.undoRedoPerformed -= HandleUndoRedo;
        Undo.undoRedoPerformed += HandleUndoRedo;
        BuildUI();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= HandleUndoRedo;
    }

    private void BuildUI()
    {
        rootVisualElement.Clear();

        Toolbar toolbar = new Toolbar();
        ObjectField profileField = new ObjectField("프로필")
        {
            objectType = typeof(StoryTriggerBoardProfileSO),
            value = profile,
            allowSceneObjects = false,
            style = { minWidth = 360f }
        };
        profileField.RegisterValueChangedCallback(evt =>
        {
            profile = evt.newValue as StoryTriggerBoardProfileSO;
            selectedNodeId = null;
            RefreshBoard();
            RepaintInspector();
        });
        toolbar.Add(profileField);
        toolbar.Add(new ToolbarButton(RefreshBoard) { text = "새로고침" });
        toolbar.Add(new ToolbarButton(MigrateLegacy) { text = "Legacy 마이그레이션" });
        toolbar.Add(new ToolbarButton(() => graphView?.FrameAll()) { text = "전체 보기" });
        toolbar.Add(new ToolbarButton(SaveAssets) { text = "저장" });
        rootVisualElement.Add(toolbar);

        VisualElement body = new VisualElement
        {
            style =
            {
                flexDirection = FlexDirection.Row,
                flexGrow = 1f
            }
        };
        rootVisualElement.Add(body);

        graphView = new StoryTriggerBoardGraphView
        {
            style = { flexGrow = 1f }
        };
        graphView.NodeSelected += HandleNodeSelected;
        graphView.BoardChanged += HandleBoardChanged;
        body.Add(graphView);

        inspectorContainer = new IMGUIContainer(DrawInspector)
        {
            style =
            {
                width = 390f,
                flexShrink = 0f,
                paddingLeft = 8f,
                paddingRight = 8f,
                paddingTop = 8f,
                borderLeftWidth = 1f,
                borderLeftColor = new Color(0f, 0f, 0f, 0.45f)
            }
        };
        body.Add(inspectorContainer);

        RefreshBoard();
    }

    private void RefreshBoard()
    {
        graphView?.Populate(profile);
        RepaintInspector();
    }

    private void RepaintInspector()
    {
        inspectorContainer?.MarkDirtyRepaint();
    }

    private void HandleNodeSelected(string nodeId)
    {
        selectedNodeId = nodeId;
        RepaintInspector();
    }

    private void HandleBoardChanged()
    {
        if (profile != null)
            EditorUtility.SetDirty(profile);

        RefreshBoard();
    }

    private void HandleUndoRedo()
    {
        if (profile != null && profile.FindNode(selectedNodeId) == null)
            selectedNodeId = null;

        RefreshBoard();
    }

    private void MigrateLegacy()
    {
        if (profile == null)
            return;

        Undo.RecordObject(profile, "Migrate Story Trigger Board");
        profile.Editor_MigrateLegacyIfNeeded();
        EditorUtility.SetDirty(profile);
        RefreshBoard();
    }

    private void SaveAssets()
    {
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private void DrawInspector()
    {
        if (profile == null)
        {
            EditorGUILayout.HelpBox("StoryTriggerBoardProfileSO를 선택하세요.", MessageType.Info);
            return;
        }

        SerializedObject serializedObject = new SerializedObject(profile);
        serializedObject.Update();

        StoryTriggerBoardNode selectedNode = profile.FindNode(selectedNodeId);
        if (selectedNode == null)
        {
            EditorGUILayout.LabelField("보드", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"노드: {profile.Nodes.Count}");
            EditorGUILayout.LabelField($"연결: {profile.Edges.Count}");
            EditorGUILayout.Space(6f);
            EditorGUILayout.HelpBox("노드를 선택하면 세부 정보를 편집할 수 있습니다.", MessageType.Info);
            DrawLegacyFields(serializedObject);
            serializedObject.ApplyModifiedProperties();
            return;
        }

        int nodeIndex = IndexOfNode(selectedNode.NodeId);
        if (nodeIndex < 0)
            return;

        SerializedProperty nodeProperty = serializedObject
            .FindProperty("nodes")
            .GetArrayElementAtIndex(nodeIndex);

        EditorGUI.BeginChangeCheck();
        EditorGUILayout.LabelField(GetNodeHeader(selectedNode), EditorStyles.boldLabel);
        DrawProperty(nodeProperty, "nodeId", "Node ID", disabled: true);
        DrawProperty(nodeProperty, "displayName", "표시 이름");
        DrawProperty(nodeProperty, "editorPosition", "위치");
        EditorGUILayout.Space(6f);

        switch (selectedNode.Kind)
        {
            case StoryTriggerBoardNodeKind.Trigger:
                EditorGUILayout.LabelField("트리거", EditorStyles.boldLabel);
                DrawProperty(nodeProperty, "eventId", "Event ID");
                DrawProperty(nodeProperty, "description", "설명");
                break;

            case StoryTriggerBoardNodeKind.Rule:
                EditorGUILayout.LabelField("룰", EditorStyles.boldLabel);
                DrawProperty(nodeProperty, "subjectFilter", "대상 필터");
                DrawProperty(nodeProperty, "priority", "우선순위");
                DrawProperty(nodeProperty, "repeatPolicy", "반복 규칙");
                DrawProperty(nodeProperty, "maxCount", "최대 실행 횟수");
                DrawProperty(nodeProperty, "cooldownSeconds", "쿨다운(초)");
                break;

            case StoryTriggerBoardNodeKind.Condition:
                EditorGUILayout.LabelField("조건", EditorStyles.boldLabel);
                DrawCondition(nodeProperty.FindPropertyRelative("condition"));
                break;

            case StoryTriggerBoardNodeKind.Action:
                EditorGUILayout.LabelField("액션", EditorStyles.boldLabel);
                DrawAction(nodeProperty.FindPropertyRelative("action"));
                break;
        }

        if (EditorGUI.EndChangeCheck())
        {
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(profile);
            RefreshBoard();
        }
        else
        {
            serializedObject.ApplyModifiedProperties();
        }

        EditorGUILayout.Space(10f);
        if (GUILayout.Button("노드 삭제"))
        {
            Undo.RecordObject(profile, "Delete Story Trigger Board Node");
            profile.Editor_RemoveNode(selectedNode.NodeId);
            selectedNodeId = null;
            EditorUtility.SetDirty(profile);
            RefreshBoard();
        }
    }

    private void DrawLegacyFields(SerializedObject serializedObject)
    {
        SerializedProperty triggers = serializedObject.FindProperty("triggers");
        SerializedProperty graphs = serializedObject.FindProperty("graphs");
        SerializedProperty defaultGraph = serializedObject.FindProperty("defaultGraph");
        if (triggers == null || graphs == null)
            return;

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Legacy", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(triggers, true);
        EditorGUILayout.PropertyField(graphs, true);
        EditorGUILayout.PropertyField(defaultGraph);
    }

    private static void DrawCondition(SerializedProperty condition)
    {
        if (condition == null)
            return;

        SerializedProperty kind = condition.FindPropertyRelative("kind");
        EditorGUILayout.PropertyField(kind, new GUIContent("종류"));

        switch ((StoryConditionKind)kind.enumValueIndex)
        {
            case StoryConditionKind.Flag:
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("flag"), new GUIContent("플래그"));
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("expectedValue"), new GUIContent("기대 값"));
                break;

            case StoryConditionKind.SubjectEquals:
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("subjectKey"), new GUIContent("대상 키"));
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("expectedValue"), new GUIContent("기대 값"));
                break;
        }
    }

    private static void DrawAction(SerializedProperty action)
    {
        if (action == null)
            return;

        SerializedProperty kind = action.FindPropertyRelative("kind");
        EditorGUILayout.PropertyField(kind, new GUIContent("종류"));
        EditorGUILayout.PropertyField(action.FindPropertyRelative("delayBefore"), new GUIContent("실행 전 대기"));

        StoryActionKind actionKind = (StoryActionKind)kind.enumValueIndex;
        switch (actionKind)
        {
            case StoryActionKind.ShowMonologue:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("monologueText"), new GUIContent("혼잣말 문장"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("monologueVisibleSeconds"), new GUIContent("표시 시간"));
                break;
            case StoryActionKind.SpawnPackage:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("package"), new GUIContent("택배"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("spawnPointId"), new GUIContent("스폰 위치 ID"));
                break;
            case StoryActionKind.SetFlag:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("flag"), new GUIContent("플래그"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("flagValue"), new GUIContent("플래그 값"));
                break;
            case StoryActionKind.RaiseStoryEvent:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("storyEventId"), new GUIContent("스토리 이벤트 ID"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("storyEvent"), new GUIContent("Legacy 이벤트"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("subjectKey"), new GUIContent("대상 키"));
                break;
            case StoryActionKind.ShowAlert:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("alertIcon"), new GUIContent("알림 아이콘"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("alertText"), new GUIContent("알림 문구"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("alertVisibleSeconds"), new GUIContent("알림 표시 시간"));
                break;
            case StoryActionKind.Delay:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("delaySeconds"), new GUIContent("대기 시간"));
                break;
            case StoryActionKind.StartChatScenario:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("chatScenario"), new GUIContent("채팅 시나리오"));
                break;
            case StoryActionKind.StartDelivery:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("deliveryItem"), new GUIContent("배송 아이템"));
                break;
            case StoryActionKind.StartVisitor:
                EditorGUILayout.PropertyField(action.FindPropertyRelative("visitorVisit"), new GUIContent("Visitor Visit"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("visitorCodename"), new GUIContent("방문자 코드네임"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("visitorDialogueSequence"), new GUIContent("방문자 대사"));
                break;
            case StoryActionKind.UnlockBoardReorganization:
                EditorGUILayout.HelpBox(
                    $"{StoryTriggerBoardText.GetReportAdvanceHotkeyName()} 디버그 입력과 같은 동작으로 개인 보드 정리 가능 상태를 해제합니다.",
                    MessageType.Info);
                break;
            case StoryActionKind.TriggerEnding:
                StoryEndingActionDropdown.Draw(
                    action.FindPropertyRelative("endingSignalId"),
                    action.FindPropertyRelative("endingLogMessage"));
                break;
        }
    }

    private static void DrawProperty(
        SerializedProperty owner,
        string propertyName,
        string label,
        bool disabled = false)
    {
        SerializedProperty property = owner.FindPropertyRelative(propertyName);
        if (property == null)
            return;

        using (new EditorGUI.DisabledScope(disabled))
            EditorGUILayout.PropertyField(property, new GUIContent(label), true);
    }

    private int IndexOfNode(string nodeId)
    {
        IReadOnlyList<StoryTriggerBoardNode> nodes = profile.Nodes;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] != null && string.Equals(nodes[i].NodeId, nodeId, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private static string GetNodeHeader(StoryTriggerBoardNode node)
    {
        return node != null ? $"{node.Kind}: {node.DisplayName}" : "노드";
    }
}

internal sealed class StoryTriggerBoardGraphView : GraphView
{
    private const float PasteOffset = 34f;

    private static readonly List<StoryTriggerBoardClipboardNode> clipboardNodes =
        new List<StoryTriggerBoardClipboardNode>();

    private static readonly List<StoryTriggerBoardClipboardEdge> clipboardEdges =
        new List<StoryTriggerBoardClipboardEdge>();

    private readonly Dictionary<string, StoryTriggerBoardNodeView> nodesById =
        new Dictionary<string, StoryTriggerBoardNodeView>(StringComparer.Ordinal);

    private StoryTriggerBoardProfileSO profile;
    private bool isPopulating;
    private int pasteCount;

    public event Action<string> NodeSelected;
    public event Action BoardChanged;

    public StoryTriggerBoardGraphView()
    {
        focusable = true;
        Insert(0, new GridBackground());
        this.AddManipulator(new ContentZoomer());
        this.AddManipulator(new ContentDragger());
        this.AddManipulator(new SelectionDragger());
        this.AddManipulator(new RectangleSelector());
        graphViewChanged = OnGraphViewChanged;
        RegisterCallback<MouseDownEvent>(_ => Focus());
        RegisterCallback<KeyDownEvent>(HandleKeyDown);
        RegisterCallback<ValidateCommandEvent>(HandleValidateCommand);
        RegisterCallback<ExecuteCommandEvent>(HandleExecuteCommand);
    }

    public void Populate(StoryTriggerBoardProfileSO target)
    {
        profile = target;
        isPopulating = true;
        DeleteElements(graphElements.ToList());
        isPopulating = false;
        nodesById.Clear();

        if (profile == null)
            return;

        IReadOnlyList<StoryTriggerBoardNode> nodes = profile.Nodes;
        for (int i = 0; i < nodes.Count; i++)
            AddNode(nodes[i]);

        IReadOnlyList<StoryTriggerBoardEdge> edges = profile.Edges;
        for (int i = 0; i < edges.Count; i++)
            AddEdge(edges[i]);
    }

    public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
    {
        base.BuildContextualMenu(evt);
        Vector2 position = contentViewContainer.WorldToLocal(evt.mousePosition);
        evt.menu.AppendSeparator();
        evt.menu.AppendAction("생성/트리거", _ => CreateNode(StoryTriggerBoardNodeKind.Trigger, position));
        evt.menu.AppendAction("생성/룰", _ => CreateNode(StoryTriggerBoardNodeKind.Rule, position));
        evt.menu.AppendAction("생성/조건", _ => CreateNode(StoryTriggerBoardNodeKind.Condition, position));
        evt.menu.AppendAction("생성/액션", _ => CreateNode(StoryTriggerBoardNodeKind.Action, position));
    }

    public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
    {
        List<Port> compatiblePorts = new List<Port>();
        if (!TryGetPortRef(startPort, out StoryTriggerBoardPortRef startRef))
            return compatiblePorts;

        foreach (Port candidate in ports.ToList())
        {
            if (candidate == startPort || candidate.direction == startPort.direction)
                continue;

            if (!TryGetPortRef(candidate, out StoryTriggerBoardPortRef candidateRef))
                continue;

            if (TryResolveEdge(startRef, candidateRef, out _))
                compatiblePorts.Add(candidate);
        }

        return compatiblePorts;
    }

    private void CreateNode(StoryTriggerBoardNodeKind kind, Vector2 position)
    {
        if (profile == null)
            return;

        Undo.RecordObject(profile, "Create Story Trigger Board Node");
        StoryTriggerBoardNode node = profile.Editor_AddNode(kind, position);
        EditorUtility.SetDirty(profile);
        Populate(profile);
        NodeSelected?.Invoke(node.NodeId);
        BoardChanged?.Invoke();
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

    private void CopySelectionToClipboard()
    {
        List<StoryTriggerBoardNodeView> selectedNodes = selection
            .OfType<StoryTriggerBoardNodeView>()
            .Where(node => node.Node != null)
            .GroupBy(node => node.Node.NodeId, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToList();

        if (selectedNodes.Count == 0)
            return;

        Vector2 minPosition = selectedNodes[0].Node.EditorPosition;
        for (int i = 1; i < selectedNodes.Count; i++)
            minPosition = Vector2.Min(minPosition, selectedNodes[i].Node.EditorPosition);

        HashSet<string> selectedIds = new HashSet<string>(StringComparer.Ordinal);
        clipboardNodes.Clear();
        clipboardEdges.Clear();

        for (int i = 0; i < selectedNodes.Count; i++)
        {
            StoryTriggerBoardNode node = selectedNodes[i].Node;
            selectedIds.Add(node.NodeId);
            clipboardNodes.Add(new StoryTriggerBoardClipboardNode(
                node.NodeId,
                node.Editor_CloneForClipboard(node.EditorPosition - minPosition)));
        }

        IReadOnlyList<StoryTriggerBoardEdge> edges = profile != null ? profile.Edges : Array.Empty<StoryTriggerBoardEdge>();
        for (int i = 0; i < edges.Count; i++)
        {
            StoryTriggerBoardEdge edge = edges[i];
            if (edge == null
                || !selectedIds.Contains(edge.FromNodeId)
                || !selectedIds.Contains(edge.ToNodeId))
            {
                continue;
            }

            clipboardEdges.Add(new StoryTriggerBoardClipboardEdge(edge.FromNodeId, edge.ToNodeId, edge.Kind));
        }

        pasteCount = 0;
    }

    private void PasteClipboard()
    {
        if (profile == null || clipboardNodes.Count == 0)
            return;

        Undo.RecordObject(profile, "Paste Story Trigger Board Nodes");

        pasteCount++;
        Vector2 origin = GetPasteOrigin() + Vector2.one * PasteOffset * Mathf.Max(0, pasteCount - 1);
        Dictionary<string, string> nodeIdMap = new Dictionary<string, string>(StringComparer.Ordinal);
        List<string> pastedNodeIds = new List<string>();

        for (int i = 0; i < clipboardNodes.Count; i++)
        {
            StoryTriggerBoardClipboardNode clipboardNode = clipboardNodes[i];
            StoryTriggerBoardNode pastedNode =
                clipboardNode.Template.Editor_CloneWithNewId(origin + clipboardNode.Template.EditorPosition);
            profile.Editor_Nodes.Add(pastedNode);
            nodeIdMap[clipboardNode.SourceNodeId] = pastedNode.NodeId;
            pastedNodeIds.Add(pastedNode.NodeId);
        }

        for (int i = 0; i < clipboardEdges.Count; i++)
        {
            StoryTriggerBoardClipboardEdge clipboardEdge = clipboardEdges[i];
            if (nodeIdMap.TryGetValue(clipboardEdge.FromNodeId, out string fromNodeId)
                && nodeIdMap.TryGetValue(clipboardEdge.ToNodeId, out string toNodeId))
            {
                profile.Editor_AddEdge(fromNodeId, toNodeId, clipboardEdge.Kind);
            }
        }

        EditorUtility.SetDirty(profile);
        Populate(profile);
        SelectNodes(pastedNodeIds);
    }

    private Vector2 GetPasteOrigin()
    {
        return contentViewContainer.WorldToLocal(worldBound.center);
    }

    private void SelectNodes(IReadOnlyList<string> nodeIds)
    {
        ClearSelection();
        string lastSelectedNodeId = null;

        for (int i = 0; i < nodeIds.Count; i++)
        {
            if (!nodesById.TryGetValue(nodeIds[i], out StoryTriggerBoardNodeView nodeView))
                continue;

            AddToSelection(nodeView);
            lastSelectedNodeId = nodeIds[i];
        }

        NodeSelected?.Invoke(lastSelectedNodeId);
    }

    private void AddNode(StoryTriggerBoardNode node)
    {
        if (node == null || string.IsNullOrWhiteSpace(node.NodeId))
            return;

        StoryTriggerBoardNodeView nodeView = new StoryTriggerBoardNodeView(node);
        nodeView.NodeSelected += NodeSelected;
        nodeView.SetPosition(new Rect(node.EditorPosition, new Vector2(280f, 120f)));
        AddElement(nodeView);
        nodesById[node.NodeId] = nodeView;
    }

    private void AddEdge(StoryTriggerBoardEdge edge)
    {
        if (edge == null
            || !nodesById.TryGetValue(edge.FromNodeId, out StoryTriggerBoardNodeView from)
            || !nodesById.TryGetValue(edge.ToNodeId, out StoryTriggerBoardNodeView to))
        {
            return;
        }

        Port output = from.GetOutputPort(edge.Kind);
        Port input = to.GetInputPort(edge.Kind);
        if (output == null || input == null)
            return;

        Edge viewEdge = output.ConnectTo(input);
        viewEdge.capabilities |= Capabilities.Deletable | Capabilities.Selectable;
        viewEdge.userData = edge;
        AddElement(viewEdge);
    }

    private GraphViewChange OnGraphViewChanged(GraphViewChange change)
    {
        if (isPopulating || profile == null)
            return change;

        bool changed = false;
        if (change.edgesToCreate != null)
        {
            foreach (Edge edge in change.edgesToCreate)
                changed |= TryCreateEdge(edge);

            change.edgesToCreate.Clear();
        }

        if (change.elementsToRemove != null)
        {
            foreach (GraphElement element in change.elementsToRemove.ToList())
            {
                if (element is Edge edge)
                    changed |= TryRemoveEdge(edge);
                else if (element is StoryTriggerBoardNodeView node)
                    changed |= TryRemoveNode(node);
            }
        }

        if (change.movedElements != null)
        {
            Undo.RecordObject(profile, "Move Story Trigger Board Node");
            foreach (GraphElement element in change.movedElements)
            {
                if (element is StoryTriggerBoardNodeView nodeView)
                    nodeView.Node.EditorPosition = nodeView.GetPosition().position;
            }

            EditorUtility.SetDirty(profile);
        }

        if (changed)
            BoardChanged?.Invoke();

        return change;
    }

    private bool TryCreateEdge(Edge edge)
    {
        if (!TryGetPortRef(edge.output, out StoryTriggerBoardPortRef output)
            || !TryGetPortRef(edge.input, out StoryTriggerBoardPortRef input)
            || !TryResolveEdge(output, input, out StoryTriggerBoardEdgeKind kind))
        {
            return false;
        }

        Undo.RecordObject(profile, "Connect Story Trigger Board Nodes");
        bool changed = profile.Editor_AddEdge(output.NodeId, input.NodeId, kind);
        if (changed)
            EditorUtility.SetDirty(profile);

        return changed;
    }

    private bool TryRemoveEdge(Edge edge)
    {
        if (edge == null || edge.userData is not StoryTriggerBoardEdge boardEdge)
            return false;

        Undo.RecordObject(profile, "Disconnect Story Trigger Board Nodes");
        bool changed = profile.Editor_RemoveEdge(boardEdge.FromNodeId, boardEdge.ToNodeId, boardEdge.Kind);
        if (changed)
            EditorUtility.SetDirty(profile);

        return changed;
    }

    private bool TryRemoveNode(StoryTriggerBoardNodeView node)
    {
        if (node == null || node.Node == null)
            return false;

        Undo.RecordObject(profile, "Delete Story Trigger Board Node");
        profile.Editor_RemoveNode(node.Node.NodeId);
        EditorUtility.SetDirty(profile);
        NodeSelected?.Invoke(null);
        return true;
    }

    private bool TryResolveEdge(
        StoryTriggerBoardPortRef first,
        StoryTriggerBoardPortRef second,
        out StoryTriggerBoardEdgeKind kind)
    {
        StoryTriggerBoardPortRef output = first.Direction == Direction.Output ? first : second;
        StoryTriggerBoardPortRef input = first.Direction == Direction.Input ? first : second;
        kind = default;

        if (output.Direction != Direction.Output || input.Direction != Direction.Input)
            return false;

        StoryTriggerBoardNode from = profile != null ? profile.FindNode(output.NodeId) : null;
        StoryTriggerBoardNode to = profile != null ? profile.FindNode(input.NodeId) : null;

        switch (output.Kind)
        {
            case StoryTriggerBoardPortKind.TriggerOut when input.Kind == StoryTriggerBoardPortKind.RuleIn:
                kind = StoryTriggerBoardEdgeKind.TriggerToRule;
                break;
            case StoryTriggerBoardPortKind.RuleConditionOut when input.Kind == StoryTriggerBoardPortKind.ConditionIn:
                kind = StoryTriggerBoardEdgeKind.RuleToCondition;
                break;
            case StoryTriggerBoardPortKind.RuleActionOut when input.Kind == StoryTriggerBoardPortKind.ActionIn:
                kind = StoryTriggerBoardEdgeKind.RuleToAction;
                break;
            case StoryTriggerBoardPortKind.ActionOut when input.Kind == StoryTriggerBoardPortKind.ActionIn:
                kind = StoryTriggerBoardEdgeKind.ActionToAction;
                break;
            default:
                return false;
        }

        return StoryTriggerBoardRules.IsConnectionAllowed(from, to, kind);
    }

    private static bool TryGetPortRef(Port port, out StoryTriggerBoardPortRef portRef)
    {
        if (port != null && port.userData is StoryTriggerBoardPortRef found)
        {
            portRef = found;
            return true;
        }

        portRef = default;
        return false;
    }
}

internal sealed class StoryTriggerBoardNodeView : Node
{
    private readonly Dictionary<StoryTriggerBoardPortKind, Port> portsByKind =
        new Dictionary<StoryTriggerBoardPortKind, Port>();

    public StoryTriggerBoardNodeView(StoryTriggerBoardNode node)
    {
        Node = node;
        title = node.DisplayName;
        viewDataKey = node.NodeId;
        style.width = 280f;
        ApplyNodeKindStyle(node.Kind);

        Label subtitle = new Label(BuildSubtitle(node))
        {
            style =
            {
                whiteSpace = WhiteSpace.Normal,
                unityFontStyleAndWeight = FontStyle.Italic
            }
        };
        extensionContainer.Add(subtitle);

        BuildPorts(node);
        RefreshExpandedState();
        RefreshPorts();
    }

    public StoryTriggerBoardNode Node { get; }
    public event Action<string> NodeSelected;

    private void ApplyNodeKindStyle(StoryTriggerBoardNodeKind kind)
    {
        Color accent = GetAccentColor(kind);
        Color background = new Color(accent.r * 0.18f, accent.g * 0.18f, accent.b * 0.18f, 0.96f);
        Color titleBackground = new Color(accent.r * 0.52f, accent.g * 0.52f, accent.b * 0.52f, 1f);

        style.backgroundColor = background;
        style.borderTopColor = accent;
        style.borderBottomColor = accent;
        style.borderLeftColor = accent;
        style.borderRightColor = accent;
        style.borderTopWidth = 2f;
        style.borderBottomWidth = 2f;
        style.borderLeftWidth = 4f;
        style.borderRightWidth = 2f;
        titleContainer.style.backgroundColor = titleBackground;
    }

    private static Color GetAccentColor(StoryTriggerBoardNodeKind kind)
    {
        switch (kind)
        {
            case StoryTriggerBoardNodeKind.Trigger:
                return new Color(0.23f, 0.64f, 1f, 1f);
            case StoryTriggerBoardNodeKind.Rule:
                return new Color(1f, 0.76f, 0.28f, 1f);
            case StoryTriggerBoardNodeKind.Action:
                return new Color(0.35f, 0.82f, 0.48f, 1f);
            case StoryTriggerBoardNodeKind.Condition:
                return new Color(0.72f, 0.54f, 1f, 1f);
            default:
                return new Color(0.64f, 0.64f, 0.64f, 1f);
        }
    }

    public override void OnSelected()
    {
        base.OnSelected();
        NodeSelected?.Invoke(Node.NodeId);
    }

    public Port GetOutputPort(StoryTriggerBoardEdgeKind edgeKind)
    {
        return edgeKind switch
        {
            StoryTriggerBoardEdgeKind.TriggerToRule => GetPort(StoryTriggerBoardPortKind.TriggerOut),
            StoryTriggerBoardEdgeKind.RuleToCondition => GetPort(StoryTriggerBoardPortKind.RuleConditionOut),
            StoryTriggerBoardEdgeKind.RuleToAction => GetPort(StoryTriggerBoardPortKind.RuleActionOut),
            StoryTriggerBoardEdgeKind.ActionToAction => GetPort(StoryTriggerBoardPortKind.ActionOut),
            _ => null
        };
    }

    public Port GetInputPort(StoryTriggerBoardEdgeKind edgeKind)
    {
        return edgeKind switch
        {
            StoryTriggerBoardEdgeKind.TriggerToRule => GetPort(StoryTriggerBoardPortKind.RuleIn),
            StoryTriggerBoardEdgeKind.RuleToCondition => GetPort(StoryTriggerBoardPortKind.ConditionIn),
            StoryTriggerBoardEdgeKind.RuleToAction => GetPort(StoryTriggerBoardPortKind.ActionIn),
            StoryTriggerBoardEdgeKind.ActionToAction => GetPort(StoryTriggerBoardPortKind.ActionIn),
            _ => null
        };
    }

    private void BuildPorts(StoryTriggerBoardNode node)
    {
        switch (node.Kind)
        {
            case StoryTriggerBoardNodeKind.Trigger:
                AddPort(Direction.Output, "발생", StoryTriggerBoardPortKind.TriggerOut);
                break;
            case StoryTriggerBoardNodeKind.Rule:
                AddPort(Direction.Input, "트리거", StoryTriggerBoardPortKind.RuleIn);
                AddPort(Direction.Output, "조건", StoryTriggerBoardPortKind.RuleConditionOut);
                AddPort(Direction.Output, "액션", StoryTriggerBoardPortKind.RuleActionOut);
                break;
            case StoryTriggerBoardNodeKind.Condition:
                AddPort(Direction.Input, "조건", StoryTriggerBoardPortKind.ConditionIn);
                break;
            case StoryTriggerBoardNodeKind.Action:
                AddPort(Direction.Input, "입력", StoryTriggerBoardPortKind.ActionIn);
                AddPort(Direction.Output, "다음", StoryTriggerBoardPortKind.ActionOut);
                break;
        }
    }

    private void AddPort(Direction direction, string name, StoryTriggerBoardPortKind kind)
    {
        Port port = InstantiatePort(Orientation.Horizontal, direction, Port.Capacity.Multi, typeof(bool));
        port.portName = name;
        port.userData = new StoryTriggerBoardPortRef(Node.NodeId, kind, direction);
        portsByKind[kind] = port;

        if (direction == Direction.Input)
            inputContainer.Add(port);
        else
            outputContainer.Add(port);
    }

    private Port GetPort(StoryTriggerBoardPortKind kind)
    {
        return portsByKind.TryGetValue(kind, out Port port) ? port : null;
    }

    private static string BuildSubtitle(StoryTriggerBoardNode node)
    {
        switch (node.Kind)
        {
            case StoryTriggerBoardNodeKind.Trigger:
                return string.IsNullOrWhiteSpace(node.EventId) ? "(event id 없음)" : node.EventId;
            case StoryTriggerBoardNodeKind.Rule:
                return $"반복: {node.RepeatPolicy} | 우선순위 {node.Priority}";
            case StoryTriggerBoardNodeKind.Condition:
                return StoryTriggerBoardText.BuildConditionSubtitle(node.Condition);
            case StoryTriggerBoardNodeKind.Action:
                return StoryTriggerBoardText.BuildActionSubtitle(node.Action);
            default:
                return string.Empty;
        }
    }
}

internal readonly struct StoryTriggerBoardPortRef
{
    public StoryTriggerBoardPortRef(string nodeId, StoryTriggerBoardPortKind kind, Direction direction)
    {
        NodeId = nodeId;
        Kind = kind;
        Direction = direction;
    }

    public string NodeId { get; }
    public StoryTriggerBoardPortKind Kind { get; }
    public Direction Direction { get; }
}

internal enum StoryTriggerBoardPortKind
{
    TriggerOut,
    RuleIn,
    RuleConditionOut,
    RuleActionOut,
    ConditionIn,
    ActionIn,
    ActionOut
}

internal sealed class StoryTriggerBoardClipboardNode
{
    public StoryTriggerBoardClipboardNode(string sourceNodeId, StoryTriggerBoardNode template)
    {
        SourceNodeId = sourceNodeId;
        Template = template;
    }

    public string SourceNodeId { get; }
    public StoryTriggerBoardNode Template { get; }
}

internal readonly struct StoryTriggerBoardClipboardEdge
{
    public StoryTriggerBoardClipboardEdge(
        string fromNodeId,
        string toNodeId,
        StoryTriggerBoardEdgeKind kind)
    {
        FromNodeId = fromNodeId;
        ToNodeId = toNodeId;
        Kind = kind;
    }

    public string FromNodeId { get; }
    public string ToNodeId { get; }
    public StoryTriggerBoardEdgeKind Kind { get; }
}

internal static class StoryTriggerBoardText
{
    public static string BuildConditionSubtitle(StoryCondition condition)
    {
        if (condition == null)
            return "조건 데이터 없음";

        switch (condition.Kind)
        {
            case StoryConditionKind.Flag:
                return $"{(condition.Flag != null ? condition.Flag.DisplayName : "(플래그 없음)")} == {condition.ExpectedValue}";
            case StoryConditionKind.SubjectEquals:
                return $"대상 == {condition.SubjectKey}";
            default:
                return "조건";
        }
    }

    public static string BuildActionSubtitle(StoryAction action)
    {
        if (action == null)
            return "액션 데이터 없음";

        switch (action.Kind)
        {
            case StoryActionKind.ShowMonologue:
                return BuildTextPreview(action.MonologueText, "(혼잣말 없음)");
            case StoryActionKind.SpawnPackage:
                return action.Package != null ? $"{action.Package.DisplayName} -> {action.SpawnPointId}" : "(택배 없음)";
            case StoryActionKind.SetFlag:
                return action.Flag != null ? $"{action.Flag.DisplayName} = {action.FlagValue}" : "(플래그 없음)";
            case StoryActionKind.RaiseStoryEvent:
                return !string.IsNullOrWhiteSpace(action.StoryEventId) ? $"발생: {action.StoryEventId}" : "(스토리 이벤트 없음)";
            case StoryActionKind.ShowAlert:
                return string.IsNullOrWhiteSpace(action.AlertText) ? "(알림 문구 없음)" : action.AlertText;
            case StoryActionKind.Delay:
                return $"{action.DelaySeconds:0.##}초 대기";
            case StoryActionKind.StartChatScenario:
                return action.ChatScenario != null ? $"시작: {action.ChatScenario.name}" : "(채팅 시나리오 없음)";
            case StoryActionKind.StartDelivery:
                return action.DeliveryItem != null ? $"배송: {action.DeliveryItem.DisplayName}" : "(배송 대상 없음)";
            case StoryActionKind.StartVisitor:
                if (action.VisitorVisit != null)
                    return $"방문: {action.VisitorVisit.DisplayName}";

                return !string.IsNullOrWhiteSpace(action.VisitorCodename)
                    ? $"방문: {action.VisitorCodename}"
                    : "(방문자 없음)";
            case StoryActionKind.UnlockBoardReorganization:
                return $"{GetReportAdvanceHotkeyName()}: 보드 정리 잠금 해제";
            case StoryActionKind.TriggerEnding:
                if (string.Equals(
                        action.EndingSignalId,
                        StoryEndingActionIds.DebugLog,
                        StringComparison.Ordinal))
                {
                    return BuildTextPreview(
                        action.EndingLogMessage,
                        "테스트 로그 출력");
                }

                return StoryEndingActionDropdown.GetDisplayName(action.EndingSignalId);
            default:
                return string.Empty;
        }
    }

    private static string BuildTextPreview(string text, string fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
            return fallback;

        string preview = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return preview.Length <= 42 ? preview : preview.Substring(0, 42) + "...";
    }

    public static string GetReportAdvanceHotkeyName()
    {
        DebugHotkeySettings hotkeySettings =
            Resources.Load<DebugHotkeySettings>(DebugHotkeySettings.ResourceName);
        if (hotkeySettings == null)
            return "미설정";

        KeyCode key = hotkeySettings.ReportAdvanceKey;
        return key == KeyCode.None ? "미지정 키" : key.ToString();
    }
}

internal static class StoryEndingActionDropdown
{
    private readonly struct EndingOption
    {
        public EndingOption(string actionId, string displayName)
        {
            ActionId = actionId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
        }

        public string ActionId { get; }
        public string DisplayName { get; }
    }

    private static readonly EndingOption[] Options =
    {
        new EndingOption(
            StoryEndingActionIds.EndingTestScene,
            "EndingTest 씬 이동"),
        new EndingOption(
            StoryEndingActionIds.EndingChoiceScene,
            "EndingChoiceScene 씬 이동"),
        new EndingOption(
            StoryEndingActionIds.DebugLog,
            "테스트 로그 출력")
    };

    public static void Draw(
        SerializedProperty signalProperty,
        SerializedProperty logMessageProperty)
    {
        if (signalProperty == null)
            return;

        string currentSignal = signalProperty.stringValue?.Trim() ?? string.Empty;
        int selectedIndex = FindActionIndex(currentSignal);
        bool hasUnknownSignal = selectedIndex < 0 && !string.IsNullOrEmpty(currentSignal);
        string[] labels = new string[Options.Length + 1 + (hasUnknownSignal ? 1 : 0)];
        labels[0] = "<엔딩 선택>";
        for (int i = 0; i < Options.Length; i++)
            labels[i + 1] = Options[i].DisplayName;
        if (hasUnknownSignal)
            labels[labels.Length - 1] = GetDisplayName(currentSignal);

        int popupIndex = selectedIndex >= 0
            ? selectedIndex + 1
            : (hasUnknownSignal ? labels.Length - 1 : 0);
        EditorGUI.BeginChangeCheck();
        int nextIndex = EditorGUILayout.Popup("엔딩", popupIndex, labels);
        if (EditorGUI.EndChangeCheck() && nextIndex != popupIndex)
        {
            if (nextIndex == 0)
                signalProperty.stringValue = string.Empty;
            else if (nextIndex > 0 && nextIndex <= Options.Length)
                signalProperty.stringValue = Options[nextIndex - 1].ActionId;
        }

        if (logMessageProperty != null
            && string.Equals(
                signalProperty.stringValue,
                StoryEndingActionIds.DebugLog,
                StringComparison.Ordinal))
        {
            EditorGUILayout.PropertyField(
                logMessageProperty,
                new GUIContent("로그 내용"));
        }
    }

    public static string GetDisplayName(string actionId)
    {
        string normalizedId = actionId?.Trim() ?? string.Empty;
        int index = FindActionIndex(normalizedId);
        if (index >= 0)
            return Options[index].DisplayName;

        return string.IsNullOrEmpty(normalizedId)
            ? "(엔딩 선택 없음)"
            : $"미등록 엔딩: {normalizedId}";
    }

    private static int FindActionIndex(string actionId)
    {
        for (int i = 0; i < Options.Length; i++)
        {
            if (string.Equals(
                    Options[i].ActionId,
                    actionId,
                    StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
#endif
