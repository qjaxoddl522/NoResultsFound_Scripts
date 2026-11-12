#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Localization;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

public class ChatScenarioGraphWindow : EditorWindow
{
    private const double LocalizationSyncDelaySeconds = 0.3d;
    private const string KoreanLocaleCode = "ko";
    private const string BaseFieldLabelClass = "unity-base-field__label";
    private const string BaseFieldInputClass = "unity-base-field__input";
    private const string TextInputClass = "unity-text-input";
    private const string ObjectFieldDisplayClass = "unity-object-field-display";
    private const string ObjectFieldTextClass = "unity-object-field-display__text";
    private const string HelpBoxLabelClass = "unity-help-box__label";

    [SerializeField] private ChatScenarioSO scenario;
    [SerializeField] private string graphEditLocaleCode = KoreanLocaleCode;
    private ChatScenarioGraphView graphView;
    private ScrollView inspectorPanel;
    private string selectedNodeId;
    private string selectedNodeStructureSignature;
    private bool structureRefreshQueued;
    private bool nodeVisualRefreshQueued;
    private bool localizationSyncQueued;
    private bool localizationUiRefreshQueued;
    private double localizationSyncDueAt;
    private Label localizationStatusLabel;
    private PopupField<string> graphEditLocaleField;
    private ChatScenarioLocalizationSyncResult lastLocalizationSyncResult;

    private static Color WindowTextColor => EditorGUIUtility.isProSkin
        ? new Color(0.82f, 0.82f, 0.82f, 1f)
        : new Color(0.12f, 0.12f, 0.12f, 1f);
    private static Color MutedTextColor => EditorGUIUtility.isProSkin
        ? new Color(0.64f, 0.64f, 0.64f, 1f)
        : new Color(0.34f, 0.34f, 0.34f, 1f);
    private static Color InspectorBackgroundColor => EditorGUIUtility.isProSkin
        ? new Color(0.18f, 0.18f, 0.18f, 1f)
        : new Color(0.76f, 0.76f, 0.76f, 1f);
    private static Color BorderColor => EditorGUIUtility.isProSkin
        ? new Color(0f, 0f, 0f, 0.4f)
        : new Color(0f, 0f, 0f, 0.22f);
    private static Color SectionBackgroundColor => EditorGUIUtility.isProSkin
        ? new Color(1f, 1f, 1f, 0.035f)
        : new Color(0.84f, 0.84f, 0.84f, 1f);
    private static Color InputBackgroundColor => EditorGUIUtility.isProSkin
        ? new Color(0.20f, 0.20f, 0.20f, 1f)
        : new Color(0.94f, 0.94f, 0.94f, 1f);
    private static Color InputBorderColor => EditorGUIUtility.isProSkin
        ? new Color(1f, 1f, 1f, 0.08f)
        : new Color(0f, 0f, 0f, 0.16f);
    private static Color HelpBoxBackgroundColor => EditorGUIUtility.isProSkin
        ? new Color(1f, 1f, 1f, 0.05f)
        : new Color(1f, 1f, 1f, 0.72f);

    public static void Open(ChatScenarioSO target)
    {
        var window = GetWindow<ChatScenarioGraphWindow>();
        if (window.scenario != null && window.scenario != target)
            window.FlushLocalizationSync(false);

        window.titleContent = new GUIContent("Chat Scenario Graph");
        window.minSize = new Vector2(640f, 360f);
        window.scenario = target;
        window.BuildUI();
        window.Focus();
    }

    [MenuItem("Window/Chat Scenario Graph")]
    private static void OpenFromMenu()
    {
        Open(Selection.activeObject as ChatScenarioSO);
    }

    [OnOpenAsset]
    private static bool OnOpenAsset(int instanceId, int line)
    {
        if (EditorUtility.EntityIdToObject(instanceId) is ChatScenarioSO target)
        {
            Open(target);
            return true;
        }

        return false;
    }

    private void OnEnable()
    {
        ChatBranchPropertyDrawer.BranchKindChanged -= HandleBranchKindChanged;
        ChatBranchPropertyDrawer.BranchKindChanged += HandleBranchKindChanged;
        Undo.undoRedoPerformed -= HandleUndoRedo;
        Undo.undoRedoPerformed += HandleUndoRedo;
        EditorApplication.update -= HandleEditorUpdate;
        EditorApplication.update += HandleEditorUpdate;
        LocalizationEditorSettings.EditorEvents.CollectionModified -= HandleLocalizationCollectionModified;
        LocalizationEditorSettings.EditorEvents.CollectionModified += HandleLocalizationCollectionModified;
        LocalizationEditorSettings.EditorEvents.TableEntryModified -= HandleLocalizationTableEntryModified;
        LocalizationEditorSettings.EditorEvents.TableEntryModified += HandleLocalizationTableEntryModified;
        LocalizationEditorSettings.EditorEvents.TableAddedToCollection -= HandleLocalizationTableListChanged;
        LocalizationEditorSettings.EditorEvents.TableAddedToCollection += HandleLocalizationTableListChanged;
        LocalizationEditorSettings.EditorEvents.TableRemovedFromCollection -= HandleLocalizationTableListChanged;
        LocalizationEditorSettings.EditorEvents.TableRemovedFromCollection += HandleLocalizationTableListChanged;
        rootVisualElement.UnregisterCallback<KeyDownEvent>(HandleWindowKeyDown, TrickleDown.TrickleDown);
        rootVisualElement.RegisterCallback<KeyDownEvent>(HandleWindowKeyDown, TrickleDown.TrickleDown);

        if (scenario != null)
            BuildUI();
    }

