using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[ExecuteAlways]
[DisallowMultipleComponent]
public class ProgramBrowserDarkChrome : MonoBehaviour
{
    [SerializeField] private TMP_InputField addressInput = null;
    [SerializeField] private TMP_InputField serverIpInput = null;
    [SerializeField] private TMP_InputField serverIpInput02 = null;
    [SerializeField] private TMP_InputField serverIpInput03 = null;
    [SerializeField] private TMP_InputField serverIpInput04 = null;
    [SerializeField] private Button handshakeButton = null;
    [SerializeField] private TMP_Text statusText = null;
    [SerializeField] private RectTransform cliRoot = null;
    [SerializeField] private TMP_Text cliOutputText = null;
    [SerializeField] private TMP_InputField cliInput = null;

    private static readonly Color DeadPanelAlt = new Color(0.085f, 0.095f, 0.085f, 1f);
    private static readonly Color DustButton = new Color(0.22f, 0.24f, 0.21f, 1f);
    private static readonly Color MossText = new Color(0.63f, 0.74f, 0.63f, 1f);
    private static readonly Color WarningText = new Color(0.86f, 0.73f, 0.43f, 1f);
    private static readonly Color DeadText = new Color(0.56f, 0.61f, 0.55f, 1f);
    private const int MaxCliLogLines = 32;
    private const int MaxCliCommandHistory = 32;
    private const string CliErrorColor = "#D56A5D";
    private const string ConnectUsageText = "USAGE: connect domain";
    private const string ConnectDarkUsageText = "USAGE: connect server-ip domain";
    private const string ConnectExampleText = "EXAMPLE: connect nineocto.com";
    private const string ConnectDarkExampleText = "EXAMPLE: connect 172.31.9.44 deaddrop.mos";

    private ProgramBrowserDarkController browser;
    private readonly List<string> cliLogLines = new List<string>();
    private readonly List<string> cliCommandHistory = new List<string>();
    private int cliHistoryIndex = -1;
    private Coroutine connectRoutine;

    private void Awake()
    {
        ApplyDarkChrome();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
            ApplyDarkChrome();
    }

    private void Update()
    {
        if (!Application.isPlaying)
            return;

        if (HandleCliHistoryNavigation())
            return;

        if (!Input.GetKeyDown(KeyCode.Tab))
            return;

        TMPInputFieldImeSupport.CommitActiveComposition();

        TMP_InputField current = GetFocusedServerIpInput();
        if (current == null)
            return;

        bool backwards = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        TMP_InputField target = backwards
            ? GetPreviousServerIpInput(current)
            : GetNextServerIpInput(current);

        if (target == null)
            return;

        target.Select();
        target.ActivateInputField();
    }

    private void ApplyDarkChrome()
    {
        browser = GetComponent<ProgramBrowserDarkController>();

        CacheReferences();
        HideRetiredBrowserControls();
        EnsureRoutingConsole();
        EnsureCliConsole();
        if (Application.isPlaying)
        {
            BindControls();
            RefreshStatus(browser != null ? browser.RoutingStatus : "ROUTER READY");
            if (cliOutputText != null && cliLogLines.Count == 0)
                AppendCliLog("ROUTER READY");
        }
    }

    private void OnDestroy()
    {
        if (handshakeButton != null)
            handshakeButton.onClick.RemoveListener(Handshake);

        if (cliInput != null)
            cliInput.onSubmit.RemoveListener(HandleCliSubmit);

        if (connectRoutine != null)
        {
            StopCoroutine(connectRoutine);
            connectRoutine = null;
        }

        RemoveRouteInputListeners();

        if (browser != null)
            browser.RoutingStatusChanged -= HandleRoutingStatusChanged;
    }

    private void CacheReferences()
    {
        Transform scope = transform;

        if (addressInput == null)
            addressInput = FindComponentInChildrenByName<TMP_InputField>(scope, "InputField");

        TMPInputFieldImeSupport.Ensure(addressInput);

        if (statusText == null)
            statusText = FindComponentInChildrenByName<TMP_Text>(scope, "DarkRoutingStatus");

        if (cliRoot == null)
            cliRoot = FindRectTransformByName(scope, "DarkCliConsole");

        if (cliOutputText == null)
            cliOutputText = FindComponentInChildrenByName<TMP_Text>(scope, "DarkCliOutput");

        if (cliInput == null)
            cliInput = FindComponentInChildrenByName<TMP_InputField>(scope, "DarkCliInput");

        if (serverIpInput == null)
            serverIpInput = FindComponentInChildrenByName<TMP_InputField>(scope, "ServerIpInput01");

        if (serverIpInput == null)
            serverIpInput = FindComponentInChildrenByName<TMP_InputField>(scope, "ServerIpInput");

        if (serverIpInput02 == null)
            serverIpInput02 = FindComponentInChildrenByName<TMP_InputField>(scope, "ServerIpInput02");

        if (serverIpInput03 == null)
            serverIpInput03 = FindComponentInChildrenByName<TMP_InputField>(scope, "ServerIpInput03");

        if (serverIpInput04 == null)
            serverIpInput04 = FindComponentInChildrenByName<TMP_InputField>(scope, "ServerIpInput04");
    }

