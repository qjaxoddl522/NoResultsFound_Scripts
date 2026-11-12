using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

[CustomEditor(typeof(OSFolderSO))]
public class OSFolderSOEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUI.BeginChangeCheck();
        OSFolderSOFileStructureWindow.DrawSerializedProperties(
            serializedObject,
            excludeChildren: false,
            excludeFolderIconProperties: true);
        bool changed = EditorGUI.EndChangeCheck();
        serializedObject.ApplyModifiedProperties();

        OSFolderSO folder = target as OSFolderSO;
        if (folder == null)
            return;

        if (changed)
            OSFolderSOFileStructureWindow.NotifyFileNodeChanged(folder);

        EditorGUILayout.Space(8f);
        if (GUILayout.Button("Open File Structure Graph"))
            OSFolderSOFileStructureWindow.Open(folder);
    }
}

[CustomEditor(typeof(OSFileNodeSO), true)]
public class OSFileNodeSOEditor : Editor
{
    public override void OnInspectorGUI()
    {
        bool changed = DrawDefaultInspector();

        if (target is OSFolderSO)
            return;

        OSFileNodeSO node = target as OSFileNodeSO;
        if (node == null)
            return;

        if (changed)
            OSFolderSOFileStructureWindow.NotifyFileNodeChanged(node);

        EditorGUILayout.Space(8f);
        if (GUILayout.Button("Open File Structure Graph"))
            OSFolderSOFileStructureWindow.Open(node);
    }
}

public class OSFolderSOFileStructureWindow : EditorWindow
{
    private const float InspectorWidth = 340f;
    private const string ChildrenPropertyName = "children";

    [SerializeField] private OSFolderSO rootFolder;
    [SerializeField] private OSFileNodeSO focusNode;

    private OSFolderSOFileStructureGraphView graphView;
    private ScrollView inspectorPanel;
    private OSFileNodeSO selectedNode;
    private OSFolderSO selectedParentFolder;
    private int selectedChildIndex = -1;
    private SerializedObject selectedSerializedObject;
    private ReorderableList selectedFolderChildrenList;
    private bool refreshQueued;

    public static void NotifyFileNodeChanged(OSFileNodeSO node)
    {
        OSFolderSOFileStructureWindow[] windows = Resources.FindObjectsOfTypeAll<OSFolderSOFileStructureWindow>();
        for (int i = 0; i < windows.Length; i++)
        {
            if (windows[i] != null)
                windows[i].HandleExternalFileNodeChanged(node);
        }
    }

    public static void Open(OSFileNodeSO node)
    {
        OSFolderSOFileStructureWindow window = GetWindow<OSFolderSOFileStructureWindow>();
        window.titleContent = new GUIContent("OS File Structure");
        window.minSize = new Vector2(780f, 420f);
        window.focusNode = node;
        window.rootFolder = ResolveRootFolder(node);
        window.BuildUI();
        window.Focus();
    }

    [MenuItem("Window/OS File Structure Graph")]
    private static void OpenFromMenu()
    {
        Open(Selection.activeObject as OSFileNodeSO);
    }

    private void OnEnable()
    {
        Undo.undoRedoPerformed -= HandleUndoRedo;
        Undo.undoRedoPerformed += HandleUndoRedo;
        EditorApplication.projectChanged -= HandleProjectChanged;
        EditorApplication.projectChanged += HandleProjectChanged;
        BuildUI();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= HandleUndoRedo;
        EditorApplication.projectChanged -= HandleProjectChanged;
        EditorApplication.delayCall -= RefreshGraphFromDelayCall;
        refreshQueued = false;
    }

    private void BuildUI()
    {
        rootVisualElement.Clear();

        var toolbar = new IMGUIContainer(DrawToolbar)
        {
            style =
            {
                height = 28f,
                paddingLeft = 4f,
                paddingRight = 4f,
                flexShrink = 0f
            }
        };
        rootVisualElement.Add(toolbar);

        var body = new VisualElement
        {
            style =
            {
                flexDirection = FlexDirection.Row,
                flexGrow = 1f
            }
        };
        rootVisualElement.Add(body);

        graphView = new OSFolderSOFileStructureGraphView
        {
            style = { flexGrow = 1f }
        };
        graphView.NodeSelected += ShowNodeInspector;
        body.Add(graphView);

        inspectorPanel = new ScrollView
        {
            style =
            {
                width = InspectorWidth,
                flexShrink = 0f,
                borderLeftWidth = 1f,
                borderLeftColor = EditorGUIUtility.isProSkin
                    ? new Color(0f, 0f, 0f, 0.45f)
                    : new Color(0f, 0f, 0f, 0.2f),
                paddingLeft = 8f,
                paddingRight = 8f,
                paddingTop = 8f
            }
        };
        body.Add(inspectorPanel);

        RefreshGraph(focusNode != null ? focusNode : rootFolder, forceAutoLayout: false, frameAfterPopulate: true);
    }

