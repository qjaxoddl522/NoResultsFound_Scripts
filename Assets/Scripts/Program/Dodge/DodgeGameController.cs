using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DodgeGameController : MonoBehaviour
{
    private const int ScoreMultiplierNumerator = 2;
    private const int ScoreMultiplierDenominator = 1;

    public enum GameState
    {
        Title,
        Ready,
        Playing,
        GameOverFreeze,
        GameOver
    }

    private sealed class Bullet
    {
        public RectTransform rect;
        public Vector2 position;
        public Vector2 velocity;
        public bool active;
    }

    private struct ScheduledBullet
    {
        public int sequenceId;
        public float delay;
        public Vector2 origin;
        public Vector2 direction;
        public bool aimAtPlayer;
    }

    [Header("Data")]
    [SerializeField] private DodgeGameConfigSO config;
    [SerializeField] private Sprite playerSprite;
    [SerializeField] private Sprite bulletSprite;
    [SerializeField] private TMP_FontAsset interfaceFont;

    [Header("Audio (optional)")]
    [SerializeField] private AudioClip programBgm;
    [SerializeField] private AudioClip hitSound;
    [SerializeField] private AudioClip gameOverSound;
    [Range(0f, 1f)]
    [SerializeField] private float programBgmVolume = 1f;

    private readonly List<Bullet> bullets = new List<Bullet>(500);
    private readonly Queue<Bullet> inactiveBullets = new Queue<Bullet>(500);
    private readonly List<ScheduledBullet> scheduledBullets = new List<ScheduledBullet>(128);
    private readonly Dictionary<int, int> sequencePendingCounts = new Dictionary<int, int>(16);
    private readonly List<DodgePatternId> patternBag = new List<DodgePatternId>(16);
    private readonly Vector2[] chainCenters = new Vector2[4];

    private DodgeGameConfigSO runtimeConfig;
    private OSProgramWindow window;
    private OSProgramManager programManager;
    private RectTransform playfield;
    private RectTransform bulletLayer;
    private RectTransform playerRect;
    private GameObject titlePanel;
    private GameObject readyPanel;
    private GameObject gameOverPanel;
    private GameObject pausePanel;
    private TMP_Text titleHighScoreText;
    private TMP_Text scoreText;
    private TMP_Text highScoreText;
    private TMP_Text readyStateText;
    private TMP_Text pauseText;
    private TMP_Text gameOverScoreText;
    private TMP_Text gameOverHighScoreText;

    private GameState state = GameState.Title;
    private Vector2 playerPosition;
    private float stateTimer;
    private float elapsedPlayTime;
    private float patternTimer;
    private float renderTimer;
    private float gameOverSoundTimer;
    private float resumeCountdown;
    private bool gameOverSoundPlayed;
    private bool pausedByFocus;
    private bool applicationPaused;
    private bool wasOperational;
    private bool programBgmStarted;
    private bool musicPlayerMuted;
    private int score;
    private int spawnedBulletCount;
    private int nextSequenceId = 1;
    private int activePatternCount;
    private int patternBagLevel = -1;
    private DodgePatternId lastPattern;
    private int consecutivePatternCount;
    private string bgmLoopKey;

    public GameState State => state;
    public int Score => score;
    public int ActiveBulletCount { get; private set; }
    public Vector2 PlayerPosition => playerPosition;

    private DodgeGameConfigSO Config
    {
        get
        {
            if (runtimeConfig != null)
                return runtimeConfig;

            runtimeConfig = config;
            if (runtimeConfig == null)
            {
                runtimeConfig = ScriptableObject.CreateInstance<DodgeGameConfigSO>();
                runtimeConfig.hideFlags = HideFlags.HideAndDontSave;
            }

            return runtimeConfig;
        }
    }

    private void Awake()
    {
        window = GetComponent<OSProgramWindow>();
        programManager = GetComponentInParent<OSProgramManager>();
        bgmLoopKey = $"program.dodge17.{GetInstanceID()}";
        BuildRuntimeUi();
        PrewarmBullets();
        EnterTitle();
    }

    private void OnEnable()
    {
        if (programManager == null)
            programManager = GetComponentInParent<OSProgramManager>();

        if (programManager != null)
        {
            programManager.ProgramClosed -= HandleProgramClosed;
            programManager.ProgramFocused -= HandleProgramFocused;
            programManager.ProgramClosed += HandleProgramClosed;
            programManager.ProgramFocused += HandleProgramFocused;
        }

        if (playfield != null)
            EnterTitle();
    }

    private void OnDisable()
    {
        if (programManager != null)
        {
            programManager.ProgramClosed -= HandleProgramClosed;
            programManager.ProgramFocused -= HandleProgramFocused;
        }

        StopProgramBgm();
        ClearSession();
        state = GameState.Title;
        wasOperational = false;
    }

    private void OnDestroy()
    {
        if (programManager != null)
        {
            programManager.ProgramClosed -= HandleProgramClosed;
            programManager.ProgramFocused -= HandleProgramFocused;
        }

        StopProgramBgm();
        if (runtimeConfig != null && runtimeConfig != config)
            Destroy(runtimeConfig);
    }

    private void HandleProgramClosed(OSProgramWindow closedWindow)
    {
        if (closedWindow != window)
            return;

        StopProgramBgm();
        EnterTitle();
        wasOperational = false;
    }

    private void HandleProgramFocused(OSProgramWindow focusedWindow)
    {
        RefreshOperationalAudioState();
    }

    private void OnApplicationPause(bool paused)
    {
        applicationPaused = paused;
        if (paused)
            UpdateFocusAndBgm(false);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            UpdateFocusAndBgm(false);
    }

    private void Update()
    {
        bool operational = RefreshOperationalAudioState();

        float unscaledDelta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (!operational)
            return;

        if (resumeCountdown > 0f)
        {
            UpdateResumeCountdown(unscaledDelta);
            return;
        }

        if (state == GameState.Ready)
            UpdateReady(unscaledDelta);
        else if (state == GameState.Playing)
            UpdatePlaying(unscaledDelta);
        else if (state == GameState.GameOverFreeze)
            UpdateGameOverFreeze(unscaledDelta);

        UpdateRender(unscaledDelta);
    }

    private bool RefreshOperationalAudioState()
    {
        bool operational = IsOperational();
        UpdateFocusAndBgm(operational);

        if (operational && !programBgmStarted)
            StartProgramBgm();

        return operational;
    }

    private bool IsOperational()
    {
        if (applicationPaused || !Application.isFocused || Time.timeScale <= 0f || window == null)
            return false;

        if (!window.IsOpen || window.IsMinimized)
            return false;

        return programManager == null || programManager.FocusedWindow == window;
    }

    private void UpdateFocusAndBgm(bool operational)
    {
        if (operational == wasOperational)
            return;

        wasOperational = operational;
        if (!operational)
        {
            SetMusicPlayerMuted(false);
            PauseProgramBgm();
            if (state == GameState.Playing)
            {
                pausedByFocus = true;
                pausePanel.SetActive(true);
                pauseText.text = "PAUSED";
            }
            return;
        }

        ResumeProgramBgm();
        SetMusicPlayerMuted(programBgmStarted);
        if (pausedByFocus && state == GameState.Playing)
        {
            pausedByFocus = false;
            pausePanel.SetActive(true);
            resumeCountdown = Mathf.Max(0.01f, Config.resumeCountStepSeconds) * 3f;
            UpdateResumeCountdown(0f);
        }
        else
        {
            pausePanel.SetActive(false);
        }
    }

    private void StartProgramBgm()
    {
        if (programBgmStarted || programBgm == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.StartProgramBgmLoop(bgmLoopKey, programBgm, programBgmVolume);
        programBgmStarted = true;
        SetMusicPlayerMuted(true);
    }

    private void PauseProgramBgm()
    {
        if (programBgmStarted)
            SoundManager.Instance?.PauseProgramBgmLoop(bgmLoopKey);
    }

    private void ResumeProgramBgm()
    {
        StartProgramBgm();
        if (programBgmStarted)
            SoundManager.Instance?.ResumeProgramBgmLoop(bgmLoopKey);
    }

    private void StopProgramBgm()
    {
        SetMusicPlayerMuted(false);

        if (!programBgmStarted)
            return;

        SoundManager.Instance?.StopProgramBgmLoop(bgmLoopKey);
        programBgmStarted = false;
    }

    private void SetMusicPlayerMuted(bool muted)
    {
        if (musicPlayerMuted == muted)
            return;

        musicPlayerMuted = muted;
        SoundManager.Instance?.SetMediaMutedByProgram(muted);
    }

    public void StartGame()
    {
        BeginReady();
    }

    public void RestartGame()
    {
        BeginReady();
    }

    public void ReturnToTitle()
    {
        EnterTitle();
    }

    private void BeginReady()
    {
        ClearSession();
        score = 0;
        spawnedBulletCount = 0;
        elapsedPlayTime = 0f;
        patternTimer = Config.basePatternInterval;
        playerPosition = new Vector2(DodgeGameConfigSO.LogicalWidth * 0.5f, DodgeGameConfigSO.LogicalHeight * 0.5f);
        state = GameState.Ready;
        stateTimer = Config.readyDuration;
        titlePanel.SetActive(false);
        gameOverPanel.SetActive(false);
        pausePanel.SetActive(false);
        readyPanel.SetActive(true);
        readyStateText.text = "READY";
        scoreText.gameObject.SetActive(true);
        highScoreText.gameObject.SetActive(true);
        UpdateHud();
        RenderAll();
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private void EnterTitle()
    {
        ClearSession();
        state = GameState.Title;
        score = 0;
        spawnedBulletCount = 0;
        resumeCountdown = 0f;
        pausedByFocus = false;
        titlePanel.SetActive(true);
        readyPanel.SetActive(false);
        gameOverPanel.SetActive(false);
        pausePanel.SetActive(false);
        scoreText.gameObject.SetActive(false);
        highScoreText.gameObject.SetActive(false);
        playerRect.gameObject.SetActive(false);
        titleHighScoreText.text = $"HIGH SCORE  {DodgeGameRuntime.HighScore:D6}";
    }

    private void UpdateReady(float deltaTime)
    {
        stateTimer -= deltaTime;
        if (stateTimer > 0f)
            return;

        state = GameState.Playing;
        readyPanel.SetActive(false);
        playerRect.gameObject.SetActive(true);
        patternTimer = 0.15f;
    }

    private void UpdatePlaying(float deltaTime)
    {
        elapsedPlayTime += deltaTime;
        UpdatePlayer(deltaTime);
        UpdateScheduledBullets(deltaTime);
        UpdatePatternSpawner(deltaTime);
        UpdateBulletsAndCollisions(deltaTime);
    }

    private void UpdateGameOverFreeze(float deltaTime)
    {
        stateTimer -= deltaTime;
        gameOverSoundTimer -= deltaTime;
        if (!gameOverSoundPlayed && gameOverSoundTimer <= 0f)
        {
            gameOverSoundPlayed = true;
            SoundManager.Instance?.PlaySfx(gameOverSound);
        }

        if (stateTimer > 0f)
            return;

        state = GameState.GameOver;
        gameOverPanel.SetActive(true);
        gameOverScoreText.text = $"SCORE       {score:D6}";
        gameOverHighScoreText.text = $"HIGH SCORE  {DodgeGameRuntime.HighScore:D6}";
    }

    private void UpdateResumeCountdown(float deltaTime)
    {
        resumeCountdown = Mathf.Max(0f, resumeCountdown - deltaTime);
        float step = Mathf.Max(0.01f, Config.resumeCountStepSeconds);
        int value = Mathf.Clamp(Mathf.CeilToInt(resumeCountdown / step), 1, 3);
        pauseText.text = value.ToString();
        pausePanel.SetActive(true);

        if (resumeCountdown <= 0f)
            pausePanel.SetActive(false);
    }

    private void UpdatePlayer(float deltaTime)
    {
        Vector2 input = ReadMoveInput();
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        float speedMultiplier = IsFocusMovePressed()
            ? Config.focusMoveSpeedMultiplier
            : 1f;
        playerPosition += input * Config.playerSpeed * speedMultiplier * deltaTime;
        float radius = Config.playerRadius;
        playerPosition.x = Mathf.Clamp(playerPosition.x, radius, DodgeGameConfigSO.LogicalWidth - radius);
        playerPosition.y = Mathf.Clamp(playerPosition.y, radius, DodgeGameConfigSO.LogicalHeight - radius);
    }

    public static Vector2 NormalizeMoveInput(Vector2 input)
    {
        return input.sqrMagnitude > 1f ? input.normalized : input;
    }

    private static Vector2 ReadMoveInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        float x = 0f;
        float y = 0f;
        if (keyboard.leftArrowKey.isPressed) x -= 1f;
        if (keyboard.rightArrowKey.isPressed) x += 1f;
        if (keyboard.downArrowKey.isPressed) y -= 1f;
        if (keyboard.upArrowKey.isPressed) y += 1f;
        return NormalizeMoveInput(new Vector2(x, y));
    }

    private static bool IsFocusMovePressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null
            && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
    }

    private void UpdatePatternSpawner(float deltaTime)
    {
        patternTimer -= deltaTime;
        if (patternTimer > 0f)
            return;

        int level = Config.GetDifficultyLevel(elapsedPlayTime);
        if (activePatternCount < Config.GetConcurrentPatternLimit(level))
            SchedulePattern(SelectPattern(level), level);

        patternTimer += Config.GetPatternInterval(level);
    }

    private DodgePatternId SelectPattern(int level)
    {
        if (patternBag.Count == 0 || patternBagLevel != level)
            RefillPatternBag(level);

        int index = patternBag.Count - 1;
        DodgePatternId selected = patternBag[index];
        patternBag.RemoveAt(index);

        if (selected == lastPattern && consecutivePatternCount >= 2)
        {
            int alternative = patternBag.FindIndex(candidate => candidate != lastPattern);
            if (alternative >= 0)
            {
                DodgePatternId swap = patternBag[alternative];
                patternBag[alternative] = selected;
                selected = swap;
            }
        }

        if (selected == lastPattern)
            consecutivePatternCount++;
        else
        {
            lastPattern = selected;
            consecutivePatternCount = 1;
        }

        return selected;
    }

    private void RefillPatternBag(int level)
    {
        patternBag.Clear();
        patternBagLevel = level;
        DodgePatternSettings[] settings = Config.patterns;
        if (settings != null)
        {
            for (int i = 0; i < settings.Length; i++)
            {
                DodgePatternSettings item = settings[i];
                if (item == null || item.unlockLevel > level)
                    continue;
                for (int weight = 0; weight < Mathf.Max(1, item.weight); weight++)
                    patternBag.Add(item.pattern);
            }
        }

        if (patternBag.Count == 0)
        {
            patternBag.Add(DodgePatternId.AimedStream);
            patternBag.Add(DodgePatternId.Radial);
        }

        for (int i = patternBag.Count - 1; i > 0; i--)
        {
            int other = UnityEngine.Random.Range(0, i + 1);
            (patternBag[i], patternBag[other]) = (patternBag[other], patternBag[i]);
        }
    }

    private void SchedulePattern(DodgePatternId pattern, int level)
    {
        float speed = Config.GetBulletSpeed(level);
        int sequenceId = nextSequenceId++;
        int before = scheduledBullets.Count;
        switch (pattern)
        {
            case DodgePatternId.AimedStream:
            {
                Vector2 origin = RandomEdgePoint();
                for (int i = 0; i < 6; i++)
                    AddScheduled(sequenceId, i * 0.12f, origin, Vector2.zero, true);
                break;
            }
            case DodgePatternId.Fan:
            {
                Vector2 origin = RandomEdgePoint();
                float baseAngle = DirectionAngle(playerPosition - origin);
                for (int i = 0; i < 9; i++)
                    AddScheduled(sequenceId, 0f, origin, AngleDirection(baseAngle + (i - 4) * 12f), false);
                break;
            }
            case DodgePatternId.Radial:
            {
                Vector2 origin = RandomSafePoint(Config.centerSpawnSafeDistance);
                float offset = UnityEngine.Random.Range(0f, 18f);
                for (int i = 0; i < 20; i++)
                    AddScheduled(sequenceId, 0f, origin, AngleDirection(offset + i * 18f), false);
                break;
            }
            case DodgePatternId.Spiral:
            {
                Vector2 origin = RandomSafePoint(Config.centerSpawnSafeDistance);
                float offset = UnityEngine.Random.Range(0f, 45f);
                for (int wave = 0; wave < 6; wave++)
                for (int i = 0; i < 8; i++)
                    AddScheduled(sequenceId, wave * 0.16f, origin, AngleDirection(offset + wave * 9f + i * 45f), false);
                break;
            }
            case DodgePatternId.Rain:
            {
                const float delay = 0f;
                for (int i = 0; i < 28; i++)
                {
                    Vector2 origin = new Vector2(UnityEngine.Random.Range(4f, DodgeGameConfigSO.LogicalWidth - 4f), DodgeGameConfigSO.LogicalHeight + 4f);
                    AddScheduled(sequenceId, delay + i * 0.045f, origin, Vector2.down, false);
                }
                break;
            }
            case DodgePatternId.SideCross:
            {
                const float delay = 0f;
                for (int i = 0; i < 10; i++)
                {
                    float yLeft = (i + 0.5f) * DodgeGameConfigSO.LogicalHeight / 10f;
                    float yRight = DodgeGameConfigSO.LogicalHeight - yLeft;
                    AddScheduled(sequenceId, delay + i * 0.08f, new Vector2(-4f, yLeft), Vector2.right, false);
                    AddScheduled(sequenceId, delay + i * 0.08f, new Vector2(DodgeGameConfigSO.LogicalWidth + 4f, yRight), Vector2.left, false);
                }
                break;
            }
            case DodgePatternId.GapWall:
            {
                ScheduleGapWall(sequenceId);
                break;
            }
            case DodgePatternId.ChainBurst:
            {
                for (int burst = 0; burst < 4; burst++)
                {
                    Vector2 origin = RandomDistinctSafePoint(
                        chainCenters,
                        burst,
                        Config.centerSpawnSafeDistance,
                        48f);
                    chainCenters[burst] = origin;
                    float offset = UnityEngine.Random.Range(0f, 30f);
                    for (int i = 0; i < 12; i++)
                        AddScheduled(sequenceId, burst * 0.22f, origin, AngleDirection(offset + i * 30f), false);
                }
                break;
            }
        }

        int count = scheduledBullets.Count - before;
        if (count <= 0)
            return;

        sequencePendingCounts[sequenceId] = count;
        activePatternCount++;

        for (int i = before; i < scheduledBullets.Count; i++)
        {
            ScheduledBullet pending = scheduledBullets[i];
            pending.direction *= speed;
            scheduledBullets[i] = pending;
        }
    }

    private void ScheduleGapWall(int sequenceId)
    {
        bool horizontalTravel = UnityEngine.Random.value >= 0.5f;
        bool positive = UnityEngine.Random.value >= 0.5f;
        const float delay = 0f;
        float gapCenter = horizontalTravel
            ? UnityEngine.Random.Range(Config.wallGapSize * 0.5f, DodgeGameConfigSO.LogicalHeight - Config.wallGapSize * 0.5f)
            : UnityEngine.Random.Range(Config.wallGapSize * 0.5f, DodgeGameConfigSO.LogicalWidth - Config.wallGapSize * 0.5f);

        float span = horizontalTravel ? DodgeGameConfigSO.LogicalHeight : DodgeGameConfigSO.LogicalWidth;
        float gapStart = gapCenter - Config.wallGapSize * 0.5f;
        float availableSpan = Mathf.Max(1f, span - Config.wallGapSize);
        for (int i = 0; i < 22; i++)
        {
            float packedCoordinate = (i + 0.5f) * availableSpan / 22f;
            float coordinate = packedCoordinate < gapStart
                ? packedCoordinate
                : packedCoordinate + Config.wallGapSize;

            Vector2 origin;
            Vector2 direction;
            if (horizontalTravel)
            {
                origin = new Vector2(positive ? -4f : DodgeGameConfigSO.LogicalWidth + 4f, coordinate);
                direction = positive ? Vector2.right : Vector2.left;
            }
            else
            {
                origin = new Vector2(coordinate, positive ? -4f : DodgeGameConfigSO.LogicalHeight + 4f);
                direction = positive ? Vector2.up : Vector2.down;
            }
            AddScheduled(sequenceId, delay, origin, direction, false);
        }
    }

    private void AddScheduled(int sequenceId, float delay, Vector2 origin, Vector2 direction, bool aimAtPlayer)
    {
        scheduledBullets.Add(new ScheduledBullet
        {
            sequenceId = sequenceId,
            delay = Mathf.Max(0f, delay),
            origin = origin,
            direction = direction,
            aimAtPlayer = aimAtPlayer
        });
    }

    private void UpdateScheduledBullets(float deltaTime)
    {
        for (int i = scheduledBullets.Count - 1; i >= 0; i--)
        {
            ScheduledBullet pending = scheduledBullets[i];
            pending.delay -= deltaTime;
            if (pending.delay > 0f)
            {
                scheduledBullets[i] = pending;
                continue;
            }

            Vector2 velocity = pending.direction;
            if (pending.aimAtPlayer)
            {
                int level = Config.GetDifficultyLevel(elapsedPlayTime);
                velocity = SafeDirection(playerPosition - pending.origin) * Config.GetBulletSpeed(level);
            }

            TrySpawnBullet(pending.origin, velocity);
            CompleteScheduledBullet(pending.sequenceId);
            scheduledBullets.RemoveAt(i);
        }
    }

    private void CompleteScheduledBullet(int sequenceId)
    {
        if (!sequencePendingCounts.TryGetValue(sequenceId, out int remaining))
            return;

        remaining--;
        if (remaining > 0)
        {
            sequencePendingCounts[sequenceId] = remaining;
            return;
        }

        sequencePendingCounts.Remove(sequenceId);
        activePatternCount = Mathf.Max(0, activePatternCount - 1);
    }

    public bool TrySpawnBullet(Vector2 origin, Vector2 velocity)
    {
        Bullet bullet = AcquireBullet();
        if (bullet == null)
            return false;

        bullet.position = origin;
        bullet.velocity = velocity;
        bullet.active = true;
        bullet.rect.gameObject.SetActive(true);
        ActiveBulletCount++;
        spawnedBulletCount++;
        score = spawnedBulletCount * ScoreMultiplierNumerator / ScoreMultiplierDenominator;
        AchievementProgressService.ReportDodgeScore(score);
        RenderBullet(bullet);
        return true;
    }

    private Bullet AcquireBullet()
    {
        if (inactiveBullets.Count > 0)
            return inactiveBullets.Dequeue();

        if (bullets.Count >= Mathf.Max(1, Config.maximumBulletCount))
            return null;

        return CreateBullet();
    }

    private void PrewarmBullets()
    {
        int count = Mathf.Min(Mathf.Max(1, Config.prewarmBulletCount), Mathf.Max(1, Config.maximumBulletCount));
        for (int i = 0; i < count; i++)
        {
            Bullet bullet = CreateBullet();
            inactiveBullets.Enqueue(bullet);
        }
    }

    private Bullet CreateBullet()
    {
        GameObject go = CreateUiObject($"Bullet {bullets.Count + 1}", bulletLayer);
        Image image = go.AddComponent<Image>();
        image.sprite = bulletSprite;
        image.color = bulletSprite != null
            ? Color.white
            : new Color(1f, UnityEngine.Random.Range(0.12f, 0.38f), 0f, 1f);
        image.preserveAspect = bulletSprite != null;
        image.raycastTarget = false;
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        go.SetActive(false);
        Bullet bullet = new Bullet { rect = rect };
        bullets.Add(bullet);
        return bullet;
    }

    private void UpdateBulletsAndCollisions(float deltaTime)
    {
        float combinedRadius = Config.playerRadius + Config.bulletRadius;
        float margin = Config.despawnMargin;
        for (int i = 0; i < bullets.Count; i++)
        {
            Bullet bullet = bullets[i];
            if (!bullet.active)
                continue;

            Vector2 previous = bullet.position;
            bullet.position += bullet.velocity * deltaTime;

            if (DistancePointToSegment(playerPosition, previous, bullet.position) <= combinedRadius)
            {
                HandleHit();
                return;
            }

            if (bullet.position.x < -margin || bullet.position.x > DodgeGameConfigSO.LogicalWidth + margin
                || bullet.position.y < -margin || bullet.position.y > DodgeGameConfigSO.LogicalHeight + margin)
            {
                ReturnBullet(bullet);
            }
        }
    }

    public static float DistancePointToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        if (lengthSquared <= Mathf.Epsilon)
            return Vector2.Distance(point, start);
        float t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
        return Vector2.Distance(point, start + segment * t);
    }

    private void HandleHit()
    {
        if (state != GameState.Playing)
            return;

        state = GameState.GameOverFreeze;
        stateTimer = Config.gameOverFreezeDuration;
        gameOverSoundTimer = Config.gameOverSoundDelay;
        gameOverSoundPlayed = false;
        scheduledBullets.Clear();
        sequencePendingCounts.Clear();
        activePatternCount = 0;
        SoundManager.Instance?.PlaySfx(hitSound);

        if (DodgeGameRuntime.TrySetHighScore(score) && !GameSaveService.SaveAutosave())
            Debug.LogWarning("Dodge 1.7 high score changed in memory, but autosave failed.");

        UpdateHud();
    }

    private void ReturnBullet(Bullet bullet)
    {
        if (bullet == null || !bullet.active)
            return;

        bullet.active = false;
        bullet.rect.gameObject.SetActive(false);
        ActiveBulletCount = Mathf.Max(0, ActiveBulletCount - 1);
        inactiveBullets.Enqueue(bullet);
    }

    private void ClearSession()
    {
        for (int i = 0; i < bullets.Count; i++)
            ReturnBullet(bullets[i]);
        scheduledBullets.Clear();
        sequencePendingCounts.Clear();
        patternBag.Clear();
        patternBagLevel = -1;
        activePatternCount = 0;
    }

    private void UpdateRender(float deltaTime)
    {
        renderTimer -= deltaTime;
        if (renderTimer > 0f)
            return;

        renderTimer += 1f / Mathf.Max(1f, Config.renderFramesPerSecond);
        if (renderTimer < -0.1f)
            renderTimer = 0f;
        RenderAll();
    }

    private void RenderAll()
    {
        UpdateHud();
        RenderLogicalRect(playerRect, playerPosition, new Vector2(Config.playerVisualSize, Config.playerVisualSize));
        for (int i = 0; i < bullets.Count; i++)
        {
            if (bullets[i].active)
                RenderBullet(bullets[i]);
        }
    }

    private void RenderBullet(Bullet bullet)
    {
        float size = Config.bulletRadius * 2f;
        RenderLogicalRect(bullet.rect, bullet.position, new Vector2(size, size));
    }

    private void RenderLogicalRect(RectTransform rect, Vector2 logicalPosition, Vector2 logicalSize)
    {
        if (rect == null || playfield == null)
            return;

        float scaleX = playfield.rect.width / DodgeGameConfigSO.LogicalWidth;
        float scaleY = playfield.rect.height / DodgeGameConfigSO.LogicalHeight;
        rect.anchoredPosition = new Vector2(logicalPosition.x * scaleX, logicalPosition.y * scaleY);
        rect.sizeDelta = new Vector2(logicalSize.x * scaleX, logicalSize.y * scaleY);
    }

    private void UpdateHud()
    {
        scoreText.SetText("SCORE {0:000000}", score);
        highScoreText.SetText("HIGH SCORE {0:000000}", Mathf.Max(score, DodgeGameRuntime.HighScore));
    }

    private Vector2 RandomEdgePoint()
    {
        int edge = UnityEngine.Random.Range(0, 4);
        if (edge == 0) return new Vector2(-4f, UnityEngine.Random.Range(0f, DodgeGameConfigSO.LogicalHeight));
        if (edge == 1) return new Vector2(DodgeGameConfigSO.LogicalWidth + 4f, UnityEngine.Random.Range(0f, DodgeGameConfigSO.LogicalHeight));
        if (edge == 2) return new Vector2(UnityEngine.Random.Range(0f, DodgeGameConfigSO.LogicalWidth), -4f);
        return new Vector2(UnityEngine.Random.Range(0f, DodgeGameConfigSO.LogicalWidth), DodgeGameConfigSO.LogicalHeight + 4f);
    }

    private Vector2 RandomSafePoint(float minimumDistance)
    {
        Vector2 point = Vector2.zero;
        for (int attempt = 0; attempt < 20; attempt++)
        {
            point = new Vector2(UnityEngine.Random.Range(32f, DodgeGameConfigSO.LogicalWidth - 32f), UnityEngine.Random.Range(32f, DodgeGameConfigSO.LogicalHeight - 32f));
            if (Vector2.Distance(point, playerPosition) >= minimumDistance)
                return point;
        }
        return playerPosition.x < DodgeGameConfigSO.LogicalWidth * 0.5f
            ? new Vector2(DodgeGameConfigSO.LogicalWidth - 32f, DodgeGameConfigSO.LogicalHeight - 32f)
            : new Vector2(32f, 32f);
    }

    private Vector2 RandomDistinctSafePoint(Vector2[] existing, int existingCount, float playerDistance, float pointDistance)
    {
        Vector2 candidate = RandomSafePoint(playerDistance);
        for (int attempt = 0; attempt < 20; attempt++)
        {
            candidate = RandomSafePoint(playerDistance);
            bool distinct = true;
            for (int i = 0; i < existingCount; i++)
            {
                if (Vector2.Distance(candidate, existing[i]) < pointDistance)
                {
                    distinct = false;
                    break;
                }
            }
            if (distinct)
                return candidate;
        }
        return candidate;
    }

    private static Vector2 SafeDirection(Vector2 direction)
    {
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.down;
    }

    private static float DirectionAngle(Vector2 direction)
    {
        return Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
    }

    private static Vector2 AngleDirection(float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    private void BuildRuntimeUi()
    {
        Transform content = transform.Find("Content");
        RectTransform parent = content as RectTransform ?? (RectTransform)transform;
        GameObject playfieldObject = CreateUiObject("Dodge Playfield", parent);
        playfield = (RectTransform)playfieldObject.transform;
        Stretch(playfield);
        Image background = playfieldObject.AddComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = true;
        playfieldObject.AddComponent<RectMask2D>();

        bulletLayer = CreateLayer("Bullets", playfield);
        playerRect = CreatePlayer(playfield);

        scoreText = CreateText("Score", playfield, 15f, TextAlignmentOptions.TopLeft);
        SetRect(scoreText.rectTransform, new Vector2(8f, -6f), new Vector2(210f, 28f), new Vector2(0f, 1f), new Vector2(0f, 1f));
        highScoreText = CreateText("High Score", playfield, 15f, TextAlignmentOptions.TopRight);
        SetRect(highScoreText.rectTransform, new Vector2(-8f, -6f), new Vector2(230f, 28f), new Vector2(1f, 1f), new Vector2(1f, 1f));

        titlePanel = CreatePanel("Title", playfield, new Color(0f, 0f, 0f, 0.82f));
        TMP_Text gameTitle = CreateText("DODGE 1.7", titlePanel.transform, 38f, TextAlignmentOptions.Center);
        SetCenteredRect(gameTitle.rectTransform, new Vector2(0f, 72f), new Vector2(400f, 60f));
        titleHighScoreText = CreateText("HIGH SCORE", titlePanel.transform, 18f, TextAlignmentOptions.Center);
        SetCenteredRect(titleHighScoreText.rectTransform, new Vector2(0f, 22f), new Vector2(360f, 40f));
        Button startButton = CreateButton("START GAME", titlePanel.transform, new Vector2(0f, -54f), new Vector2(190f, 48f));
        startButton.onClick.AddListener(StartGame);
        TMP_Text controls = CreateText(
            "MOVE: ARROW KEYS\nSLOW MOVE: HOLD SHIFT",
            titlePanel.transform,
            15f,
            TextAlignmentOptions.Center);
        SetCenteredRect(controls.rectTransform, new Vector2(0f, -142f), new Vector2(360f, 48f));

        readyPanel = CreatePanel("Ready", playfield, new Color(0f, 0f, 0f, 0.18f));
        readyPanel.GetComponent<Image>().raycastTarget = false;
        readyStateText = CreateText("READY", readyPanel.transform, 38f, TextAlignmentOptions.Center);
        Stretch(readyStateText.rectTransform);

        pausePanel = CreatePanel("Pause", playfield, new Color(0f, 0f, 0f, 0.52f));
        pausePanel.GetComponent<Image>().raycastTarget = false;
        pauseText = CreateText("PAUSED", pausePanel.transform, 38f, TextAlignmentOptions.Center);
        Stretch(pauseText.rectTransform);

        gameOverPanel = CreatePanel("Game Over", playfield, new Color(0f, 0f, 0f, 0.75f));
        TMP_Text gameOverTitle = CreateText("GAME OVER", gameOverPanel.transform, 38f, TextAlignmentOptions.Center);
        SetCenteredRect(gameOverTitle.rectTransform, new Vector2(0f, 88f), new Vector2(420f, 56f));
        gameOverScoreText = CreateText("SCORE", gameOverPanel.transform, 18f, TextAlignmentOptions.Center);
        SetCenteredRect(gameOverScoreText.rectTransform, new Vector2(0f, 36f), new Vector2(360f, 32f));
        gameOverHighScoreText = CreateText("HIGH SCORE", gameOverPanel.transform, 18f, TextAlignmentOptions.Center);
        SetCenteredRect(gameOverHighScoreText.rectTransform, new Vector2(0f, 4f), new Vector2(360f, 32f));
        Button restartButton = CreateButton("RESTART", gameOverPanel.transform, new Vector2(-102f, -67f), new Vector2(170f, 46f));
        Button titleButton = CreateButton("TITLE", gameOverPanel.transform, new Vector2(102f, -67f), new Vector2(170f, 46f));
        restartButton.onClick.AddListener(RestartGame);
        titleButton.onClick.AddListener(ReturnToTitle);
    }

    private RectTransform CreatePlayer(Transform parent)
    {
        GameObject player = CreateUiObject("Player", parent);
        Image image = player.AddComponent<Image>();
        image.sprite = playerSprite;
        image.color = Color.white;
        image.preserveAspect = playerSprite != null;
        image.raycastTarget = false;
        RectTransform rect = (RectTransform)player.transform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);

        if (playerSprite == null)
        {
            GameObject dot = CreateUiObject("Hitbox Dot", rect);
            Image dotImage = dot.AddComponent<Image>();
            dotImage.color = new Color(1f, 0.08f, 0.02f, 1f);
            dotImage.raycastTarget = false;
            RectTransform dotRect = (RectTransform)dot.transform;
            dotRect.anchorMin = dotRect.anchorMax = new Vector2(0.5f, 0.5f);
            dotRect.anchoredPosition = Vector2.zero;
            dotRect.sizeDelta = new Vector2(3f, 3f);
        }

        return rect;
    }

    private static RectTransform CreateLayer(string name, Transform parent)
    {
        RectTransform rect = (RectTransform)CreateUiObject(name, parent).transform;
        Stretch(rect);
        return rect;
    }

    private static GameObject CreatePanel(string name, Transform parent, Color color)
    {
        GameObject panel = CreateUiObject(name, parent);
        RectTransform rect = (RectTransform)panel.transform;
        Stretch(rect);
        Image image = panel.AddComponent<Image>();
        image.color = color;
        return panel;
    }

    private Button CreateButton(string label, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject buttonObject = CreateUiObject(label, parent);
        RectTransform rect = (RectTransform)buttonObject.transform;
        SetCenteredRect(rect, position, size);
        Image image = buttonObject.AddComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0f);
        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        TMP_Text text = CreateText(label, buttonObject.transform, 18f, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        DodgeButtonHoverScale hoverScale = buttonObject.AddComponent<DodgeButtonHoverScale>();
        hoverScale.Initialize(text.rectTransform, 1.3f);
        return button;
    }

    private TMP_Text CreateText(string value, Transform parent, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject textObject = CreateUiObject(value, parent);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        if (interfaceFont != null)
            text.font = interfaceFont;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = 5;
        gameObject.transform.SetParent(parent, false);
        return gameObject;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    private static void SetCenteredRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        SetRect(rect, position, size, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
    }

    private static void SetRect(RectTransform rect, Vector2 position, Vector2 size, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(anchorMin.x, anchorMin.y);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