    private void OnDisable()
    {
        CommitFocusedTranslationField();

        if (localizationSyncQueued && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            FlushLocalizationSync(false);

        ChatBranchPropertyDrawer.BranchKindChanged -= HandleBranchKindChanged;
        Undo.undoRedoPerformed -= HandleUndoRedo;
        EditorApplication.update -= HandleEditorUpdate;
        EditorApplication.delayCall -= RefreshLocalizationUiFromTableChange;
        LocalizationEditorSettings.EditorEvents.CollectionModified -= HandleLocalizationCollectionModified;
        LocalizationEditorSettings.EditorEvents.TableEntryModified -= HandleLocalizationTableEntryModified;
        LocalizationEditorSettings.EditorEvents.TableAddedToCollection -= HandleLocalizationTableListChanged;
        LocalizationEditorSettings.EditorEvents.TableRemovedFromCollection -= HandleLocalizationTableListChanged;
        localizationUiRefreshQueued = false;
        rootVisualElement.UnregisterCallback<KeyDownEvent>(HandleWindowKeyDown, TrickleDown.TrickleDown);
    }

    private void BuildUI()
    {
        rootVisualElement.Clear();
        EnsureNodeIds();

        List<string> localeCodes = GetGraphEditLocaleCodes();
        graphEditLocaleCode = ResolveAvailableLocaleCode(graphEditLocaleCode, localeCodes);
        ChatScenarioLocalizationSyncResult openingSyncResult = null;
        if (scenario != null && !IsKoreanLocale(graphEditLocaleCode))
        {
            localizationSyncQueued = false;
            openingSyncResult = ChatScenarioLocalizationSync.SyncScenario(scenario, false);
        }

        var toolbar = new Toolbar();
        toolbar.Add(new Label(scenario != null ? scenario.name : "(시나리오 없음)")
        {
            style =
            {
                unityFontStyleAndWeight = FontStyle.Bold,
                marginLeft = 6,
                marginRight = 12,
                unityTextAlign = TextAnchor.MiddleLeft,
                color = WindowTextColor
            }
        });
        int selectedLocaleIndex = Mathf.Max(0, localeCodes.IndexOf(graphEditLocaleCode));
        graphEditLocaleField = new PopupField<string>("그래프 편집 언어", localeCodes, selectedLocaleIndex)
        {
            tooltip = "게임의 Active Locale과 별개입니다. ko에서는 원문과 구조를, 다른 언어에서는 ChatText 번역만 편집합니다."
        };
        graphEditLocaleField.style.width = 185f;
        graphEditLocaleField.style.marginRight = 8f;
        graphEditLocaleField.RegisterValueChangedCallback(HandleGraphEditLocaleChanged);
        toolbar.Add(graphEditLocaleField);
        toolbar.Add(new ToolbarButton(Save) { text = "저장" });
        toolbar.Add(new ToolbarButton(Reload) { text = "새로고침" });
        rootVisualElement.Add(toolbar);

        var localizationToolbar = new Toolbar();
        localizationToolbar.Add(new ToolbarButton(SyncCurrentAndSave) { text = "현재 그래프 동기화" });
        localizationToolbar.Add(new ToolbarButton(SyncAllAndSave) { text = "전체 그래프 동기화" });
        localizationToolbar.Add(new ToolbarButton(CleanupOrphans) { text = "고아 엔트리 정리" });
        localizationStatusLabel = new Label("ChatText: 동기화 대기")
        {
            style =
            {
                marginLeft = 8f,
                marginRight = 6f,
                unityTextAlign = TextAnchor.MiddleLeft,
                color = MutedTextColor
            }
        };
        localizationToolbar.Add(localizationStatusLabel);
        rootVisualElement.Add(localizationToolbar);

        var body = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1f } };
        rootVisualElement.Add(body);

        graphView = new ChatScenarioGraphView { style = { flexGrow = 1f } };
        graphView.SetPreviewLocaleCode(graphEditLocaleCode);
        graphView.NodeSelected += HandleNodeSelected;
        graphView.ScenarioChanged += QueueLocalizationSync;
        body.Add(graphView);

        inspectorPanel = new ScrollView
        {
            style =
            {
                width = 330f,
                flexShrink = 0f,
                borderLeftWidth = 1f,
                borderLeftColor = BorderColor,
                backgroundColor = InspectorBackgroundColor,
                color = WindowTextColor,
                paddingLeft = 6f,
                paddingRight = 6f,
                paddingTop = 6f
            }
        };
        body.Add(inspectorPanel);

        graphView.Populate(scenario);
        ShowNodeInspector(null);