    private void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            rootFolder = EditorGUILayout.ObjectField(
                "Root Folder",
                rootFolder,
                typeof(OSFolderSO),
                false,
                GUILayout.MinWidth(260f),
                GUILayout.ExpandWidth(true)) as OSFolderSO;
            if (EditorGUI.EndChangeCheck())
            {
                focusNode = rootFolder;
                RefreshGraph(rootFolder, forceAutoLayout: false, frameAfterPopulate: true);
            }

            if (GUILayout.Button("Auto Layout", GUILayout.Width(96f)))
                RefreshGraph(focusNode != null ? focusNode : rootFolder, forceAutoLayout: true, frameAfterPopulate: true);
        }
    }

    private void RefreshGraph()
    {
        RefreshGraph(focusNode != null ? focusNode : rootFolder);
    }

    private void RefreshGraph(OSFileNodeSO nodeToSelect)
    {
        RefreshGraph(nodeToSelect, forceAutoLayout: false, frameAfterPopulate: false);
    }

    private void RefreshGraph(OSFileNodeSO nodeToSelect, bool forceAutoLayout, bool frameAfterPopulate)
    {
        if (graphView == null)
            return;

        graphView.Populate(rootFolder, forceAutoLayout, frameAfterPopulate);
        OSFileNodeSOFileStructureNodeView focusView = graphView.SelectFirstNodeForAsset(nodeToSelect);
        if (focusView == null && nodeToSelect != rootFolder)
            focusView = graphView.SelectFirstNodeForAsset(rootFolder);

        ShowNodeInspector(focusView);
    }

    private void QueueGraphRefresh()
    {
        if (refreshQueued)
            return;

        refreshQueued = true;
        EditorApplication.delayCall += RefreshGraphFromDelayCall;
    }

    private void RefreshGraphFromDelayCall()
    {
        if (this == null)
            return;

        refreshQueued = false;
        OSFileNodeSO nodeToRestore = selectedNode != null ? selectedNode : focusNode;
        RefreshGraph(nodeToRestore != null ? nodeToRestore : rootFolder);
    }

    private void HandleExternalFileNodeChanged(OSFileNodeSO node)
    {
        if (node == null)
            return;

        if (rootFolder == null)
        {
            rootFolder = ResolveRootFolder(node);
            focusNode = node;
        }

        if (rootFolder == null)
            return;

        if (node == rootFolder || node == selectedNode || IsNodeVisibleFromRoot(node))
        {
            if (node == selectedNode)
                selectedSerializedObject = new SerializedObject(selectedNode);

            QueueGraphRefresh();
            Repaint();
        }
    }

    private void HandleUndoRedo()
    {
        QueueGraphRefresh();
        Repaint();
    }

    private void HandleProjectChanged()
    {
        QueueGraphRefresh();
        Repaint();
    }

    private bool IsNodeVisibleFromRoot(OSFileNodeSO node)
    {
        if (rootFolder == null || node == null)
            return false;

        var visited = new HashSet<OSFolderSO>();
        return ContainsNode(rootFolder, node, visited);
    }

    private static bool ContainsNode(OSFolderSO folder, OSFileNodeSO target, HashSet<OSFolderSO> visited)
    {
        if (folder == null || target == null || !visited.Add(folder))
            return false;

        if (folder == target)
            return true;

        IReadOnlyList<OSFileNodeSO> children = folder.Children;
        if (children == null)
            return false;

        for (int i = 0; i < children.Count; i++)
        {
            OSFileNodeSO child = children[i];
            if (child == target)
                return true;

            if (child is OSFolderSO childFolder && ContainsNode(childFolder, target, visited))
                return true;
        }

        return false;
    }

    private void ShowNodeInspector(OSFileNodeSOFileStructureNodeView nodeView)
    {
        selectedNode = nodeView != null ? nodeView.NodeAsset : null;
        selectedParentFolder = nodeView != null ? nodeView.ParentFolder : null;
        selectedChildIndex = nodeView != null ? nodeView.ChildIndex : -1;
        selectedSerializedObject = selectedNode != null ? new SerializedObject(selectedNode) : null;
        selectedFolderChildrenList = selectedNode is OSFolderSO folder ? CreateChildrenList(folder) : null;

        if (inspectorPanel == null)
            return;

        inspectorPanel.Clear();

        if (selectedNode == null)
        {
            inspectorPanel.Add(new Label("노드를 선택하면 여기서 파일 구조를 편집합니다.")
            {
                style =
                {
                    whiteSpace = WhiteSpace.Normal,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginTop = 4f
                }
            });
            return;
        }

        inspectorPanel.Add(new Label(selectedNode.DisplayName)
        {
            style =
            {
                unityFontStyleAndWeight = FontStyle.Bold,
                fontSize = 15f,
                marginBottom = 2f
            }
        });

        inspectorPanel.Add(new Label($"{selectedNode.Kind}  |  {selectedNode.name}")
        {
            style =
            {
                color = EditorGUIUtility.isProSkin
                    ? new Color(0.70f, 0.70f, 0.70f, 1f)
                    : new Color(0.35f, 0.35f, 0.35f, 1f),
                marginBottom = 8f
            }
        });

        inspectorPanel.Add(new Label($"Path: {BuildPathLabel(nodeView)}")
        {
            style =
            {
                whiteSpace = WhiteSpace.Normal,
                color = EditorGUIUtility.isProSkin
                    ? new Color(0.72f, 0.72f, 0.72f, 1f)
                    : new Color(0.30f, 0.30f, 0.30f, 1f),
                marginBottom = 2f
            }
        });

        if (selectedParentFolder != null)
        {
            inspectorPanel.Add(new Label($"Parent: {selectedParentFolder.DisplayName}  |  child #{selectedChildIndex + 1}")
            {
                style =
                {
                    whiteSpace = WhiteSpace.Normal,
                    color = EditorGUIUtility.isProSkin
                        ? new Color(0.72f, 0.72f, 0.72f, 1f)
                        : new Color(0.30f, 0.30f, 0.30f, 1f),
                    marginBottom = 8f
                }
            });
        }

        var buttonRow = new VisualElement
        {
            style =
            {
                flexDirection = FlexDirection.Row,
                marginBottom = 8f
            }
        };
        buttonRow.Add(new Button(() => Selection.activeObject = selectedNode) { text = "Select" });
        buttonRow.Add(new Button(() => EditorGUIUtility.PingObject(selectedNode)) { text = "Ping" });
        if (selectedParentFolder != null && selectedChildIndex >= 0)
            buttonRow.Add(new Button(RemoveSelectedNodeFromParent) { text = "Remove From Parent" });
        inspectorPanel.Add(buttonRow);

        inspectorPanel.Add(new IMGUIContainer(DrawSelectedNodeInspector)
        {
            style = { flexGrow = 1f }
        });
    }

    private void DrawSelectedNodeInspector()
    {
        if (selectedNode == null || selectedSerializedObject == null)
            return;

        selectedSerializedObject.Update();

        EditorGUI.BeginChangeCheck();
        DrawSerializedProperties(
            selectedSerializedObject,
            selectedFolderChildrenList != null,
            selectedNode is OSFolderSO);
        if (EditorGUI.EndChangeCheck())
        {
            selectedSerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(selectedNode);
            QueueGraphRefresh();
        }
        else
        {
            selectedSerializedObject.ApplyModifiedProperties();
        }

        if (selectedFolderChildrenList != null)
        {
            EditorGUILayout.Space(10f);
            DrawSelectedFolderChildrenList();
        }
    }

    private void DrawSelectedFolderChildrenList()
    {
        if (selectedFolderChildrenList == null || selectedNode == null)
            return;

        SerializedObject listSerializedObject = selectedFolderChildrenList.serializedProperty.serializedObject;
        listSerializedObject.Update();

        EditorGUI.BeginChangeCheck();
        selectedFolderChildrenList.DoLayoutList();
        if (EditorGUI.EndChangeCheck())
        {
            listSerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(selectedNode);
            QueueGraphRefresh();
        }
        else
        {
            listSerializedObject.ApplyModifiedProperties();
        }
    }

    private void RemoveSelectedNodeFromParent()
    {
        if (selectedParentFolder == null || selectedChildIndex < 0)
            return;

        SerializedObject parentObject = new SerializedObject(selectedParentFolder);
        SerializedProperty children = parentObject.FindProperty(ChildrenPropertyName);
        if (children == null || selectedChildIndex >= children.arraySize)
            return;

        Undo.RecordObject(selectedParentFolder, "Remove OS File Node From Folder");

        int previousSize = children.arraySize;
        children.DeleteArrayElementAtIndex(selectedChildIndex);
        if (children.arraySize == previousSize)
            children.DeleteArrayElementAtIndex(selectedChildIndex);

        parentObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(selectedParentFolder);

        focusNode = selectedParentFolder;
        selectedNode = selectedParentFolder;
        selectedParentFolder = null;
        selectedChildIndex = -1;
        QueueGraphRefresh();
    }

    private string BuildPathLabel(OSFileNodeSOFileStructureNodeView nodeView)
    {
        if (rootFolder == null || nodeView == null)
            return "(No path)";

        var parts = new List<string>();
        if (TryBuildPathLabel(rootFolder, nodeView.ParentFolder, nodeView.ChildIndex, parts, new HashSet<OSFolderSO>()))
            return string.Join(" / ", parts);

        return nodeView.NodeAsset != null ? nodeView.NodeAsset.DisplayName : "(Missing)";
    }

    private static bool TryBuildPathLabel(
        OSFolderSO currentFolder,
        OSFolderSO targetParent,
        int targetChildIndex,
        List<string> parts,
        HashSet<OSFolderSO> visited)
    {
        if (currentFolder == null || !visited.Add(currentFolder))
            return false;

        parts.Add(currentFolder.DisplayName);

        if (targetParent == null && targetChildIndex < 0)
            return true;

        IReadOnlyList<OSFileNodeSO> children = currentFolder.Children;
        if (children != null)
        {
            for (int i = 0; i < children.Count; i++)
            {
                OSFileNodeSO child = children[i];
                if (currentFolder == targetParent && i == targetChildIndex)
                {
                    parts.Add(child != null ? child.DisplayName : $"(Empty child #{i + 1})");
                    return true;
                }

                if (child is OSFolderSO childFolder
                    && TryBuildPathLabel(childFolder, targetParent, targetChildIndex, parts, visited))
                {
                    return true;
                }
            }
        }

        parts.RemoveAt(parts.Count - 1);
        return false;
    }

    internal static void DrawSerializedProperties(
        SerializedObject serializedObject,
        bool excludeChildren,
        bool excludeFolderIconProperties)
    {
        SerializedProperty iterator = serializedObject.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;

            if (iterator.propertyPath == "m_Script")
                continue;

            if (excludeFolderIconProperties
                && (iterator.propertyPath == "icon"
                    || iterator.propertyPath == "lockedIcon"
                    || iterator.propertyPath == "unlockedIcon"))
            {
                continue;
            }

            if (excludeChildren && iterator.propertyPath == ChildrenPropertyName)
                continue;

            EditorGUILayout.PropertyField(iterator, true);
        }
    }

    private ReorderableList CreateChildrenList(OSFolderSO folder)
    {
        if (folder == null)
            return null;

        var serializedFolder = new SerializedObject(folder);
        SerializedProperty children = serializedFolder.FindProperty(ChildrenPropertyName);
        if (children == null)
            return null;

        var list = new ReorderableList(serializedFolder, children, draggable: true, displayHeader: true, displayAddButton: true, displayRemoveButton: true);
        list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Children");
        list.drawElementCallback = (rect, index, active, focused) =>
        {
            SerializedProperty item = children.GetArrayElementAtIndex(index);
            rect.y += 2f;
            rect.height = EditorGUIUtility.singleLineHeight;
            EditorGUI.PropertyField(rect, item, GUIContent.none);
        };
        list.onAddCallback = changedList =>
        {
            serializedFolder.Update();
            children.arraySize++;
            children.GetArrayElementAtIndex(children.arraySize - 1).objectReferenceValue = null;
            serializedFolder.ApplyModifiedProperties();
            EditorUtility.SetDirty(folder);
            QueueGraphRefresh();
        };
        list.onRemoveCallback = changedList =>
        {
            serializedFolder.Update();
            ReorderableList.defaultBehaviours.DoRemoveButton(changedList);
            serializedFolder.ApplyModifiedProperties();
            EditorUtility.SetDirty(folder);
            QueueGraphRefresh();
        };
        list.onReorderCallback = changedList =>
        {
            serializedFolder.ApplyModifiedProperties();
            EditorUtility.SetDirty(folder);
            QueueGraphRefresh();
        };
        list.onChangedCallback = changedList =>
        {
            serializedFolder.ApplyModifiedProperties();
            EditorUtility.SetDirty(folder);
            QueueGraphRefresh();
        };

        return list;
    }

    private static OSFolderSO ResolveRootFolder(OSFileNodeSO node)
    {
        if (node == null)
            return null;

        Dictionary<OSFileNodeSO, OSFolderSO> parentByChild = BuildParentMap(LoadAllFolders());

        OSFileNodeSO cursor = node;
        OSFolderSO root = node as OSFolderSO;
        HashSet<OSFileNodeSO> visited = new HashSet<OSFileNodeSO>();

        while (cursor != null && visited.Add(cursor) && parentByChild.TryGetValue(cursor, out OSFolderSO parent))
        {
            root = parent;
            cursor = parent;
        }

        return root;
    }

    private static List<OSFolderSO> LoadAllFolders()
    {
        string[] guids = AssetDatabase.FindAssets("t:OSFolderSO");
        var folders = new List<OSFolderSO>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            OSFolderSO folder = AssetDatabase.LoadAssetAtPath<OSFolderSO>(path);
            if (folder != null)
                folders.Add(folder);
        }

        return folders;
    }

    private static Dictionary<OSFileNodeSO, OSFolderSO> BuildParentMap(List<OSFolderSO> folders)
    {
        var parentByChild = new Dictionary<OSFileNodeSO, OSFolderSO>();

        for (int i = 0; i < folders.Count; i++)
        {
            OSFolderSO folder = folders[i];
            IReadOnlyList<OSFileNodeSO> children = folder.Children;
            if (children == null)
                continue;

            for (int c = 0; c < children.Count; c++)
            {
                OSFileNodeSO child = children[c];
                if (child != null && !parentByChild.ContainsKey(child))
                    parentByChild.Add(child, folder);
            }
        }

        return parentByChild;
    }
}