    private void BindControls()
    {
        if (handshakeButton != null)
        {
            handshakeButton.onClick.RemoveListener(Handshake);
            handshakeButton.onClick.AddListener(Handshake);
        }

        if (cliInput != null)
        {
            cliInput.onSubmit.RemoveListener(HandleCliSubmit);
            cliInput.onSubmit.AddListener(HandleCliSubmit);
        }

        RemoveRouteInputListeners();
        AddRouteInputListeners();

        if (browser != null)
        {
            browser.RoutingStatusChanged -= HandleRoutingStatusChanged;
            browser.RoutingStatusChanged += HandleRoutingStatusChanged;
        }
    }

    private void AddRouteInputListeners()
    {
        if (serverIpInput != null)
        {
            serverIpInput.onValueChanged.AddListener(HandleServerIpInput01Changed);
            serverIpInput.onSelect.AddListener(HandleServerIpInput01Selected);
            serverIpInput.onDeselect.AddListener(HandleServerIpInput01Deselected);
        }

        if (serverIpInput02 != null)
        {
            serverIpInput02.onValueChanged.AddListener(HandleServerIpInput02Changed);
            serverIpInput02.onSelect.AddListener(HandleServerIpInput02Selected);
            serverIpInput02.onDeselect.AddListener(HandleServerIpInput02Deselected);
        }

        if (serverIpInput03 != null)
        {
            serverIpInput03.onValueChanged.AddListener(HandleServerIpInput03Changed);
            serverIpInput03.onSelect.AddListener(HandleServerIpInput03Selected);
            serverIpInput03.onDeselect.AddListener(HandleServerIpInput03Deselected);
        }

        if (serverIpInput04 != null)
        {
            serverIpInput04.onValueChanged.AddListener(HandleServerIpInput04Changed);
            serverIpInput04.onSelect.AddListener(HandleServerIpInput04Selected);
            serverIpInput04.onDeselect.AddListener(HandleServerIpInput04Deselected);
        }
    }

    private void RemoveRouteInputListeners()
    {
        if (serverIpInput != null)
        {
            serverIpInput.onValueChanged.RemoveListener(HandleServerIpInput01Changed);
            serverIpInput.onSelect.RemoveListener(HandleServerIpInput01Selected);
            serverIpInput.onDeselect.RemoveListener(HandleServerIpInput01Deselected);
        }

        if (serverIpInput02 != null)
        {
            serverIpInput02.onValueChanged.RemoveListener(HandleServerIpInput02Changed);
            serverIpInput02.onSelect.RemoveListener(HandleServerIpInput02Selected);
            serverIpInput02.onDeselect.RemoveListener(HandleServerIpInput02Deselected);
        }

        if (serverIpInput03 != null)
        {
            serverIpInput03.onValueChanged.RemoveListener(HandleServerIpInput03Changed);
            serverIpInput03.onSelect.RemoveListener(HandleServerIpInput03Selected);
            serverIpInput03.onDeselect.RemoveListener(HandleServerIpInput03Deselected);
        }

        if (serverIpInput04 != null)
        {
            serverIpInput04.onValueChanged.RemoveListener(HandleServerIpInput04Changed);
            serverIpInput04.onSelect.RemoveListener(HandleServerIpInput04Selected);
            serverIpInput04.onDeselect.RemoveListener(HandleServerIpInput04Deselected);
        }
    }

    private void Handshake()
    {
        if (browser == null)
            return;

        string address = addressInput != null ? addressInput.text : string.Empty;
        string serverIp = BuildServerIp();
        browser.NavigateToWithServerIp(address, serverIp);
    }

    private void HandleCliSubmit(string command)
    {
        ExecuteCliCommand(command);
    }

