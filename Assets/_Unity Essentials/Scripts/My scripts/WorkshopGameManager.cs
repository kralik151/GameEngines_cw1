// Signal Sprint teaching example. Use with the matching setup contract and UI guide.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum WorkshopRunState { MainMenu, Playing, Paused, Victory, GameOver }

[RequireComponent(typeof(AudioSource))]
public class WorkshopGameManager : MonoBehaviour
{
    public static WorkshopGameManager Instance { get; private set; }

    [Header("Scenes in the active Build Profile")]
    [SerializeField] private string mainMenuScene = "MainMenu";
    [SerializeField] private string gameScene = "Game";

    [Header("Round rules")]
    [SerializeField, Min(1)] private int targetsToWin = 5;
    [SerializeField, Min(1f)] private float roundSeconds = 20f;
    [SerializeField, Min(1)] private int startingLives = 3;

    public event Action Changed;
    public WorkshopRunState State { get; private set; } = WorkshopRunState.MainMenu;
    public int Score { get; private set; }
    public int Lives { get; private set; }
    public float TimeRemaining { get; private set; }
    public int TargetCount => targetsToWin;
    public int MaxLives => startingLives;
    public float RoundLength => roundSeconds;
    public float Volume => volume;
    public string OutcomeMessage { get; private set; } = "";

    private const string VolumeKey = "CIS2703.SignalSprint.Volume.v1";
    private bool ownsSingleton;
    private bool sceneInitialised;
    private float volume;
    private AudioSource soundSource;
    private AudioClip hitTone;
    private AudioClip missTone;
    private AudioClip testTone;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ownsSingleton = true;
        DontDestroyOnLoad(gameObject); // Keep this object, not either scene Canvas.
        targetsToWin = Mathf.Max(1, targetsToWin);
        startingLives = Mathf.Max(1, startingLives);
        roundSeconds = Mathf.Max(1f, roundSeconds);
        Lives = startingLives;
        TimeRemaining = roundSeconds;
        volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.75f));
        AudioListener.volume = volume;

        soundSource = GetComponent<AudioSource>();
        soundSource.playOnAwake = false;
        soundSource.spatialBlend = 0f; // UI feedback should not depend on world distance.
        hitTone = CreateTone("Signal Sprint hit", 880f, 0.09f);
        missTone = CreateTone("Signal Sprint miss", 220f, 0.14f);
        testTone = CreateTone("Signal Sprint volume test", 660f, 0.20f);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        // Also supports inserting the manager or starting directly in Game.
        if (ownsSingleton && !sceneInitialised)
            ConfigureForScene(SceneManager.GetActiveScene());
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ConfigureForScene(scene);
    }

    private void ConfigureForScene(Scene scene)
    {
        sceneInitialised = true;
        Time.timeScale = 1f;
        Score = 0;
        Lives = startingLives;
        TimeRemaining = roundSeconds;
        OutcomeMessage = "";
        State = scene.name == gameScene
            ? WorkshopRunState.Playing
            : WorkshopRunState.MainMenu;
        Debug.Log($"Signal Sprint: {State}; score={Score}; lives={Lives}; time={TimeRemaining:F1}s.", this);
        Notify();
    }

    private void Update()
    {
        if (!ownsSingleton || State != WorkshopRunState.Playing) return;
        TimeRemaining = Mathf.Max(0f, TimeRemaining - Time.deltaTime);
        if (TimeRemaining <= 0f)
        {
            EndRun(WorkshopRunState.GameOver, "Time ran out. Try another round.");
            return;
        }
        Notify(); // The view receives updated timer state; it does not own the timer.
    }

    public void StartNewGame()
    {
        LoadScene(gameScene);
    }

    public void RestartGame()
    {
        LoadScene(gameScene); // Reloading also replaces the target and its expiry state.
    }

    public void ReturnToMainMenu()
    {
        LoadScene(mainMenuScene);
    }

    private void LoadScene(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Add the saved scene '{sceneName}' to the active Build Profile scene list first.", this);
            return;
        }
        SaveSettings();
        Time.timeScale = 1f; // A scene must not inherit the previous pause.
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    public void Pause()
    {
        if (State != WorkshopRunState.Playing) return;
        State = WorkshopRunState.Paused;
        Time.timeScale = 0f;
        Debug.Log("Signal Sprint: paused; the round and target timers are frozen.", this);
        Notify();
    }

    public void Resume()
    {
        if (State != WorkshopRunState.Paused) return;
        State = WorkshopRunState.Playing;
        Time.timeScale = 1f;
        Debug.Log("Signal Sprint: resumed.", this);
        Notify();
    }

    public bool RegisterHit()
    {
        if (State != WorkshopRunState.Playing) return false;
        Score++;
        Play(hitTone);
        Debug.Log($"Signal Sprint: hit; score={Score}/{targetsToWin}; lives={Lives}; time={TimeRemaining:F1}s.", this);
        if (Score >= targetsToWin)
            EndRun(WorkshopRunState.Victory, $"You collected {targetsToWin} signals in time!");
        else
            Notify();
        return true;
    }

    public bool RegisterMiss(string reason)
    {
        if (State != WorkshopRunState.Playing) return false;
        Lives = Mathf.Max(0, Lives - 1);
        Play(missTone);
        Debug.Log($"Signal Sprint: {reason}; lives={Lives}; score={Score}; time={TimeRemaining:F1}s.", this);
        if (Lives <= 0)
            EndRun(WorkshopRunState.GameOver, "No lives remaining. Try another round.");
        else
            Notify();
        return true;
    }

    private void EndRun(WorkshopRunState outcome, string message)
    {
        State = outcome;
        OutcomeMessage = message;
        Time.timeScale = 1f;
        Debug.Log($"Signal Sprint: {State}; {message} Final score={Score}.", this);
        Notify();
    }

    public void SetVolume(float value)
    {
        volume = Mathf.Clamp01(value);
        AudioListener.volume = volume;
        PlayerPrefs.SetFloat(VolumeKey, volume); // In-memory update while dragging.
        Notify();
    }

    public void SaveSettings()
    {
        PlayerPrefs.SetFloat(VolumeKey, volume);
        PlayerPrefs.Save(); // Save on close/navigation rather than writing disk every drag tick.
    }

    public void PlayTestSound()
    {
        Play(testTone);
    }

    private void Play(AudioClip clip)
    {
        if (soundSource != null && clip != null) soundSource.PlayOneShot(clip);
    }

    private static AudioClip CreateTone(string name, float frequency, float duration)
    {
        const int sampleRate = 44100;
        int count = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = Mathf.Clamp01(t / 0.008f) * Mathf.Clamp01((duration - t) / 0.025f);
            samples[i] = 0.18f * envelope * Mathf.Sin(2f * Mathf.PI * frequency * t);
        }
        AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void Notify() => Changed?.Invoke();

    private void OnApplicationPause(bool paused)
    {
        if (ownsSingleton && paused) SaveSettings();
    }

    private void OnApplicationQuit()
    {
        if (ownsSingleton) SaveSettings();
    }

    private void OnDestroy()
    {
        if (!ownsSingleton) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Changed = null;
        if (Instance == this) Instance = null;
        Time.timeScale = 1f;
        if (hitTone != null) Destroy(hitTone);
        if (missTone != null) Destroy(missTone);
        if (testTone != null) Destroy(testTone);
    }
    public void CatchPlayer()
    {
        RegisterMiss("Caught by Vacuum");
    }
}