public class OSFolderSOFileStructureGraphView : GraphView
{
    private const float NodeWidth = 210f;
    private const float NodeHeight = 86f;
    private const float HorizontalSpacing = 260f;
    private const float VerticalSpacing = 150f;
    private const float RootOffsetX = 80f;
    private const float RootOffsetY = 60f;
    private const string LegacyLayoutPrefsPrefix = "Darkweb.OSFileStructureGraph.NodePosition.";

    private readonly List<OSFileNodeSOFileStructureNodeView> nodeViews = new List<OSFileNodeSOFileStructureNodeView>();
    private OSFolderSO currentRootFolder;

    public event System.Action<OSFileNodeSOFileStructureNodeView> NodeSelected;

    public OSFolderSOFileStructureGraphView()
    {
        style.flexGrow = 1f;

        SetupZoom(ContentZoomer.DefaultMinScale, 2.5f);
        this.AddManipulator(new ContentDragger());
        this.AddManipulator(new SelectionDragger());
        this.AddManipulator(new RectangleSelector());

        var grid = new GridBackground();
        Insert(0, grid);
        grid.StretchToParentSize();

        graphViewChanged = OnGraphViewChanged;
    }

    public void Populate(OSFolderSO rootFolder, bool forceAutoLayout, bool frameAfterPopulate)
    {
        if (!forceAutoLayout)
            CaptureCurrentNodePositions();

        DeleteElements(graphElements.ToList());
        nodeViews.Clear();
        currentRootFolder = rootFolder;

        if (rootFolder == null)
            return;

        int leafIndex = 0;
        var path = new HashSet<OSFolderSO>();
        AddNodeRecursive(rootFolder, null, -1, 0, ref leafIndex, path, forceAutoLayout);

        if (forceAutoLayout)
            SaveAllNodePositions();

        if (forceAutoLayout || frameAfterPopulate)
            FrameAll();
    }