        if (openingSyncResult != null)
            UpdateLocalizationStatus(openingSyncResult);
        else
            QueueLocalizationSync();
    }

    private void Reload()
    {
        if (graphView == null)
            BuildUI();
        else
        {
            graphView.Populate(scenario);
            graphView.SetPreviewLocaleCode(graphEditLocaleCode);
            ShowNodeInspector(null);
        }

        QueueLocalizationSync();
    }

    private List<string> GetGraphEditLocaleCodes()
    {
        IReadOnlyList<string> availableCodes = ChatScenarioLocalizationSync.GetAvailableLocaleCodes();
        var localeCodes = new List<string>(availableCodes.Count > 0 ? availableCodes.Count : 1);

        for (int i = 0; i < availableCodes.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(availableCodes[i]))
                localeCodes.Add(availableCodes[i]);
        }

        if (localeCodes.Count == 0)
            localeCodes.Add(KoreanLocaleCode);

        return localeCodes;
    }

    private static string ResolveAvailableLocaleCode(string requestedCode, IReadOnlyList<string> localeCodes)
    {
        for (int i = 0; i < localeCodes.Count; i++)
        {
            if (string.Equals(localeCodes[i], requestedCode, StringComparison.OrdinalIgnoreCase))
                return localeCodes[i];
        }

        for (int i = 0; i < localeCodes.Count; i++)
        {
            if (IsKoreanLocale(localeCodes[i]))
                return localeCodes[i];
        }

        return localeCodes.Count > 0 ? localeCodes[0] : KoreanLocaleCode;
    }

    private void HandleGraphEditLocaleChanged(ChangeEvent<string> evt)
    {
        if (string.IsNullOrWhiteSpace(evt.newValue)
            || string.Equals(graphEditLocaleCode, evt.newValue, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // 원문 변경과 새로 생성된 localization key를 먼저 확정한 뒤 번역 테이블을 연다.
        FlushLocalizationSync(false);
        graphEditLocaleCode = evt.newValue;
        graphView?.SetPreviewLocaleCode(graphEditLocaleCode);
        ShowNodeInspector(scenario != null ? scenario.GetNode(selectedNodeId) : null);
    }

    private void HandleNodeSelected(ChatBeat beat)
    {
        ShowNodeInspector(beat);
    }

    private void HandleLocalizationCollectionModified(
        object sender,
        LocalizationTableCollection collection)
    {
        if (IsChatTextCollection(collection))
            QueueLocalizationUiRefresh();
    }

    private void HandleLocalizationTableEntryModified(SharedTableData.SharedTableEntry entry)
    {
        if (entry != null
            && !string.IsNullOrWhiteSpace(entry.Key)
            && entry.Key.StartsWith(ChatScenarioLocalizationSync.GraphKeyPrefix, StringComparison.Ordinal))
        {
            QueueLocalizationUiRefresh();
        }
    }

    private void HandleLocalizationTableListChanged(
        LocalizationTableCollection collection,
        LocalizationTable table)
    {
        if (IsChatTextCollection(collection))
            QueueLocalizationUiRefresh();
    }

    private static bool IsChatTextCollection(LocalizationTableCollection collection)
    {
        return collection != null
            && string.Equals(
                collection.TableCollectionName,
                ChatScenarioLocalizationSync.TableCollectionName,
                StringComparison.Ordinal);
    }

    private void QueueLocalizationUiRefresh()
    {
        if (localizationUiRefreshQueued)
            return;

        localizationUiRefreshQueued = true;
        EditorApplication.delayCall += RefreshLocalizationUiFromTableChange;
    }

    private void RefreshLocalizationUiFromTableChange()
    {
        localizationUiRefreshQueued = false;

        if (graphView == null)
            return;

        List<string> localeCodes = GetGraphEditLocaleCodes();
        string resolvedLocaleCode = ResolveAvailableLocaleCode(graphEditLocaleCode, localeCodes);
        bool localeChanged = !string.Equals(
            graphEditLocaleCode,
            resolvedLocaleCode,
            StringComparison.OrdinalIgnoreCase);
        graphEditLocaleCode = resolvedLocaleCode;

        if (graphEditLocaleField != null)
        {
            graphEditLocaleField.choices = localeCodes;
            graphEditLocaleField.SetValueWithoutNotify(graphEditLocaleCode);
        }

        graphView.SetPreviewLocaleCode(graphEditLocaleCode);

        if ((localeChanged || !IsKoreanLocale(graphEditLocaleCode))
            && !IsTranslationFieldFocused())
        {
            ShowNodeInspector(scenario != null ? scenario.GetNode(selectedNodeId) : null);
        }
    }

    private bool IsTranslationFieldFocused()
    {
        VisualElement focusedElement = rootVisualElement?.focusController?.focusedElement as VisualElement;
        TextField focusedTextField = focusedElement as TextField
            ?? focusedElement?.GetFirstAncestorOfType<TextField>();
        return focusedTextField != null
            && focusedTextField.ClassListContains("chat-translation-field");
    }

    // 그래프에서 선택한 노드를 오른쪽 패널에서 직접 편집한다(인스펙터 대체).
    private void ShowNodeInspector(ChatBeat beat)
    {
        if (inspectorPanel == null)
            return;

        inspectorPanel.Unbind();
        inspectorPanel.Clear();
        selectedNodeId = beat?.NodeId;
        selectedNodeStructureSignature = BuildStructureSignature(beat);

        if (scenario == null || beat == null)
        {
            string emptyMessage = IsKoreanLocale(graphEditLocaleCode)
                ? "노드를 선택하면 여기서 편집합니다."
                : $"노드를 선택하면 {graphEditLocaleCode} 번역을 편집합니다.";
            inspectorPanel.Add(new Label(emptyMessage)
            {
                style = { marginTop = 8f, marginLeft = 4f, whiteSpace = WhiteSpace.Normal, color = WindowTextColor }
            });
            ApplyInspectorTheme();
            return;
        }

        int index = scenario.IndexOfNode(beat);

        if (index < 0)
            return;

        if (!IsKoreanLocale(graphEditLocaleCode))
        {
            bool keysReady = EnsureSelectedNodeLocalizationKeys(beat);
            if (!keysReady
                || (lastLocalizationSyncResult != null && !lastLocalizationSyncResult.Success))
            {
                ShowTranslationSyncError();
                return;
            }

            ShowTranslationInspector(beat);
            return;
        }

        var serializedObject = new SerializedObject(scenario);
        SerializedProperty beatProperty = serializedObject.FindProperty("beats").GetArrayElementAtIndex(index);

        inspectorPanel.Add(new Label("노드 편집")
        {
            style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 4f, marginBottom = 6f, marginLeft = 2f, color = WindowTextColor }
        });

        AddInspectorPropertyField(beatProperty.FindPropertyRelative("kind"), "노드 종류");

        if (beat.IsEndNode)
        {
            AddInspectorPropertyField(beatProperty.FindPropertyRelative("endNode"), "종료 동작");
        }
        else if (beat.IsMonologueNode)
        {
            SerializedProperty monologueLine = beatProperty.FindPropertyRelative("line");
            AddInspectorPropertyField(monologueLine.FindPropertyRelative("text"), "혼잣말");
            AddInspectorPropertyField(
                beatProperty.FindPropertyRelative("monologueVisibleSeconds"),
                "표시 시간(초)");
        }
        else
        {
            AddInspectorPropertyField(beatProperty.FindPropertyRelative("line"), "대사");
            AddInspectorPropertyField(beatProperty.FindPropertyRelative("todoAction"), "할 일 액션");
            AddInspectorPropertyField(beatProperty.FindPropertyRelative("branch"), "분기");
        }

        string hintText = beat.IsEndNode
            ? "액션 시작 시간만큼 기다린 뒤 Action ID를 ChatEndActionRouter와 엔딩 시스템에 함께 전달합니다. 엔딩 연출도 Action ID에 엔딩 시그널 값을 입력하면 됩니다."
            : beat.IsMonologueNode
                ? "채팅창에는 아무것도 남기지 않고 3D 환경의 StoryMonologuePresenter로 출력합니다. 다음 포트를 이어 후속 흐름을 지정하세요."
                : "분기 연결과 다음 노드는 그래프에서 포트를 드래그해 지정하세요. 조건이 있는 입력에는 성공/실패 포트가 생성됩니다.";
        var hint = new Label(hintText)
        {
            style = { marginTop = 10f, marginLeft = 2f, whiteSpace = WhiteSpace.Normal, color = MutedTextColor, fontSize = 11f }
        };
        inspectorPanel.Add(hint);

        inspectorPanel.Bind(serializedObject);
        ApplyInspectorTheme();
    }

    private bool EnsureSelectedNodeLocalizationKeys(ChatBeat beat)
    {
        if (!HasInvalidLocalizationKey(beat))
            return true;

        ChatScenarioLocalizationSyncResult result = FlushLocalizationSync(false);
        graphView?.RefreshNodeView(beat);
        return result != null
            && result.Success
            && !HasInvalidLocalizationKey(beat);
    }

    private void ShowTranslationSyncError()
    {
        inspectorPanel.Add(new Label($"노드 번역 · {graphEditLocaleCode}")
        {
            style =
            {
                unityFontStyleAndWeight = FontStyle.Bold,
                marginTop = 4f,
                marginBottom = 6f,
                color = WindowTextColor
            }
        });

        string details = lastLocalizationSyncResult != null
            && lastLocalizationSyncResult.ErrorCount > 0
                ? string.Join("\n", lastLocalizationSyncResult.Errors)
                : "현재 그래프의 localization key를 안전하게 확정하지 못했습니다.";
        inspectorPanel.Add(new HelpBox(
            "ChatText 동기화 오류를 해결해야 번역을 편집할 수 있습니다.\n" + details,
            HelpBoxMessageType.Error));
        ApplyInspectorTheme();
    }

    private bool HasInvalidLocalizationKey(ChatBeat beat)
    {
        if (beat == null || beat.IsEndNode)
            return false;

        string assetPath = scenario != null ? AssetDatabase.GetAssetPath(scenario) : string.Empty;
        string assetGuid = string.IsNullOrWhiteSpace(assetPath)
            ? string.Empty
            : AssetDatabase.AssetPathToGUID(assetPath);
        string nodePrefix = string.IsNullOrWhiteSpace(assetGuid) || string.IsNullOrWhiteSpace(beat.NodeId)
            ? string.Empty
            : $"{ChatScenarioLocalizationSync.GraphKeyPrefix}{assetGuid}/{beat.NodeId}";

        if (beat.Line != null
            && !string.IsNullOrWhiteSpace(beat.Line.SourceText)
            && !string.Equals(
                beat.Line.LocalizationKey,
                nodePrefix + "/line",
                StringComparison.Ordinal))
        {
            return true;
        }

        ChatBranch branch = beat.Branch;
        if (branch == null)
            return false;

        if (branch.IsChoice)
        {
            IReadOnlyList<ChatChoice> choices = branch.Choices;
            for (int i = 0; i < choices.Count; i++)
            {
                ChatChoice choice = choices[i];
                if (choice != null
                    && !string.IsNullOrWhiteSpace(choice.SourceText)
                    && (string.IsNullOrWhiteSpace(choice.LocalizationId)
                        || !string.Equals(
                            choice.LocalizationKey,
                            $"{nodePrefix}/choice/{choice.LocalizationId}",
                            StringComparison.Ordinal)))
                {
                    return true;
                }
            }
        }

        if (!branch.IsTextAnswer || branch.TextAnswer == null)
            return false;

        ChatTextAnswer textAnswer = branch.TextAnswer;
        if (!string.IsNullOrWhiteSpace(textAnswer.SourceSuffixText)
            && !string.Equals(
                textAnswer.SuffixLocalizationKey,
                nodePrefix + "/text-answer/suffix",
                StringComparison.Ordinal))
        {
            return true;
        }

        IReadOnlyList<ChatAcceptedAnswer> answers = textAnswer.AcceptedAnswers;
        for (int i = 0; i < answers.Count; i++)
        {
            ChatAcceptedAnswer answer = answers[i];
            if (answer != null
                && !string.IsNullOrWhiteSpace(answer.SourceText)
                && (string.IsNullOrWhiteSpace(answer.AnswerId)
                    || !string.Equals(
                        answer.LocalizationKey,
                        $"{nodePrefix}/text-answer/accepted/{answer.AnswerId}",
                        StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private void ShowTranslationInspector(ChatBeat beat)
    {
        inspectorPanel.Add(new Label($"노드 번역 · {graphEditLocaleCode}")
        {
            style =
            {
                unityFontStyleAndWeight = FontStyle.Bold,
                marginTop = 4f,
                marginBottom = 6f,
                marginLeft = 2f,
                color = WindowTextColor
            }
        });
        inspectorPanel.Add(new HelpBox(
            "한국어 원문과 그래프 구조는 읽기 전용입니다. 원문이나 분기를 바꾸려면 그래프 편집 언어를 ko로 전환하세요. 빈 번역은 런타임에서 한국어로 폴백합니다.",
            HelpBoxMessageType.Info));

        int fieldCount = 0;

        if (!beat.IsEndNode && beat.Line != null)
        {
            fieldCount += AddTranslationField(
                beat,
                "대사",
                beat.Line.SourceText,
                beat.Line.LocalizationKey);
        }

        ChatBranch branch = !beat.IsEndNode ? beat.Branch : null;
        if (branch != null && branch.IsChoice)
        {
            IReadOnlyList<ChatChoice> choices = branch.Choices;
            for (int i = 0; i < choices.Count; i++)
            {
                ChatChoice choice = choices[i];
                if (choice == null)
                    continue;

                fieldCount += AddTranslationField(
                    beat,
                    $"선택지 {i + 1}",
                    choice.SourceText,
                    choice.LocalizationKey);
            }
        }

        if (branch != null && branch.IsTextAnswer && branch.TextAnswer != null)
        {
            ChatTextAnswer textAnswer = branch.TextAnswer;
            fieldCount += AddTranslationField(
                beat,
                "TextAnswer 접미사",
                textAnswer.SourceSuffixText,
                textAnswer.SuffixLocalizationKey);

            IReadOnlyList<ChatAcceptedAnswer> answers = textAnswer.AcceptedAnswers;
            for (int i = 0; i < answers.Count; i++)
            {
                ChatAcceptedAnswer answer = answers[i];
                if (answer == null)
                    continue;

                fieldCount += AddTranslationField(
                    beat,
                    $"TextAnswer 정답 {i + 1}",
                    answer.SourceText,
                    answer.LocalizationKey);
            }
        }

        if (fieldCount == 0)
        {
            inspectorPanel.Add(new HelpBox(
                "이 노드에는 현재 번역할 텍스트가 없습니다.",
                HelpBoxMessageType.Info));
        }

        ApplyInspectorTheme();
    }

    private int AddTranslationField(ChatBeat beat, string role, string sourceText, string localizationKey)
    {
        if (string.IsNullOrWhiteSpace(sourceText))
            return 0;

        var section = new VisualElement
        {
            style =
            {
                marginTop = 8f,
                marginBottom = 2f,
                paddingLeft = 5f,
                paddingRight = 5f,
                paddingTop = 5f,
                paddingBottom = 6f,
                borderLeftWidth = 1f,
                borderRightWidth = 1f,
                borderTopWidth = 1f,
                borderBottomWidth = 1f,
                borderLeftColor = BorderColor,
                borderRightColor = BorderColor,
                borderTopColor = BorderColor,
                borderBottomColor = BorderColor,
                backgroundColor = SectionBackgroundColor
            }
        };
        section.Add(new Label(role)
        {
            tooltip = localizationKey,
            style =
            {
                unityFontStyleAndWeight = FontStyle.Bold,
                marginBottom = 3f,
                color = WindowTextColor
            }
        });

        var sourceField = new TextField("한국어 원문")
        {
            multiline = true,
            isReadOnly = true,
            value = sourceText
        };
        section.Add(sourceField);

        string localeCode = graphEditLocaleCode;
        ChatScenarioLocalizationValueResult valueResult =
            ChatScenarioLocalizationSync.GetLocaleValue(localizationKey, localeCode);
        var translationField = new TextField($"{localeCode} 번역")
        {
            multiline = true,
            isDelayed = true,
            value = valueResult.ExactValue
        };
        translationField.AddToClassList("chat-translation-field");
        section.Add(translationField);

        var stateLabel = new Label
        {
            style =
            {
                marginTop = 2f,
                fontSize = 10f,
                whiteSpace = WhiteSpace.Normal,
                color = MutedTextColor
            }
        };
        section.Add(stateLabel);

        if (!valueResult.Success)
        {
            translationField.SetEnabled(false);
            stateLabel.text = string.IsNullOrWhiteSpace(valueResult.Error)
                ? "ChatText 번역 엔트리를 찾을 수 없습니다."
                : valueResult.Error;
            stateLabel.style.color = new Color(1f, 0.38f, 0.32f);
        }
        else
        {
            UpdateTranslationStateLabel(stateLabel, valueResult.ExactValue);
            translationField.RegisterValueChangedCallback(evt =>
            {
                if (!ChatScenarioLocalizationSync.TrySetLocaleValue(
                        localizationKey,
                        localeCode,
                        evt.newValue,
                        out string error))
                {
                    stateLabel.text = error;
                    stateLabel.style.color = new Color(1f, 0.38f, 0.32f);
                    return;
                }

                UpdateTranslationStateLabel(stateLabel, evt.newValue);
                graphView?.RefreshNodeView(beat);
            });
        }

        inspectorPanel.Add(section);
        return 1;
    }

    private static void UpdateTranslationStateLabel(Label label, string value)
    {
        if (label == null)
            return;

        bool translated = !string.IsNullOrWhiteSpace(value);
        label.text = translated ? "번역됨" : "미번역 · 런타임에서는 한국어 원문 사용";
        label.style.color = translated
            ? MutedTextColor
            : new Color(1f, 0.68f, 0.2f);
    }

    private static bool IsKoreanLocale(string localeCode)
    {
        return string.Equals(localeCode, KoreanLocaleCode, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(localeCode)
                && localeCode.StartsWith(KoreanLocaleCode + "-", StringComparison.OrdinalIgnoreCase));
    }

    private void AddInspectorPropertyField(SerializedProperty property, string label)
    {
        if (property == null || inspectorPanel == null)
            return;

        PropertyField field = new PropertyField(property, label);
        field.RegisterCallback<FocusOutEvent>(OnInspectorPropertyFocusOut, TrickleDown.TrickleDown);
        field.RegisterCallback<SerializedPropertyChangeEvent>(OnInspectorPropertyChanged);

        inspectorPanel.Add(field);
    }

    private void ApplyInspectorTheme()
    {
        if (inspectorPanel == null)
            return;

        inspectorPanel.style.backgroundColor = InspectorBackgroundColor;
        inspectorPanel.style.color = WindowTextColor;

        inspectorPanel.Query<Label>().ForEach(label => label.style.color = WindowTextColor);
        inspectorPanel.schedule.Execute(() =>
        {
            if (inspectorPanel == null)
                return;

            inspectorPanel.Query<Label>().ForEach(label => label.style.color = WindowTextColor);
            inspectorPanel.Query<Foldout>().ForEach(foldout => foldout.style.color = WindowTextColor);
            inspectorPanel.Query<PropertyField>().ForEach(field => field.style.color = WindowTextColor);
            inspectorPanel.Query<Foldout>().ForEach(ApplyFoldoutTheme);
            inspectorPanel.Query<PropertyField>().ForEach(ApplyPropertyFieldTheme);
            inspectorPanel.Query<VisualElement>(className: BaseFieldLabelClass).ForEach(ApplyBaseFieldLabelTheme);
            inspectorPanel.Query<VisualElement>(className: BaseFieldInputClass).ForEach(ApplyBaseFieldInputTheme);
            inspectorPanel.Query<VisualElement>(className: TextInputClass).ForEach(ApplyBaseFieldInputTheme);
            inspectorPanel.Query<VisualElement>(className: ObjectFieldDisplayClass).ForEach(ApplyBaseFieldInputTheme);
            inspectorPanel.Query<Label>(className: ObjectFieldTextClass).ForEach(label => label.style.color = WindowTextColor);
            inspectorPanel.Query<HelpBox>().ForEach(ApplyHelpBoxTheme);
            inspectorPanel.Query<Label>(className: HelpBoxLabelClass).ForEach(label => label.style.color = WindowTextColor);
        }).ExecuteLater(0);
    }

    private static void ApplyBaseFieldLabelTheme(VisualElement label)
    {
        label.style.color = WindowTextColor;
    }

    private static void ApplyPropertyFieldTheme(PropertyField field)
    {
        field.style.backgroundColor = SectionBackgroundColor;
        field.style.borderTopColor = BorderColor;
        field.style.borderRightColor = BorderColor;
        field.style.borderBottomColor = BorderColor;
        field.style.borderLeftColor = BorderColor;
    }

    private static void ApplyFoldoutTheme(Foldout foldout)
    {
        foldout.style.backgroundColor = SectionBackgroundColor;
        foldout.style.borderTopColor = BorderColor;
        foldout.style.borderRightColor = BorderColor;
        foldout.style.borderBottomColor = BorderColor;
        foldout.style.borderLeftColor = BorderColor;
        foldout.style.color = WindowTextColor;
    }

    private static void ApplyBaseFieldInputTheme(VisualElement input)
    {
        input.style.backgroundColor = InputBackgroundColor;
        input.style.borderTopColor = InputBorderColor;
        input.style.borderRightColor = InputBorderColor;
        input.style.borderBottomColor = InputBorderColor;
        input.style.borderLeftColor = InputBorderColor;
        input.style.color = WindowTextColor;
    }

    private static void ApplyHelpBoxTheme(HelpBox helpBox)
    {
        helpBox.style.backgroundColor = HelpBoxBackgroundColor;
        helpBox.style.color = WindowTextColor;
        helpBox.style.borderTopColor = InputBorderColor;
        helpBox.style.borderRightColor = InputBorderColor;
        helpBox.style.borderBottomColor = InputBorderColor;
        helpBox.style.borderLeftColor = InputBorderColor;
    }

    private void OnInspectorPropertyChanged(SerializedPropertyChangeEvent evt)
    {
        QueueNodeVisualRefresh();
        QueueStructureRefresh();
        QueueLocalizationSync();
    }

    private void OnInspectorPropertyFocusOut(FocusOutEvent evt)
    {
        QueueNodeVisualRefresh();
        QueueStructureRefresh();
        QueueLocalizationSync();
    }

    private void HandleBranchKindChanged()
    {
        QueueNodeVisualRefresh();
        QueueStructureRefresh();
        QueueLocalizationSync();
    }

    private void HandleUndoRedo()
    {
        if (scenario != null && scenario.GetNode(selectedNodeId) == null)
            selectedNodeId = null;

        if (graphView != null)
        {
            graphView.Populate(scenario);
            graphView.SetPreviewLocaleCode(graphEditLocaleCode);

            if (!string.IsNullOrEmpty(selectedNodeId))
                graphView.SelectNodeById(selectedNodeId);
        }

        ShowNodeInspector(scenario != null ? scenario.GetNode(selectedNodeId) : null);
        QueueLocalizationSync();
    }

    private void QueueNodeVisualRefresh()
    {
        if (nodeVisualRefreshQueued || scenario == null || string.IsNullOrEmpty(selectedNodeId))
            return;

        nodeVisualRefreshQueued = true;
        EditorApplication.delayCall += RefreshSelectedNodeVisual;
    }

    private void QueueStructureRefresh()
    {
        if (structureRefreshQueued || scenario == null || string.IsNullOrEmpty(selectedNodeId))
            return;

        structureRefreshQueued = true;
        EditorApplication.delayCall += RefreshGraphIfSelectedNodeStructureChanged;
    }

    private void RefreshGraphIfSelectedNodeStructureChanged()
    {
        structureRefreshQueued = false;

        if (scenario == null || graphView == null || string.IsNullOrEmpty(selectedNodeId))
            return;

        ChatBeat selectedBeat = scenario.GetNode(selectedNodeId);

        if (selectedBeat == null)
        {
            graphView.Populate(scenario);
            ShowNodeInspector(null);
            return;
        }

        string newSignature = BuildStructureSignature(selectedBeat);

        if (newSignature == selectedNodeStructureSignature)
            return;

        graphView.Populate(scenario);
        graphView.SelectNodeById(selectedNodeId);
        ShowNodeInspector(selectedBeat);
    }

    private void RefreshSelectedNodeVisual()
    {
        nodeVisualRefreshQueued = false;

        if (scenario == null || graphView == null || string.IsNullOrEmpty(selectedNodeId))
            return;

        ChatBeat selectedBeat = scenario.GetNode(selectedNodeId);

        if (selectedBeat == null)
            return;

        graphView.RefreshNodeView(selectedBeat);
    }

    private static string BuildStructureSignature(ChatBeat beat)
    {
        if (beat == null)
            return string.Empty;

        if (beat.IsEndNode)
            return "end";

        if (beat.IsMonologueNode)
            return "monologue";

        ChatBranch branch = beat.Branch;

        if (branch == null || !branch.HasConfiguredData)
            return "dialogue:no-branch";

        var signature = new System.Text.StringBuilder();
        signature.Append("branch:");
        signature.Append((int)branch.Kind);
        signature.Append('|');
        signature.Append(branch.Delay);
        signature.Append('|');
        signature.Append(branch.Choices.Count);

        if (branch.IsChoice)
        {
            for (int i = 0; i < branch.Choices.Count; i++)
            {
                signature.Append('|');
                ChatChoice choice = branch.Choices[i];

                if (choice == null)
                {
                    signature.Append("null");
                    continue;
                }

                signature.Append(choice.HasConditions ? 'c' : 'b');
            }
        }
        else if (branch.IsPictureSubmission)
        {
            signature.Append("|pics:");
            signature.Append(branch.PictureRoutes.Count);

            for (int i = 0; i < branch.PictureRoutes.Count; i++)
            {
                signature.Append('|');
                ChatPictureSubmissionRoute route = branch.PictureRoutes[i];

                if (route == null)
                {
                    signature.Append("null");
                    continue;
                }

                signature.Append(route.Picture != null ? route.Picture.name : "(none)");
            }
        }
        else if (branch.IsOrgChartSubmission)
        {
            signature.Append("|org");
        }

        return signature.ToString();
    }

    private void Save()
    {
        if (scenario == null)
            return;

        CommitFocusedTranslationField();
        localizationSyncQueued = false;
        ChatScenarioLocalizationSyncResult result = ChatScenarioLocalizationSync.SyncScenario(scenario, true);
        UpdateLocalizationStatus(result);
        EditorUtility.SetDirty(scenario);
        AssetDatabase.SaveAssets();
        RefreshTranslationEditingUI();
    }

    private void CommitFocusedTranslationField()
    {
        VisualElement focusedElement = rootVisualElement?.focusController?.focusedElement as VisualElement;
        TextField focusedTextField = focusedElement as TextField
            ?? focusedElement?.GetFirstAncestorOfType<TextField>();

        if (focusedTextField != null
            && focusedTextField.ClassListContains("chat-translation-field")
            && !string.Equals(focusedTextField.value, focusedTextField.text, StringComparison.Ordinal))
        {
            // isDelayed 입력도 Ctrl+S 시점에는 동기적으로 table asset에 반영한다.
            focusedTextField.value = focusedTextField.text;
        }

        focusedTextField?.Blur();
    }

    private void HandleWindowKeyDown(KeyDownEvent evt)
    {
        if ((!evt.ctrlKey && !evt.commandKey) || evt.keyCode != KeyCode.S)
            return;

        Save();
        evt.StopImmediatePropagation();
    }

    private void QueueLocalizationSync()
    {
        if (scenario == null)
            return;

        localizationSyncQueued = true;
        localizationSyncDueAt = EditorApplication.timeSinceStartup + LocalizationSyncDelaySeconds;

        if (localizationStatusLabel != null)
        {
            localizationStatusLabel.text = "ChatText: 변경 대기";
            localizationStatusLabel.style.color = MutedTextColor;
        }
    }

    private void HandleEditorUpdate()
    {
        if (!localizationSyncQueued || EditorApplication.timeSinceStartup < localizationSyncDueAt)
            return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        ChatScenarioLocalizationSyncResult result = FlushLocalizationSync(false);
        if (result != null && !IsKoreanLocale(graphEditLocaleCode))
            RefreshTranslationEditingUI();
    }

    private ChatScenarioLocalizationSyncResult FlushLocalizationSync(bool refreshAddressables)
    {
        localizationSyncQueued = false;

        if (scenario == null)
            return null;

        ChatScenarioLocalizationSyncResult result = ChatScenarioLocalizationSync.SyncScenario(
            scenario,
            refreshAddressables);
        UpdateLocalizationStatus(result);
        return result;
    }

    private void SyncCurrentAndSave()
    {
        ChatScenarioLocalizationSyncResult result = FlushLocalizationSync(true);
        AssetDatabase.SaveAssets();
        RefreshTranslationEditingUI();
        ShowNotification(new GUIContent(result != null && result.Success
            ? "현재 그래프와 ChatText를 동기화했습니다."
            : $"ChatText 동기화 오류 {result?.ErrorCount ?? 1}개"));
    }

    private void SyncAllAndSave()
    {
        localizationSyncQueued = false;
        ChatScenarioLocalizationSyncResult result = ChatScenarioLocalizationSync.SyncAll(true);
        AssetDatabase.SaveAssets();
        UpdateLocalizationStatus(result);
        RefreshTranslationEditingUI();
        ShowNotification(new GUIContent(result.Success
            ? $"ChatText {result.ReferencedKeyCount}개 동기화 완료"
            : $"ChatText 동기화 오류 {result.ErrorCount}개"));
    }

    private void RefreshTranslationEditingUI()
    {
        graphView?.SetPreviewLocaleCode(graphEditLocaleCode);

        if (!IsKoreanLocale(graphEditLocaleCode))
            ShowNodeInspector(scenario != null ? scenario.GetNode(selectedNodeId) : null);
    }

    private void CleanupOrphans()
    {
        ChatScenarioLocalizationSyncResult status = ChatScenarioLocalizationSync.GetProjectStatus();
        UpdateLocalizationStatus(status);

        if (!status.Success)
        {
            ShowNotification(new GUIContent($"그래프 참조 오류 {status.ErrorCount}개를 먼저 해결하세요."));
            return;
        }

        if (status.OrphanCount <= 0)
        {
            ShowNotification(new GUIContent("정리할 graph/ 고아 엔트리가 없습니다."));
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "ChatText 고아 엔트리 정리",
            $"현재 그래프에서 더 이상 참조하지 않는 graph/ 엔트리 {status.OrphanCount}개를 삭제합니다.\n"
                + "번역도 함께 삭제되며 되돌릴 수 없습니다.",
            "삭제",
            "취소");

        if (!confirmed)
            return;

        ChatScenarioLocalizationSyncResult result = ChatScenarioLocalizationSync.CleanupOrphans(true);
        UpdateLocalizationStatus(result);
        ShowNotification(new GUIContent(result.Success
            ? $"고아 엔트리 {result.RemovedOrphanCount}개를 삭제했습니다."
            : $"고아 엔트리 정리 오류 {result.ErrorCount}개"));
    }

    private void UpdateLocalizationStatus(ChatScenarioLocalizationSyncResult result)
    {
        if (result == null)
            return;

        lastLocalizationSyncResult = result;

        if (localizationStatusLabel == null)
            return;

        localizationStatusLabel.text = result.ErrorCount > 0
            ? $"ChatText: {result.ReferencedKeyCount} | 고아 {result.OrphanCount} | 오류 {result.ErrorCount}"
            : $"ChatText: {result.ReferencedKeyCount} | 고아 {result.OrphanCount}";
        localizationStatusLabel.style.color = result.ErrorCount > 0
            ? new Color(1f, 0.38f, 0.32f)
            : result.OrphanCount > 0
                ? new Color(1f, 0.68f, 0.2f)
                : WindowTextColor;
        localizationStatusLabel.tooltip = result.ErrorCount > 0
            ? string.Join("\n", result.Errors)
            : "ChatText 그래프 참조 키와 고아 엔트리 수";
    }

    // 기존 자산이나 새 노드에 ID가 비어 있으면 GUID를 할당하고, 위치가 비어 있으면 그리드로 자동 배치한다.
    private void EnsureNodeIds()
    {
        if (scenario == null)
            return;

        List<ChatBeat> beats = scenario.Editor_Beats;
        bool changed = false;
        int autoLayoutIndex = 0;

        for (int i = 0; i < beats.Count; i++)
        {
            ChatBeat beat = beats[i];

            if (beat == null)
                continue;

            if (string.IsNullOrEmpty(beat.NodeId))
            {
                beat.Editor_SetNodeId(Guid.NewGuid().ToString("N"));
                changed = true;
            }

            if (beat.EditorPosition == Vector2.zero)
            {
                int column = autoLayoutIndex % 4;
                int row = autoLayoutIndex / 4;
                beat.Editor_SetEditorPosition(new Vector2(60f + column * 280f, 60f + row * 220f));
                changed = true;
            }

            if (beat.Editor_EnsureBranchMigrated())
                changed = true;

            autoLayoutIndex++;
        }

        if (changed)
            EditorUtility.SetDirty(scenario);
    }
}
#endif
