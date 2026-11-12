using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public sealed class EvidenceBoardNameNoteSlot : RoomInteractable
{
    public enum NoteRole
    {
        PlayerInputName = 0,
        ProvidedInfo = 1,
        PlayerInputRelationship = 2
    }

    private static readonly string[] FallbackRelationshipOptions =
    {
        "\uAC00\uC871",
        "\uCE5C\uAD6C",
        "\uC5F0\uC778",
        "\uB3D9\uB8CC",
        "\uC6D0\uD55C \uAD00\uACC4",
        "\uAC70\uB798 \uAD00\uACC4"
    };

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int CullId = Shader.PropertyToID("_Cull");

    [Header("Name Note")]
    [SerializeField] private string noteId = "NameNote_01";
    [SerializeField] private NoteRole noteRole = NoteRole.PlayerInputName;
    [SerializeField, TextArea(2, 2)] private string providedText = string.Empty;
    [SerializeField] private TMP_Text displayText;
    [SerializeField] private Transform focusPose;
    [SerializeField] private Transform noteSurfaceRoot;
    [SerializeField] private string promptWhenEmpty = "\uC774\uB984 \uC785\uB825";
    [SerializeField] private string promptWhenFilled = "\uC774\uB984 \uC218\uC815";
    [SerializeField] private string providedInfoPrompt = "\uC815\uBCF4 \uBCF4\uAE30";

    [Header("Relationship Note")]
    [SerializeField] private EvidenceBoardRelationshipOptionsSO relationshipOptions;
    [SerializeField] private string relationshipPromptWhenEmpty = "\uAD00\uACC4 \uC120\uD0DD";
    [SerializeField] private string relationshipPromptWhenFilled = "\uAD00\uACC4 \uC218\uC815";

    [Header("Correct Answer")]
    [SerializeField] private bool enableCorrectAnswerCheck;
    [SerializeField] private string correctName = string.Empty;
    [SerializeField] private string correctRelationship = string.Empty;
    [SerializeField] private bool lockWhenCorrect = true;
    [SerializeField] private EvidenceBoardCorrectMemoryCueSO correctMemoryCue;
    [SerializeField] private StoryMonologuePresenter correctMemoryPresenter;
    [SerializeField, Min(0f)] private float correctMemoryVisibleSeconds = 0f;

    [Header("Focus")]
    [SerializeField, FormerlySerializedAs("fallbackFocusDistance"), Min(0.05f)] private float focusDistance = 0.45f;

    [Header("Temporary Post-it Visual")]
    [SerializeField] private MeshFilter noteMeshFilter;
    [SerializeField] private MeshRenderer noteRenderer;
    [SerializeField] private Material noteMaterial;
    [SerializeField] private Color noteColor = new Color(1f, 0.9f, 0.28f, 1f);
    [SerializeField] private Vector2 noteSize = new Vector2(0.38f, 0.28f);
    [SerializeField, Min(0.001f)] private float noteThickness = 0.006f;
    [SerializeField] private Vector3 displayTextLocalOffset = new Vector3(0f, 0f, -0.005f);
    [SerializeField, Min(0.001f)] private float displayFontSize = 0.055f;
    [SerializeField] private Color displayTextColor = new Color(0.08f, 0.07f, 0.045f, 1f);

    [Header("Interaction")]
    [SerializeField] private BoxCollider interactionCollider;
    [SerializeField] private bool ensureOutlineProxy = true;
    [SerializeField] private string paperSoundEventId = "evidence_board_note_paper";

    private Mesh runtimeNoteMesh;
    private Material runtimeNoteMaterial;
    private string currentName = string.Empty;
    private bool isCorrectSolved;
    private bool pendingCorrectFeedback;

    public string NoteId => NormalizeId(noteId);
    public string CurrentName => currentName;
    public NoteRole Role => noteRole;
    public bool ShouldPersistNameNote => noteRole == NoteRole.PlayerInputName && !string.IsNullOrEmpty(NoteId);
    public bool ShouldPersistRelationshipNote => noteRole == NoteRole.PlayerInputRelationship && !string.IsNullOrEmpty(NoteId);
    public Transform FocusPose => focusPose;
    public string CurrentRelationship => noteRole == NoteRole.PlayerInputRelationship ? currentName : string.Empty;
    public bool IsCorrectSolved => isCorrectSolved;
    public override string PromptText => ResolvePromptText();

    private void Awake()
    {
        ResolveReferences();
        EnsureRuntimeVisuals();
        ApplyCurrentName();
    }

    private void OnValidate()
    {
        noteSize = new Vector2(Mathf.Max(0.01f, noteSize.x), Mathf.Max(0.01f, noteSize.y));
        noteThickness = Mathf.Max(0.001f, noteThickness);
        focusDistance = Mathf.Max(0.05f, focusDistance);
        displayFontSize = Mathf.Max(0.001f, displayFontSize);
        correctMemoryVisibleSeconds = Mathf.Max(0f, correctMemoryVisibleSeconds);

        if (displayText != null)
            ConfigureDisplayText(displayText, GetDisplayTextValue());
    }

    private void OnEnable()
    {
        EvidenceBoardRuntime.NameNoteChanged -= HandleNameNoteChanged;
        EvidenceBoardRuntime.NameNoteChanged += HandleNameNoteChanged;
        EvidenceBoardRuntime.RelationshipNoteChanged -= HandleRelationshipNoteChanged;
        EvidenceBoardRuntime.RelationshipNoteChanged += HandleRelationshipNoteChanged;
        ApplyCurrentName();
    }

    private void OnDisable()
    {
        EvidenceBoardRuntime.NameNoteChanged -= HandleNameNoteChanged;
        EvidenceBoardRuntime.RelationshipNoteChanged -= HandleRelationshipNoteChanged;
    }

    private void OnDestroy()
    {
        DestroyRuntimeObject(runtimeNoteMesh);
        DestroyRuntimeObject(runtimeNoteMaterial);
    }

    public override bool CanInteract(RoomInteractionController interactor)
    {
        if (noteRole == NoteRole.ProvidedInfo || IsInputLocked())
            return false;

        return base.CanInteract(interactor)
            && !string.IsNullOrEmpty(NoteId);
    }

    public override bool ShouldShowHoverFeedback(RoomInteractionController interactor)
    {
        return noteRole != NoteRole.ProvidedInfo
            && !IsInputLocked()
            && base.ShouldShowHoverFeedback(interactor);
    }

    public override bool ShouldShowPrompt(RoomInteractionController interactor)
    {
        return noteRole != NoteRole.ProvidedInfo
            && !IsInputLocked()
            && base.ShouldShowPrompt(interactor);
    }

    public override void Interact(RoomInteractionController interactor)
    {
        if (noteRole == NoteRole.ProvidedInfo || IsInputLocked())
            return;

        if (string.IsNullOrEmpty(NoteId))
            return;

        RaiseSoundEvent(paperSoundEventId);

        if (noteRole == NoteRole.PlayerInputRelationship)
            EvidenceBoardRelationshipNoteOverlay.ShowForSlot(this, this, interactor);
        else
            EvidenceBoardNameNoteOverlay.ShowForSlot(this, this, interactor);
    }

    public bool CommitName(string nextName)
    {
        return CommitName(nextName, playCorrectFeedbackImmediately: true);
    }

    public bool CommitName(string nextName, bool playCorrectFeedbackImmediately)
    {
        if (noteRole != NoteRole.PlayerInputName || IsInputLocked())
            return false;

        bool wasSolved = isCorrectSolved;
        if (!EvidenceBoardRuntime.SetNameNote(NoteId, nextName ?? string.Empty))
            return false;

        ApplyCurrentName();
        if (!wasSolved && isCorrectSolved)
        {
            if (playCorrectFeedbackImmediately)
                PlayCorrectFeedback();
            else
                pendingCorrectFeedback = true;
        }

        return true;
    }

    public void PlayPendingCorrectFeedback()
    {
        if (!pendingCorrectFeedback)
            return;

        pendingCorrectFeedback = false;
        PlayCorrectFeedback();
    }

    public bool CommitRelationship(string nextRelationship)
    {
        return CommitRelationship(nextRelationship, playCorrectFeedbackImmediately: true);
    }

    public bool CommitRelationship(string nextRelationship, bool playCorrectFeedbackImmediately)
    {
        if (noteRole != NoteRole.PlayerInputRelationship || IsInputLocked())
            return false;

        bool wasSolved = isCorrectSolved;
        if (!EvidenceBoardRuntime.SetRelationshipNote(NoteId, nextRelationship ?? string.Empty))
            return false;

        ApplyCurrentName();
        if (!wasSolved && isCorrectSolved)
        {
            if (playCorrectFeedbackImmediately)
                PlayCorrectFeedback();
            else
                pendingCorrectFeedback = true;
        }

        return true;
    }

    public void RefreshRuntimeState()
    {
        ApplyCurrentName();
    }

    public void PreviewName(string previewName)
    {
        ResolveReferences();
        EnsureRuntimeVisuals();

        if (displayText != null)
            ConfigureDisplayText(
                displayText,
                noteRole == NoteRole.ProvidedInfo ? GetProvidedText() : previewName ?? string.Empty);
    }

    public IReadOnlyList<string> GetRelationshipOptions()
    {
        if (relationshipOptions != null && relationshipOptions.Options.Count > 0)
            return relationshipOptions.Options;

        return FallbackRelationshipOptions;
    }

    public string GetRelationshipEmptyOptionText()
    {
        return relationshipOptions != null
            ? relationshipOptions.EmptyOptionText
            : "\uC120\uD0DD \uC548\uD568";
    }

    public bool TryGetFocusPose(Camera camera, out Vector3 position, out Quaternion rotation, out float fieldOfView)
    {
        fieldOfView = camera != null ? camera.fieldOfView : 60f;

        Transform surface = noteSurfaceRoot != null ? noteSurfaceRoot : transform;
        Vector3 center = surface.position;
        Vector3 normal = focusPose != null ? -focusPose.forward : surface.forward;
        Vector3 up = surface.up;

        if (normal.sqrMagnitude <= 0.0001f)
            normal = transform.forward;
        if (focusPose != null && focusPose.up.sqrMagnitude > 0.0001f)
            up = focusPose.up;
        if (up.sqrMagnitude <= 0.0001f)
            up = Vector3.up;

        normal.Normalize();
        if (camera != null && focusPose == null)
        {
            Vector3 cameraDirection = camera.transform.position - center;
            if (Vector3.Dot(normal, cameraDirection) < 0f)
                normal = -normal;
        }

        position = center + normal * Mathf.Max(0.05f, focusDistance);
        Vector3 lookDirection = center - position;
        if (lookDirection.sqrMagnitude <= 0.0001f)
            lookDirection = -normal;

        rotation = Quaternion.LookRotation(lookDirection.normalized, up.normalized);
        return true;
    }

    private void HandleNameNoteChanged(string changedNoteId)
    {
        if (noteRole != NoteRole.PlayerInputName)
            return;

        if (string.IsNullOrEmpty(changedNoteId)
            || string.Equals(changedNoteId, NoteId, System.StringComparison.OrdinalIgnoreCase))
        {
            ApplyCurrentName();
        }
    }

    private void HandleRelationshipNoteChanged(string changedNoteId)
    {
        if (noteRole != NoteRole.PlayerInputRelationship)
            return;

        if (string.IsNullOrEmpty(changedNoteId)
            || string.Equals(changedNoteId, NoteId, System.StringComparison.OrdinalIgnoreCase))
        {
            ApplyCurrentName();
        }
    }

    private void ApplyCurrentName()
    {
        ResolveReferences();
        EnsureRuntimeVisuals();

        currentName = noteRole switch
        {
            NoteRole.ProvidedInfo => GetProvidedText(),
            NoteRole.PlayerInputRelationship => EvidenceBoardRuntime.TryGetRelationshipNote(NoteId, out string savedRelationship)
                ? savedRelationship ?? string.Empty
                : string.Empty,
            _ => EvidenceBoardRuntime.TryGetNameNote(NoteId, out string savedName)
                ? savedName ?? string.Empty
                : string.Empty
        };

        if (displayText != null)
            ConfigureDisplayText(displayText, currentName);

        UpdateCorrectSolvedState();
    }

    private void UpdateCorrectSolvedState()
    {
        isCorrectSolved = noteRole switch
        {
            NoteRole.PlayerInputName => IsCorrectAnswer(currentName, correctName),
            NoteRole.PlayerInputRelationship => IsCorrectAnswer(currentName, correctRelationship),
            _ => false
        };
    }

    private bool IsInputLocked()
    {
        return IsPlayerInputRole()
            && enableCorrectAnswerCheck
            && lockWhenCorrect
            && isCorrectSolved;
    }

    private void RaiseSoundEvent(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            return;

        SoundEventRouter.Raise(eventId, transform);
    }

    private bool IsPlayerInputRole()
    {
        return noteRole == NoteRole.PlayerInputName
            || noteRole == NoteRole.PlayerInputRelationship;
    }

    private bool IsCorrectAnswer(string value, string correctAnswer)
    {
        if (!enableCorrectAnswerCheck)
            return false;
        if (string.IsNullOrWhiteSpace(correctAnswer))
            return false;

        return string.Equals(
            NormalizeAnswer(value),
            NormalizeAnswer(correctAnswer),
            System.StringComparison.Ordinal);
    }

    private void PlayCorrectFeedback()
    {
        TryPlayCorrectMemory();
    }

    private bool TryPlayCorrectMemory()
    {
        if (correctMemoryCue == null)
            return false;

        ResolveCorrectMemoryPresenter();
        if (correctMemoryPresenter == null)
        {
            Debug.LogWarning(
                $"{nameof(EvidenceBoardNameNoteSlot)} on {name} has a correct memory cue but no monologue presenter in the scene.",
                this);
            return false;
        }

        string monologue = correctMemoryCue.ResolveMonologueText();
        if (correctMemoryVisibleSeconds > 0f)
            correctMemoryPresenter.Show(monologue, correctMemoryCue.Image, correctMemoryVisibleSeconds);
        else
            correctMemoryPresenter.Show(monologue, correctMemoryCue.Image);

        return true;
    }

    private void ResolveReferences()
    {
        if (noteSurfaceRoot == null)
            noteSurfaceRoot = transform.Find("NoteSurface");

        if (noteMeshFilter == null && noteSurfaceRoot != null)
            noteMeshFilter = FindVisualMeshFilter(noteSurfaceRoot);
        if (noteRenderer == null && noteSurfaceRoot != null)
            noteRenderer = FindVisualMeshRenderer(noteSurfaceRoot);
        if (noteRenderer == null && noteMeshFilter != null)
            noteRenderer = noteMeshFilter.GetComponent<MeshRenderer>();

        if (displayText == null)
            displayText = GetComponentInChildren<TMP_Text>(true);

        if (interactionCollider == null)
            interactionCollider = GetComponent<BoxCollider>();

        ResolveCorrectMemoryPresenter();
    }

    private void ResolveCorrectMemoryPresenter()
    {
        if (correctMemoryPresenter != null)
            return;

        if (StoryMonologuePresenter.Instance != null)
        {
            correctMemoryPresenter = StoryMonologuePresenter.Instance;
            return;
        }

        correctMemoryPresenter = FindFirstObjectByType<StoryMonologuePresenter>(FindObjectsInactive.Include);
    }

    private void EnsureRuntimeVisuals()
    {
        EnsureSurface();
        EnsureCollider();
        EnsureDisplayText();
    }

    private void EnsureSurface()
    {
        if (noteSurfaceRoot == null)
        {
            GameObject surface = new GameObject("NoteSurface");
            surface.layer = gameObject.layer;
            surface.transform.SetParent(transform, false);
            surface.transform.localPosition = Vector3.zero;
            surface.transform.localRotation = Quaternion.identity;
            surface.transform.localScale = Vector3.one;
            noteSurfaceRoot = surface.transform;
        }

        if (noteMeshFilter == null)
            noteMeshFilter = FindVisualMeshFilter(noteSurfaceRoot);
        if (noteMeshFilter == null)
            noteMeshFilter = noteSurfaceRoot.GetComponent<MeshFilter>();
        if (noteMeshFilter == null)
            noteMeshFilter = noteSurfaceRoot.gameObject.AddComponent<MeshFilter>();

        if (noteRenderer == null)
            noteRenderer = noteMeshFilter.GetComponent<MeshRenderer>();
        if (noteRenderer == null)
            noteRenderer = FindVisualMeshRenderer(noteSurfaceRoot);
        if (noteRenderer == null)
            noteRenderer = noteMeshFilter.gameObject.AddComponent<MeshRenderer>();

        if (noteMeshFilter.sharedMesh == null)
            noteMeshFilter.sharedMesh = BuildRuntimeNoteMesh();

        if (!HasRendererMaterial(noteRenderer))
        {
            Material material = GetRuntimeNoteMaterial();
            if (material != null)
                noteRenderer.sharedMaterial = material;
        }

        noteRenderer.enabled = true;
        noteRenderer.shadowCastingMode = ShadowCastingMode.On;
        noteRenderer.receiveShadows = true;
        noteRenderer.lightProbeUsage = LightProbeUsage.BlendProbes;
        noteRenderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
    }

    private void EnsureCollider()
    {
        bool createdCollider = false;

        if (interactionCollider == null)
            interactionCollider = gameObject.GetComponent<BoxCollider>();
        if (interactionCollider == null)
        {
            interactionCollider = gameObject.AddComponent<BoxCollider>();
            createdCollider = true;
        }

        if (createdCollider)
        {
            interactionCollider.size = new Vector3(noteSize.x, noteSize.y, Mathf.Max(0.02f, noteThickness * 3f));
            interactionCollider.center = Vector3.zero;
        }

        interactionCollider.enabled = true;

        if (ensureOutlineProxy && noteRole != NoteRole.ProvidedInfo)
        {
            InteractionOutlineProxy outlineProxy = interactionCollider.GetComponent<InteractionOutlineProxy>();
            if (outlineProxy == null)
                outlineProxy = interactionCollider.gameObject.AddComponent<InteractionOutlineProxy>();

            outlineProxy.UseExplicitProxyMeshOnly(noteMeshFilter);
        }
    }

    private void EnsureDisplayText()
    {
        if (displayText != null)
        {
            ConfigureDisplayText(displayText, GetDisplayTextValue());
            return;
        }

        if (!Application.isPlaying)
            return;

        GameObject textObject = new GameObject("DisplayText", typeof(RectTransform));
        textObject.layer = gameObject.layer;
        textObject.transform.SetParent(transform, false);
        textObject.transform.localPosition = displayTextLocalOffset;
        textObject.transform.localRotation = Quaternion.identity;
        textObject.transform.localScale = Vector3.one;

        displayText = textObject.AddComponent<TextMeshPro>();
        ConfigureDisplayText(displayText, GetDisplayTextValue());
    }

    private string GetDisplayTextValue()
    {
        return noteRole == NoteRole.ProvidedInfo ? GetProvidedText() : currentName;
    }

    private string ResolvePromptText()
    {
        switch (noteRole)
        {
            case NoteRole.ProvidedInfo:
                return GetProvidedInfoPrompt();
            case NoteRole.PlayerInputRelationship:
                return string.IsNullOrEmpty(currentName) ? relationshipPromptWhenEmpty : relationshipPromptWhenFilled;
            default:
                return string.IsNullOrEmpty(currentName) ? promptWhenEmpty : promptWhenFilled;
        }
    }

    private string GetProvidedText()
    {
        return providedText ?? string.Empty;
    }

    private string GetProvidedInfoPrompt()
    {
        return string.IsNullOrWhiteSpace(providedInfoPrompt)
            ? "\uC815\uBCF4 \uBCF4\uAE30"
            : providedInfoPrompt;
    }

    private void ConfigureDisplayText(TMP_Text text, string value)
    {
        if (text == null)
            return;

        text.text = value ?? string.Empty;
        text.color = displayTextColor;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.fontSize = displayFontSize;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        if (rect != null)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
        }
    }

    private Mesh BuildRuntimeNoteMesh()
    {
        if (runtimeNoteMesh != null)
            return runtimeNoteMesh;

        runtimeNoteMesh = new Mesh
        {
            name = "Evidence Board Name Note Mesh",
            hideFlags = HideFlags.HideAndDontSave
        };

        float halfWidth = noteSize.x * 0.5f;
        float halfHeight = noteSize.y * 0.5f;
        float halfDepth = noteThickness * 0.5f;

        runtimeNoteMesh.vertices = new[]
        {
            new Vector3(-halfWidth, -halfHeight, -halfDepth),
            new Vector3(halfWidth, -halfHeight, -halfDepth),
            new Vector3(-halfWidth, halfHeight, -halfDepth),
            new Vector3(halfWidth, halfHeight, -halfDepth),
            new Vector3(-halfWidth, -halfHeight, halfDepth),
            new Vector3(halfWidth, -halfHeight, halfDepth),
            new Vector3(-halfWidth, halfHeight, halfDepth),
            new Vector3(halfWidth, halfHeight, halfDepth)
        };
        runtimeNoteMesh.triangles = new[]
        {
            0, 2, 1, 2, 3, 1,
            4, 5, 6, 6, 5, 7,
            0, 1, 4, 4, 1, 5,
            2, 6, 3, 3, 6, 7,
            0, 4, 2, 2, 4, 6,
            1, 3, 5, 5, 3, 7
        };
        runtimeNoteMesh.uv = new[]
        {
            Vector2.zero,
            Vector2.right,
            Vector2.up,
            Vector2.one,
            Vector2.zero,
            Vector2.right,
            Vector2.up,
            Vector2.one
        };
        runtimeNoteMesh.RecalculateNormals();
        runtimeNoteMesh.RecalculateBounds();
        return runtimeNoteMesh;
    }

    private Material GetRuntimeNoteMaterial()
    {
        if (runtimeNoteMaterial != null)
            return runtimeNoteMaterial;

        if (noteMaterial != null)
        {
            runtimeNoteMaterial = new Material(noteMaterial)
            {
                name = "Evidence Board Name Note Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            if (shader == null)
                return null;

            runtimeNoteMaterial = new Material(shader)
            {
                name = "Evidence Board Name Note Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        SetMaterialColor(runtimeNoteMaterial, noteColor);
        if (runtimeNoteMaterial.HasProperty(SmoothnessId))
            runtimeNoteMaterial.SetFloat(SmoothnessId, 0.25f);
        if (runtimeNoteMaterial.HasProperty(CullId))
            runtimeNoteMaterial.SetFloat(CullId, 0f);

        return runtimeNoteMaterial;
    }

    private static void SetMaterialColor(Material material, Color color)
    {
        if (material == null)
            return;

        if (material.HasProperty(BaseColorId))
            material.SetColor(BaseColorId, color);
        if (material.HasProperty(ColorId))
            material.SetColor(ColorId, color);
    }

    private static void DestroyRuntimeObject(Object target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }

    private static MeshFilter FindVisualMeshFilter(Transform root)
    {
        if (root == null)
            return null;

        MeshFilter directMesh = root.GetComponent<MeshFilter>();
        if (IsVisualMeshFilter(directMesh))
            return directMesh;

        MeshFilter[] meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < meshFilters.Length; i++)
        {
            MeshFilter meshFilter = meshFilters[i];
            if (IsVisualMeshFilter(meshFilter))
                return meshFilter;
        }

        return null;
    }

    private static bool IsVisualMeshFilter(MeshFilter meshFilter)
    {
        return meshFilter != null
            && meshFilter.sharedMesh != null
            && meshFilter.GetComponent<TMP_Text>() == null;
    }

    private static MeshRenderer FindVisualMeshRenderer(Transform root)
    {
        if (root == null)
            return null;

        MeshRenderer directRenderer = root.GetComponent<MeshRenderer>();
        if (IsVisualMeshRenderer(directRenderer))
            return directRenderer;

        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer renderer = renderers[i];
            if (IsVisualMeshRenderer(renderer))
                return renderer;
        }

        return null;
    }

    private static bool IsVisualMeshRenderer(MeshRenderer renderer)
    {
        return renderer != null
            && renderer.GetComponent<TMP_Text>() == null;
    }

    private static bool HasRendererMaterial(Renderer renderer)
    {
        if (renderer == null)
            return false;

        Material[] materials = renderer.sharedMaterials;
        if (materials == null || materials.Length == 0)
            return false;

        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] != null)
                return true;
        }

        return false;
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static string NormalizeAnswer(string value)
    {
        return value == null ? string.Empty : value.Trim();
    }
}