    public OSFileNodeSOFileStructureNodeView SelectFirstNodeForAsset(OSFileNodeSO asset)
    {
        if (asset == null)
            return null;

        ClearSelection();
        OSFileNodeSOFileStructureNodeView nodeView = nodeViews.FirstOrDefault(view => view.NodeAsset == asset);
        if (nodeView != null)
            AddToSelection(nodeView);

        return nodeView;
    }

    public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
    {
        return new List<Port>();
    }

    internal void RaiseNodeSelected(OSFileNodeSOFileStructureNodeView nodeView)
    {
        NodeSelected?.Invoke(nodeView);
    }

    private GraphViewChange OnGraphViewChanged(GraphViewChange change)
    {
        if (change.movedElements != null)
        {
            bool recordedUndo = false;
            for (int i = 0; i < change.movedElements.Count; i++)
                if (change.movedElements[i] is OSFileNodeSOFileStructureNodeView nodeView)
                {
                    SaveNodePosition(nodeView, !recordedUndo);
                    recordedUndo = true;
                }
        }

        return change;
    }

    private OSFileNodeSOFileStructureNodeView AddNodeRecursive(
        OSFileNodeSO node,
        OSFolderSO parentFolder,
        int childIndex,
        int depth,
        ref int leafIndex,
        HashSet<OSFolderSO> path,
        bool forceAutoLayout)
    {
        bool isCycle = node is OSFolderSO folder && path.Contains(folder);
        List<OSFileNodeSOFileStructureNodeView> childViews = new List<OSFileNodeSOFileStructureNodeView>();

        if (node is OSFolderSO currentFolder && !isCycle)
        {
            path.Add(currentFolder);
            IReadOnlyList<OSFileNodeSO> children = currentFolder.Children;
            if (children != null)
            {
                for (int i = 0; i < children.Count; i++)
                {
                    OSFileNodeSO child = children[i];
                    if (child == null)
                    {
                        OSFileNodeSOFileStructureNodeView missingView = CreateNodeView(null, currentFolder, i, depth + 1, isCycle: false);
                        SetNodePosition(missingView, leafIndex * HorizontalSpacing, depth + 1, forceAutoLayout);
                        leafIndex++;
                        childViews.Add(missingView);
                        continue;
                    }

                    childViews.Add(AddNodeRecursive(child, currentFolder, i, depth + 1, ref leafIndex, path, forceAutoLayout));
                }
            }

            path.Remove(currentFolder);
        }

        float x;
        if (childViews.Count == 0)
        {
            x = leafIndex * HorizontalSpacing;
            leafIndex++;
        }
        else
        {
            float firstX = childViews[0].GetPosition().x;
            float lastX = childViews[childViews.Count - 1].GetPosition().x;
            x = (firstX + lastX) * 0.5f;
        }

        OSFileNodeSOFileStructureNodeView nodeView = CreateNodeView(node, parentFolder, childIndex, depth, isCycle);
        SetNodePosition(nodeView, x, depth, forceAutoLayout);

        for (int i = 0; i < childViews.Count; i++)
            Connect(nodeView, childViews[i]);

        return nodeView;
    }