    private void ExecuteCliCommand(string command)
    {
        if (browser == null || cliInput == null)
            return;

        string trimmedCommand = command != null ? command.Trim() : string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedCommand))
        {
            ClearAndFocusCliInput();
            return;
        }

        AppendCliLog($"> {trimmedCommand}");
        AddCliCommandHistory(trimmedCommand);

        string[] tokens = trimmedCommand.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length > 0
            && string.Equals(tokens[0], "connect", StringComparison.OrdinalIgnoreCase)
            && tokens.Length != 2
            && tokens.Length != 3)
        {
            AppendCliError("BAD CONNECT SYNTAX");
            AppendConnectUsage();
            ClearAndFocusCliInput();
            return;
        }

        if (!string.Equals(tokens[0], "connect", StringComparison.OrdinalIgnoreCase)
            || (tokens.Length != 2 && tokens.Length != 3))
        {
            AppendCliError("BAD COMMAND");
            ClearAndFocusCliInput();
            return;
        }

        if (connectRoutine != null)
            StopCoroutine(connectRoutine);

        connectRoutine = tokens.Length == 2
            ? StartCoroutine(ConnectWithCliFeedback(tokens[1], string.Empty))
            : StartCoroutine(ConnectWithCliFeedback(tokens[2], tokens[1]));
        ClearAndFocusCliInput();
    }

    private IEnumerator ConnectWithCliFeedback(string domain, string serverIp)
    {
        bool willConnect = browser.PreviewServerIpRoute(domain, serverIp, out string previewStatus);

        AppendCliLog("PRECHECK ROUTE TABLE");
        yield return new WaitForSeconds(willConnect ? 0.25f : 0.12f);

        AppendCliLog($"RESOLVING HOST {domain}");
        yield return new WaitForSeconds(willConnect ? 0.35f : 0.16f);

        if (IsHostFailureStatus(previewStatus))
        {
            AppendCliError(previewStatus);
            AppendCliLog("CONNECTION CLOSED");
            connectRoutine = null;
            yield break;
        }

        if (willConnect && string.IsNullOrWhiteSpace(serverIp))
        {
            AppendCliLog("OPENING PUBLIC ROUTE");
            yield return new WaitForSeconds(0.25f);

            AppendCliLog("MOUNTING REMOTE PAGE");
            yield return new WaitForSeconds(0.25f);

            int publicLogCountBeforeRoute = cliLogLines.Count;
            browser.NavigateToWithServerIp(domain, string.Empty);
            if (cliLogLines.Count == publicLogCountBeforeRoute)
                AppendCliStatus(browser.RoutingStatus);

            connectRoutine = null;
            yield break;
        }

        AppendCliLog("REQUESTING SERVER KEY");
        yield return new WaitForSeconds(willConnect ? 0.3f : 0.14f);

        if (IsServerIpRequiredStatus(previewStatus))
        {
            AppendCliError(previewStatus);
            AppendCliLog("CONNECTION CLOSED");
            connectRoutine = null;
            yield break;
        }

        AppendCliLog($"OPENING ROUTE {serverIp}");
        yield return new WaitForSeconds(willConnect ? 0.45f : 0.18f);

        AppendCliLog("NEGOTIATING HANDSHAKE");
        yield return new WaitForSeconds(willConnect ? 0.4f : 0.16f);

        AppendCliLog("VERIFYING SERVER KEY");
        yield return new WaitForSeconds(willConnect ? 0.55f : 0.18f);

        if (!willConnect)
        {
            AppendCliError(previewStatus);
            AppendCliLog("CONNECTION CLOSED");
            connectRoutine = null;
            yield break;
        }

        AppendCliLog("AUTHORIZING DOMAIN");
        yield return new WaitForSeconds(0.35f);

        AppendCliLog("HANDSHAKE ACCEPTED");
        yield return new WaitForSeconds(0.45f);

        AppendCliLog("MOUNTING REMOTE PAGE");
        yield return new WaitForSeconds(0.35f);

        int logCountBeforeRoute = cliLogLines.Count;
        browser.NavigateToWithServerIp(domain, serverIp);
        if (cliLogLines.Count == logCountBeforeRoute)
            AppendCliStatus(browser.RoutingStatus);

        connectRoutine = null;
    }

    private void AppendConnectUsage()
    {
        AppendCliLog(ConnectUsageText);
        AppendCliLog(ConnectDarkUsageText);
        AppendCliLog(ConnectExampleText);
        AppendCliLog(ConnectDarkExampleText);
    }

    private void ClearAndFocusCliInput()
    {
        if (cliInput == null)
            return;

        cliInput.SetTextWithoutNotify(string.Empty);
        cliHistoryIndex = -1;
        cliInput.ActivateInputField();
    }

    private bool HandleCliHistoryNavigation()
    {
        if (cliInput == null || EventSystem.current == null)
            return false;

        if (EventSystem.current.currentSelectedGameObject != cliInput.gameObject)
            return false;

        if (Input.GetKeyDown(KeyCode.UpArrow))
        {
            RestorePreviousCliCommand();
            return true;
        }

        if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            RestoreNextCliCommand();
            return true;
        }

        return false;
    }

    private void AddCliCommandHistory(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return;

        if (cliCommandHistory.Count > 0
            && string.Equals(cliCommandHistory[cliCommandHistory.Count - 1], command, StringComparison.Ordinal))
        {
            cliHistoryIndex = -1;
            return;
        }

        cliCommandHistory.Add(command);
        while (cliCommandHistory.Count > MaxCliCommandHistory)
            cliCommandHistory.RemoveAt(0);

        cliHistoryIndex = -1;
    }

    private void RestorePreviousCliCommand()
    {
        if (cliCommandHistory.Count == 0)
            return;

        cliHistoryIndex = cliHistoryIndex < 0
            ? cliCommandHistory.Count - 1
            : Mathf.Max(0, cliHistoryIndex - 1);

        SetCliInputText(cliCommandHistory[cliHistoryIndex]);
    }

    private void RestoreNextCliCommand()
    {
        if (cliCommandHistory.Count == 0 || cliHistoryIndex < 0)
            return;

        if (cliHistoryIndex >= cliCommandHistory.Count - 1)
        {
            cliHistoryIndex = -1;
            SetCliInputText(string.Empty);
            return;
        }

        cliHistoryIndex++;
        SetCliInputText(cliCommandHistory[cliHistoryIndex]);
    }

    private void SetCliInputText(string text)
    {
        if (cliInput == null)
            return;

        cliInput.SetTextWithoutNotify(text);
        cliInput.caretPosition = !string.IsNullOrEmpty(text) ? text.Length : 0;
        cliInput.ActivateInputField();
    }

    private void HandleServerIpInput01Changed(string value)
    {
        HandleServerIpSegmentChanged(serverIpInput, serverIpInput02, value);
    }

    private void HandleServerIpInput02Changed(string value)
    {
        HandleServerIpSegmentChanged(serverIpInput02, serverIpInput03, value);
    }

    private void HandleServerIpInput03Changed(string value)
    {
        HandleServerIpSegmentChanged(serverIpInput03, serverIpInput04, value);
    }

    private void HandleServerIpInput04Changed(string value)
    {
        HandleServerIpSegmentChanged(serverIpInput04, null, value);
    }

    private void HandleServerIpInput01Selected(string _)
    {
        SetPlaceholderVisible(serverIpInput, false);
    }

    private void HandleServerIpInput02Selected(string _)
    {
        SetPlaceholderVisible(serverIpInput02, false);
    }

    private void HandleServerIpInput03Selected(string _)
    {
        SetPlaceholderVisible(serverIpInput03, false);
    }

    private void HandleServerIpInput04Selected(string _)
    {
        SetPlaceholderVisible(serverIpInput04, false);
    }

    private void HandleServerIpInput01Deselected(string _)
    {
        RestorePlaceholderIfEmpty(serverIpInput);
    }

    private void HandleServerIpInput02Deselected(string _)
    {
        RestorePlaceholderIfEmpty(serverIpInput02);
    }

    private void HandleServerIpInput03Deselected(string _)
    {
        RestorePlaceholderIfEmpty(serverIpInput03);
    }

    private void HandleServerIpInput04Deselected(string _)
    {
        RestorePlaceholderIfEmpty(serverIpInput04);
    }

    private void HandleServerIpSegmentChanged(TMP_InputField current, TMP_InputField next, string value)
    {
        if (current == null)
            return;

        string sanitized = SanitizeServerIpSegment(value);
        if (!string.Equals(value, sanitized, StringComparison.Ordinal))
            current.SetTextWithoutNotify(sanitized);

        if (!Application.isPlaying || sanitized.Length < 3 || next == null)
            return;

        next.Select();
        next.ActivateInputField();
    }

    private void RestorePlaceholderIfEmpty(TMP_InputField input)
    {
        if (input == null || !string.IsNullOrEmpty(input.text))
            return;

        SetPlaceholderVisible(input, true);
    }

    private void SetPlaceholderVisible(TMP_InputField input, bool visible)
    {
        if (input != null && input.placeholder != null)
            input.placeholder.gameObject.SetActive(visible);
    }

    private TMP_InputField GetFocusedServerIpInput()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null)
            return null;

        TMP_InputField[] inputs = GetServerIpInputs();
        for (int i = 0; i < inputs.Length; i++)
        {
            TMP_InputField input = inputs[i];
            if (input != null && selected == input.gameObject)
                return input;
        }

        return null;
    }

    private TMP_InputField GetNextServerIpInput(TMP_InputField current)
    {
        TMP_InputField[] inputs = GetServerIpInputs();
        for (int i = 0; i < inputs.Length - 1; i++)
        {
            if (inputs[i] == current)
                return inputs[i + 1];
        }

        return null;
    }

    private TMP_InputField GetPreviousServerIpInput(TMP_InputField current)
    {
        TMP_InputField[] inputs = GetServerIpInputs();
        for (int i = 1; i < inputs.Length; i++)
        {
            if (inputs[i] == current)
                return inputs[i - 1];
        }

        return null;
    }

    private TMP_InputField[] GetServerIpInputs()
    {
        return new[] { serverIpInput, serverIpInput02, serverIpInput03, serverIpInput04 };
    }

    private void HideRetiredBrowserControls()
    {
        RectTransform favoriteStar = FindRectTransformByName(transform, "FavoriteStar");
        if (favoriteStar != null)
            favoriteStar.gameObject.SetActive(false);

        RectTransform favoriteGroup = FindRectTransformByName(transform, "FavoriteGroup");
        if (favoriteGroup != null)
            favoriteGroup.gameObject.SetActive(false);
    }

    private void EnsureRoutingConsole()
    {
        if (serverIpInput != null
            && serverIpInput02 != null
            && serverIpInput03 != null
            && serverIpInput04 != null
            && handshakeButton != null
            && statusText != null)
        {
            ConfigureServerIpSegments(console: null);
            return;
        }

        RectTransform addressBar = FindRectTransformByName(transform, "Address");
        RectTransform consoleParent = addressBar != null ? addressBar.parent as RectTransform : transform as RectTransform;
        if (consoleParent == null)
            return;

        RectTransform console = FindRectTransformByName(consoleParent, "DarkRoutingConsole");
        if (console == null)
        {
            console = CreateRect("DarkRoutingConsole", consoleParent);
            console.anchorMin = new Vector2(0f, 1f);
            console.anchorMax = new Vector2(1f, 1f);
            console.pivot = new Vector2(0.5f, 1f);
            console.anchoredPosition = new Vector2(0f, -145f);
            console.sizeDelta = new Vector2(-22f, 36f);

            Image background = console.gameObject.AddComponent<Image>();
            background.color = new Color(0.025f, 0.034f, 0.031f, 0.96f);
        }

        TMP_Text label = FindComponentInChildrenByName<TMP_Text>(console, "DarkRoutingLabel");
        if (label == null)
        {
            label = CreateText("DarkRoutingLabel", console, "MOS ROUTE", WarningText, 15f, TextAlignmentOptions.MidlineLeft);
            SetRect(label.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(118f, -8f));
        }

        EnsureServerIpSegments(console);

        if (handshakeButton == null)
        {
            handshakeButton = CreateButton("HandshakeButton", console, "HANDSHAKE");
            SetRect((RectTransform)handshakeButton.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-144f, 0f), new Vector2(118f, -8f));
        }

        if (statusText == null)
        {
            statusText = CreateText("DarkRoutingStatus", console, "ROUTER READY", DeadText, 13f, TextAlignmentOptions.MidlineLeft);
            SetRect(statusText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(112f, -8f));
        }
    }

    private void EnsureServerIpSegments(RectTransform console)
    {
        if (serverIpInput == null)
            serverIpInput = CreateInput("ServerIpInput01", console, "000", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(132f, 0f), new Vector2(42f, -8f), TextAlignmentOptions.Center, 3);
        else if (string.Equals(serverIpInput.name, "ServerIpInput", StringComparison.Ordinal))
            serverIpInput.name = "ServerIpInput01";

        if (serverIpInput02 == null)
            serverIpInput02 = CreateInput("ServerIpInput02", console, "000", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(186f, 0f), new Vector2(42f, -8f), TextAlignmentOptions.Center, 3);

        if (serverIpInput03 == null)
            serverIpInput03 = CreateInput("ServerIpInput03", console, "000", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(240f, 0f), new Vector2(42f, -8f), TextAlignmentOptions.Center, 3);

        if (serverIpInput04 == null)
            serverIpInput04 = CreateInput("ServerIpInput04", console, "000", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(294f, 0f), new Vector2(42f, -8f), TextAlignmentOptions.Center, 3);

        EnsureServerIpSeparator(console, "ServerIpSeparator01", 176f);
        EnsureServerIpSeparator(console, "ServerIpSeparator02", 230f);
        EnsureServerIpSeparator(console, "ServerIpSeparator03", 284f);
        ConfigureServerIpSegments(console);
    }

    private void ConfigureServerIpSegments(RectTransform console)
    {
        RectTransform parent = console;
        if (parent == null && serverIpInput != null)
            parent = serverIpInput.transform.parent as RectTransform;

        ConfigureServerIpSegment(serverIpInput);
        ConfigureServerIpSegment(serverIpInput02);
        ConfigureServerIpSegment(serverIpInput03);
        ConfigureServerIpSegment(serverIpInput04);

        if (parent != null)
        {
            EnsureServerIpSeparator(parent, "ServerIpSeparator01", 176f);
            EnsureServerIpSeparator(parent, "ServerIpSeparator02", 230f);
            EnsureServerIpSeparator(parent, "ServerIpSeparator03", 284f);
        }
    }

    private void ConfigureServerIpSegment(TMP_InputField input)
    {
        if (input == null)
            return;

        input.characterLimit = 3;
        input.contentType = TMP_InputField.ContentType.IntegerNumber;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.SetTextWithoutNotify(SanitizeServerIpSegment(input.text));

    }

    private void EnsureServerIpSeparator(RectTransform console, string objectName, float x)
    {
        TMP_Text separator = FindComponentInChildrenByName<TMP_Text>(console, objectName);
        if (separator == null)
        {
            separator = CreateText(objectName, console, ".", WarningText, 18f, TextAlignmentOptions.Center);
            SetRect(separator.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x, -1f), new Vector2(10f, -8f));
        }
    }

    private void EnsureCliConsole()
    {
        if (cliRoot != null && cliOutputText != null && cliInput != null)
        {
            ConfigureCliOutput();
            ConfigureCliInput();
            return;
        }

        RectTransform consoleParent = ResolveConsoleParent();
        if (consoleParent == null)
            return;

        if (cliRoot == null)
            cliRoot = FindRectTransformByName(consoleParent, "DarkCliConsole");

        if (cliRoot == null)
        {
            cliRoot = CreateRect("DarkCliConsole", consoleParent);
            SetRect(cliRoot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(-22f, 112f));

            Image background = cliRoot.gameObject.AddComponent<Image>();
            background.color = new Color(0.018f, 0.023f, 0.021f, 0.96f);
        }

        if (cliOutputText == null)
            cliOutputText = FindComponentInChildrenByName<TMP_Text>(cliRoot, "DarkCliOutput");

        if (cliOutputText == null)
        {
            cliOutputText = CreateText("DarkCliOutput", cliRoot, string.Empty, MossText, 13f, TextAlignmentOptions.BottomLeft);
            SetRect(cliOutputText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(10f, 30f), new Vector2(-20f, -40f));
        }
        ConfigureCliOutput();

        if (cliInput == null)
            cliInput = FindComponentInChildrenByName<TMP_InputField>(cliRoot, "DarkCliInput");

        if (cliInput == null)
            cliInput = CreateInput("DarkCliInput", cliRoot, "connect domain | connect server-ip domain", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-20f, 22f), TextAlignmentOptions.MidlineLeft, 0);

        ConfigureCliInput();
    }

    private RectTransform ResolveConsoleParent()
    {
        RectTransform routingConsole = FindRectTransformByName(transform, "DarkRoutingConsole");
        if (routingConsole != null && routingConsole.parent is RectTransform routingParent)
            return routingParent;

        RectTransform addressBar = FindRectTransformByName(transform, "Address");
        if (addressBar != null && addressBar.parent is RectTransform addressParent)
            return addressParent;

        return transform as RectTransform;
    }

    private void ConfigureCliInput()
    {
        if (cliInput == null)
            return;

        cliInput.lineType = TMP_InputField.LineType.SingleLine;
        cliInput.contentType = TMP_InputField.ContentType.Standard;
        cliInput.characterLimit = 0;
        cliInput.richText = false;

        ConfigureCliInputText(cliInput.textComponent);
        if (cliInput.placeholder is TMP_Text placeholderText)
            ConfigureCliInputText(placeholderText);
    }

    private void ConfigureCliOutput()
    {
        if (cliOutputText != null)
            cliOutputText.richText = true;
    }

    private static void ConfigureCliInputText(TMP_Text text)
    {
        if (text == null)
            return;

        text.enableAutoSizing = false;
        text.richText = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
    }

    private string BuildServerIp()
    {
        string part01 = serverIpInput != null ? SanitizeServerIpSegment(serverIpInput.text) : string.Empty;
        string part02 = serverIpInput02 != null ? SanitizeServerIpSegment(serverIpInput02.text) : string.Empty;
        string part03 = serverIpInput03 != null ? SanitizeServerIpSegment(serverIpInput03.text) : string.Empty;
        string part04 = serverIpInput04 != null ? SanitizeServerIpSegment(serverIpInput04.text) : string.Empty;

        if (string.IsNullOrWhiteSpace(part01)
            && string.IsNullOrWhiteSpace(part02)
            && string.IsNullOrWhiteSpace(part03)
            && string.IsNullOrWhiteSpace(part04))
        {
            return string.Empty;
        }

        return $"{part01}.{part02}.{part03}.{part04}";
    }

    private static string SanitizeServerIpSegment(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        char[] digits = new char[Mathf.Min(3, value.Length)];
        int digitCount = 0;
        for (int i = 0; i < value.Length && digitCount < 3; i++)
        {
            if (char.IsDigit(value[i]))
                digits[digitCount++] = value[i];
        }

        return digitCount <= 0 ? string.Empty : new string(digits, 0, digitCount);
    }

    private TMP_InputField CreateInput(string objectName, RectTransform parent, string placeholderText, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, int characterLimit = 0)
    {
        UISelectableRegistryGuard.RepairIfNeeded();

        RectTransform root = CreateRect(objectName, parent);
        SetRect(root, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);

        Image image = root.gameObject.AddComponent<Image>();
        image.color = DeadPanelAlt;

        TMP_InputField input = root.gameObject.AddComponent<TMP_InputField>();
        input.selectionColor = new Color(0.86f, 0.73f, 0.43f, 0.35f);
        input.characterLimit = characterLimit;

        RectTransform textRoot = CreateRect("Text Area", root);
        SetRect(textRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, -6f));
        textRoot.gameObject.AddComponent<RectMask2D>();

        TMP_Text placeholder = CreateText("Placeholder", textRoot, placeholderText, DeadText, 15f, alignment);
        SetRect(placeholder.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        TMP_Text text = CreateText("Text", textRoot, string.Empty, MossText, 15f, alignment);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        input.textViewport = textRoot;
        input.textComponent = text;
        input.placeholder = placeholder;

        return input;
    }

    private Button CreateButton(string objectName, RectTransform parent, string label)
    {
        UISelectableRegistryGuard.RepairIfNeeded();

        RectTransform root = CreateRect(objectName, parent);
        Image image = root.gameObject.AddComponent<Image>();
        image.color = DustButton;

        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        TMP_Text text = CreateText("Text", root, label, WarningText, 13f, TextAlignmentOptions.Center);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        return button;
    }

    private TMP_Text CreateText(string objectName, RectTransform parent, string text, Color color, float fontSize, TextAlignmentOptions alignment)
    {
        RectTransform root = CreateRect(objectName, parent);
        TextMeshProUGUI label = root.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.color = color;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private RectTransform CreateRect(string objectName, RectTransform parent)
    {
        GameObject instance = new GameObject(objectName, typeof(RectTransform));
        RectTransform rectTransform = instance.GetComponent<RectTransform>();
        rectTransform.SetParent(parent, false);
        return rectTransform;
    }

    private void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
    }

    private void RefreshStatus(string status)
    {
        if (statusText == null)
            return;

        if (string.IsNullOrWhiteSpace(status))
            status = "ROUTER READY";

        statusText.text = status;
        statusText.color = status.IndexOf("ESTABLISHED", StringComparison.OrdinalIgnoreCase) >= 0
            ? MossText
            : WarningText;
    }

    private void HandleRoutingStatusChanged(string status)
    {
        RefreshStatus(status);
        AppendCliStatus(status);
    }

    private void AppendCliStatus(string status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return;

        if (IsBlockingStatus(status))
            AppendCliError(status);
        else
            AppendCliLog(status);
    }

    private void AppendCliLog(string line, bool richText = false)
    {
        if (cliOutputText == null || string.IsNullOrWhiteSpace(line))
            return;

        cliLogLines.Add(richText ? line : EscapeCliRichText(line));
        while (cliLogLines.Count > MaxCliLogLines)
            cliLogLines.RemoveAt(0);

        cliOutputText.text = string.Join("\n", cliLogLines);
    }

    private void AppendCliError(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        string error = message.StartsWith("ERR:", StringComparison.OrdinalIgnoreCase)
            ? message
            : $"ERR: {message}";
        AppendCliLog($"<color={CliErrorColor}>{EscapeCliRichText(error)}</color>", richText: true);
    }

    private static bool IsBlockingStatus(string status)
    {
        return IsServerIpRequiredStatus(status)
            || IsHostFailureStatus(status)
            || string.Equals(status, "ROUTE KEY REJECTED", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "HOST HAS NO PAGE", StringComparison.OrdinalIgnoreCase)
            || status.StartsWith("ERR:", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsServerIpRequiredStatus(string status)
    {
        return string.Equals(status, "SERVER IP REQUIRED", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsHostFailureStatus(string status)
    {
        return string.Equals(status, "NO HOST RESPONSE", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "HOST NOT FOUND", StringComparison.OrdinalIgnoreCase);
    }

    private static string EscapeCliRichText(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.Replace("<", "<noparse><</noparse>");
    }

    private static bool NameContains(string value, string fragment)
    {
        return value != null && value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool HasAncestorNamed(Transform transform, string fragment)
    {
        Transform current = transform != null ? transform.parent : null;
        while (current != null)
        {
            if (NameContains(current.name, fragment))
                return true;

            current = current.parent;
        }

        return false;
    }

    private static T FindComponentInChildrenByName<T>(Transform root, string targetName) where T : Component
    {
        RectTransform rectTransform = FindRectTransformByName(root, targetName);
        return rectTransform != null ? rectTransform.GetComponent<T>() : null;
    }

    private static RectTransform FindRectTransformByName(Transform root, string targetName)
    {
        if (root == null)
            return null;

        RectTransform[] rectTransforms = root.GetComponentsInChildren<RectTransform>(true);
        for (int i = 0; i < rectTransforms.Length; i++)
        {
            if (string.Equals(rectTransforms[i].name, targetName, StringComparison.Ordinal))
                return rectTransforms[i];
        }

        return null;
    }
}

public static class UISelectableRegistryGuard
{
    private const int DefaultCapacity = 10;
    private static readonly FieldInfo SelectablesField = typeof(Selectable).GetField("s_Selectables", BindingFlags.NonPublic | BindingFlags.Static);
    private static readonly FieldInfo SelectableCountField = typeof(Selectable).GetField("s_SelectableCount", BindingFlags.NonPublic | BindingFlags.Static);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RepairBeforeSceneLoad()
    {
        RepairIfNeeded();
    }

    public static void RepairIfNeeded()
    {
        if (SelectablesField == null || SelectableCountField == null)
            return;

        Selectable[] current = SelectablesField.GetValue(null) as Selectable[];
        int currentCount = SelectableCountField.GetValue(null) is int count ? count : 0;
        if (current != null && current.Length > 0 && currentCount >= 0 && currentCount <= current.Length)
            return;

        Selectable[] activeSelectables = FindActiveSceneSelectables();
        int capacity = Mathf.Max(DefaultCapacity, activeSelectables.Length * 2, currentCount);
        Selectable[] repaired = new Selectable[capacity];

        int repairedCount = 0;
        for (int i = 0; i < activeSelectables.Length && repairedCount < repaired.Length; i++)
        {
            Selectable selectable = activeSelectables[i];
            if (selectable != null)
                repaired[repairedCount++] = selectable;
        }

        SelectablesField.SetValue(null, repaired);
        SelectableCountField.SetValue(null, repairedCount);
    }

    private static Selectable[] FindActiveSceneSelectables()
    {
        Selectable[] allSelectables = Resources.FindObjectsOfTypeAll<Selectable>();
        List<Selectable> activeSelectables = new List<Selectable>(allSelectables.Length);

        for (int i = 0; i < allSelectables.Length; i++)
        {
            Selectable selectable = allSelectables[i];
            if (selectable != null
                && selectable.isActiveAndEnabled
                && selectable.gameObject.scene.IsValid())
            {
                activeSelectables.Add(selectable);
            }
        }

        return activeSelectables.ToArray();
    }
}