    private OSFileNodeSOFileStructureNodeView CreateNodeView(OSFileNodeSO node, OSFolderSO parentFolder, int childIndex, int depth, bool isCycle)
    {
        string positionKey = BuildNodePositionKey(node, parentFolder, childIndex);
        var nodeView = new OSFileNodeSOFileStructureNodeView(this, node, parentFolder, childIndex, depth, isCycle, positionKey);
        AddElement(nodeView);
        nodeViews.Add(nodeView);
        return nodeView;
    }

    private void SetNodePosition(OSFileNodeSOFileStructureNodeView nodeView, float x, int depth, bool forceAutoLayout)
    {
        Rect autoPosition = new Rect(RootOffsetX + x, RootOffsetY + depth * VerticalSpacing, NodeWidth, NodeHeight);
        if (!forceAutoLayout && TryGetSavedNodePosition(nodeView.PositionKey, out Rect savedPosition))
        {
            savedPosition.width = NodeWidth;
            savedPosition.height = NodeHeight;
            nodeView.SetPosition(savedPosition);
            return;
        }

        nodeView.SetPosition(autoPosition);
    }

    private void CaptureCurrentNodePositions()
    {
        for (int i = 0; i < nodeViews.Count; i++)
            SaveNodePosition(nodeViews[i], false);
    }

    private void SaveAllNodePositions()
    {
        if (currentRootFolder != null)
            Undo.RecordObject(currentRootFolder, "Auto Layout OS File Structure Graph");

        for (int i = 0; i < nodeViews.Count; i++)
            SaveNodePosition(nodeViews[i], false);
    }

    private void SaveNodePosition(OSFileNodeSOFileStructureNodeView nodeView, bool recordUndo)
    {
        if (currentRootFolder == null || nodeView == null || string.IsNullOrEmpty(nodeView.PositionKey))
            return;

        Rect position = nodeView.GetPosition();
        position.width = NodeWidth;
        position.height = NodeHeight;

        if (recordUndo)
            Undo.RecordObject(currentRootFolder, "Move OS File Structure Node");

        currentRootFolder.Editor_SetGraphNodePosition(nodeView.PositionKey, position);
        EditorUtility.SetDirty(currentRootFolder);
    }

    private bool TryGetSavedNodePosition(string positionKey, out Rect position)
    {
        if (currentRootFolder != null)
        {
            if (currentRootFolder.Editor_TryGetGraphNodePosition(positionKey, out position))
                return true;

            if (TryGetLegacyEditorPrefsPosition(positionKey, out position))
            {
                currentRootFolder.Editor_SetGraphNodePosition(positionKey, position);
                EditorUtility.SetDirty(currentRootFolder);
                return true;
            }
        }

        position = default;
        return false;
    }

    private bool TryGetLegacyEditorPrefsPosition(string positionKey, out Rect position)
    {
        position = default;

        if (currentRootFolder == null || string.IsNullOrEmpty(positionKey))
            return false;

        string prefsKey = LegacyLayoutPrefsPrefix + BuildAssetKey(currentRootFolder) + "." + positionKey;
        if (!EditorPrefs.HasKey(prefsKey))
            return false;

        return TryDeserializeRect(EditorPrefs.GetString(prefsKey), out position);
    }

    private static string BuildNodePositionKey(OSFileNodeSO node, OSFolderSO parentFolder, int childIndex)
    {
        if (node != null)
            return "asset:" + BuildAssetKey(node);

        if (parentFolder == null)
            return "root:null";

        string parentKey = BuildAssetKey(parentFolder);
        return parentKey + "->empty:" + childIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string BuildAssetKey(Object asset)
    {
        if (asset == null)
            return "null";

        string path = AssetDatabase.GetAssetPath(asset);
        string guid = !string.IsNullOrEmpty(path) ? AssetDatabase.AssetPathToGUID(path) : string.Empty;
        return !string.IsNullOrEmpty(guid)
            ? guid
            : asset.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool TryDeserializeRect(string value, out Rect rect)
    {
        rect = default;
        if (string.IsNullOrEmpty(value))
            return false;

        string[] parts = value.Split('|');
        if (parts.Length != 4)
            return false;

        if (!float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
            || !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)
            || !float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float width)
            || !float.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float height))
        {
            return false;
        }

        rect = new Rect(x, y, width, height);
        return true;
    }

    private void Connect(OSFileNodeSOFileStructureNodeView parent, OSFileNodeSOFileStructureNodeView child)
    {
        if (parent == null || child == null || parent.OutputPort == null || child.InputPort == null)
            return;

        Edge edge = parent.OutputPort.ConnectTo(child.InputPort);
        edge.pickingMode = PickingMode.Ignore;
        AddElement(edge);
    }
}

public class OSFileNodeSOFileStructureNodeView : UnityEditor.Experimental.GraphView.Node
{
    private static readonly Color FolderColor = new Color(0.25f, 0.32f, 0.40f, 1f);
    private static readonly Color ProgramColor = new Color(0.28f, 0.25f, 0.38f, 1f);
    private static readonly Color DocumentColor = new Color(0.34f, 0.30f, 0.22f, 1f);
    private static readonly Color PhotoColor = new Color(0.22f, 0.33f, 0.30f, 1f);
    private static readonly Color MissingColor = new Color(0.36f, 0.20f, 0.20f, 1f);

    private readonly OSFolderSOFileStructureGraphView owner;

    public OSFileNodeSO NodeAsset { get; }
    public OSFolderSO ParentFolder { get; }
    public int ChildIndex { get; }
    public int Depth { get; }
    public bool IsCycle { get; }
    public string PositionKey { get; }
    public Port InputPort { get; }
    public Port OutputPort { get; }

    public OSFileNodeSOFileStructureNodeView(
        OSFolderSOFileStructureGraphView owner,
        OSFileNodeSO node,
        OSFolderSO parentFolder,
        int childIndex,
        int depth,
        bool isCycle,
        string positionKey)
    {
        this.owner = owner;
        NodeAsset = node;
        ParentFolder = parentFolder;
        ChildIndex = childIndex;
        Depth = depth;
        IsCycle = isCycle;
        PositionKey = positionKey;

        title = node != null ? node.DisplayName : "(Missing)";
        viewDataKey = $"{parentFolder?.GetInstanceID() ?? 0}:{childIndex}:{node?.GetInstanceID() ?? 0}:{depth}";

        if (parentFolder != null)
        {
            InputPort = InstantiatePort(Orientation.Vertical, Direction.Input, Port.Capacity.Multi, typeof(bool));
            InputPort.portName = string.Empty;
            inputContainer.Add(InputPort);
        }

        if (node is OSFolderSO)
        {
            OutputPort = InstantiatePort(Orientation.Vertical, Direction.Output, Port.Capacity.Multi, typeof(bool));
            OutputPort.portName = string.Empty;
            outputContainer.Add(OutputPort);
        }

        ApplyStyle();
        BuildBody();
        RefreshExpandedState();
        RefreshPorts();
    }

    public override void OnSelected()
    {
        base.OnSelected();
        owner?.RaiseNodeSelected(this);
    }

    private void ApplyStyle()
    {
        Color accent = ResolveAccentColor(NodeAsset);
        mainContainer.style.backgroundColor = accent;
        titleContainer.style.backgroundColor = accent * 0.8f;
        titleContainer.style.borderBottomColor = new Color(0f, 0f, 0f, 0.35f);
        titleContainer.style.borderBottomWidth = 1f;
        style.width = 210f;
        style.minHeight = 86f;
        style.borderTopWidth = 1f;
        style.borderRightWidth = 1f;
        style.borderBottomWidth = 1f;
        style.borderLeftWidth = 1f;
        style.borderTopColor = new Color(1f, 1f, 1f, 0.12f);
        style.borderRightColor = new Color(0f, 0f, 0f, 0.28f);
        style.borderBottomColor = new Color(0f, 0f, 0f, 0.35f);
        style.borderLeftColor = new Color(1f, 1f, 1f, 0.10f);
    }

    private void BuildBody()
    {
        var row = new VisualElement
        {
            style =
            {
                flexDirection = FlexDirection.Row,
                alignItems = Align.Center,
                marginLeft = 6f,
                marginRight = 6f
            }
        };
        mainContainer.Add(row);

        row.Add(new IMGUIContainer(DrawNodeIcon)
        {
            style =
            {
                width = 26f,
                height = 26f,
                flexShrink = 0f,
                marginRight = 6f
            }
        });

        Label kindLabel = new Label(BuildSubtitle())
        {
            style =
            {
                color = new Color(0.84f, 0.84f, 0.84f, 1f),
                fontSize = 11f,
                flexGrow = 1f,
                whiteSpace = WhiteSpace.Normal
            }
        };
        row.Add(kindLabel);

        if (IsCycle)
        {
            mainContainer.Add(new Label("Cycle detected")
            {
                style =
                {
                    color = new Color(1f, 0.58f, 0.52f, 1f),
                    unityFontStyleAndWeight = FontStyle.Bold,
                    marginLeft = 6f,
                    marginTop = 4f
                }
            });
        }
    }

    private void DrawNodeIcon()
    {
        Rect rect = GUILayoutUtility.GetRect(24f, 24f, GUILayout.Width(24f), GUILayout.Height(24f));
        DrawIcon(rect, NodeAsset);
    }

    private string BuildSubtitle()
    {
        if (NodeAsset == null)
            return ParentFolder != null ? $"Empty child slot #{ChildIndex + 1}" : "Missing root";

        string assetPath = AssetDatabase.GetAssetPath(NodeAsset);
        string kind = NodeAsset.Kind.ToString();
        return string.IsNullOrEmpty(assetPath)
            ? kind
            : $"{kind}  |  {NodeAsset.name}";
    }

    private static Color ResolveAccentColor(OSFileNodeSO node)
    {
        if (node == null)
            return MissingColor;

        switch (node.Kind)
        {
            case OSFileNodeKind.Folder:
                return FolderColor;
            case OSFileNodeKind.Program:
                return ProgramColor;
            case OSFileNodeKind.Document:
                return DocumentColor;
            case OSFileNodeKind.Photo:
                return PhotoColor;
            default:
                return FolderColor;
        }
    }

    private static void DrawIcon(Rect rect, OSFileNodeSO node)
    {
        if (node != null && node.Icon != null && node.Icon.texture != null)
        {
            DrawSprite(rect, node.Icon);
            return;
        }

        Texture fallback = ResolveFallbackIcon(node);
        if (fallback != null)
            GUI.DrawTexture(rect, fallback, ScaleMode.ScaleToFit, true);
    }

    private static void DrawSprite(Rect rect, Sprite sprite)
    {
        Texture2D texture = sprite.texture;
        Rect textureRect = sprite.textureRect;
        Rect uv = new Rect(
            textureRect.x / texture.width,
            textureRect.y / texture.height,
            textureRect.width / texture.width,
            textureRect.height / texture.height);
        GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
    }

    private static Texture ResolveFallbackIcon(OSFileNodeSO node)
    {
        string iconName = "DefaultAsset Icon";

        if (node != null)
        {
            switch (node.Kind)
            {
                case OSFileNodeKind.Folder:
                    iconName = "Folder Icon";
                    break;
                case OSFileNodeKind.Program:
                    iconName = "d_UnityEditor.ConsoleWindow";
                    break;
                case OSFileNodeKind.Document:
                    iconName = "TextAsset Icon";
                    break;
                case OSFileNodeKind.Photo:
                    iconName = "Texture Icon";
                    break;
            }
        }

        GUIContent content = EditorGUIUtility.IconContent(iconName);
        return content != null ? content.image : null;
    }
}
