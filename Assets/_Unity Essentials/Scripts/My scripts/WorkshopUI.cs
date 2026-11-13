// Scene-specific UI adapter. Keep this component's Canvas active; hide child panels.
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public class WorkshopUI : MonoBehaviour
{
    [Header("Panels present in this scene; leave the others empty")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject hudPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private GameObject gameOverPanel;

    [Header("Optional TextMeshPro labels")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text livesText;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text volumeText;
    [SerializeField] private TMP_Text victoryText;
    [SerializeField] private TMP_Text gameOverText;

    [Header("Optional sliders")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Slider healthSlider;
    [SerializeField] private Slider timerSlider;

    private WorkshopGameManager manager;
    private GameObject lastFocusPanel;
    private bool settingsOpen;
    private bool resumeAfterSettings;
    private bool warnedMissingManager;

    private void OnEnable()
    {
        BindManager();
        Refresh();
    }

    private void Start()
    {
        // All scene Awake calls have now run, regardless of their relative order.
        BindManager();
        Refresh();
    }

    private void BindManager()
    {
        WorkshopGameManager next = WorkshopGameManager.Instance;
        if (manager == next) return;
        UnbindManager();
        manager = next;
        if (manager != null)
        {
            manager.Changed += Refresh;
            warnedMissingManager = false;
        }
    }

    private bool Ready()
    {
        BindManager();
        if (manager != null) return true;
        if (!warnedMissingManager)
        {
            Debug.LogError("Add WorkshopGameManager to a top-level GameManager object before testing these UI actions.", this);
            warnedMissingManager = true;
        }
        return false;
    }

    private void UnbindManager()
    {
        if (manager != null) manager.Changed -= Refresh;
        manager = null;
    }

    private void OnDisable() => UnbindManager();
    private void OnDestroy() => UnbindManager();

    public void StartGame()
    {
        if (Ready()) manager.StartNewGame();
    }

    public void RestartGame()
    {
        if (Ready()) manager.RestartGame();
    }

    public void ReturnToMenu()
    {
        if (Ready()) manager.ReturnToMainMenu();
    }

    public void PauseGame()
    {
        if (!Ready()) return;
        settingsOpen = false;
        resumeAfterSettings = false;
        manager.Pause();
        Refresh();
    }

    public void ResumeGame()
    {
        if (!Ready()) return;
        settingsOpen = false;
        resumeAfterSettings = false;
        manager.Resume();
        Refresh();
    }

    public void OpenSettings()
    {
        if (!Ready() || settingsOpen) return;
        resumeAfterSettings = manager.State == WorkshopRunState.Playing;
        settingsOpen = true;
        if (resumeAfterSettings) manager.Pause();
        Refresh();
    }

    public void CloseSettings()
    {
        if (!Ready()) return;
        settingsOpen = false;
        manager.SaveSettings();
        bool shouldResume = resumeAfterSettings;
        resumeAfterSettings = false;
        if (shouldResume) manager.Resume();
        Refresh();
    }

    public void MissTarget()
    {
        if (Ready()) manager.RegisterMiss("missed the target");
    }

    public void SetVolume(float value)
    {
        if (Ready()) manager.SetVolume(value);
    }

    public void PlayTestSound()
    {
        if (Ready()) manager.PlayTestSound();
    }

    public void QuitGame()
    {
        if (Ready()) manager.SaveSettings();
        Time.timeScale = 1f;
#if UNITY_EDITOR
        Debug.Log("Quit requested. A built desktop player closes; the Editor stays open for your inspection.", this);
#else
        Application.Quit();
#endif
    }

    private void Refresh()
    {
        if (manager == null) return;
        WorkshopRunState state = manager.State;
        SetPanel(mainMenuPanel, state == WorkshopRunState.MainMenu && !settingsOpen);
        SetPanel(hudPanel, state == WorkshopRunState.Playing || state == WorkshopRunState.Paused);
        SetPanel(pausePanel, state == WorkshopRunState.Paused && !settingsOpen);
        SetPanel(settingsPanel, settingsOpen);
        SetPanel(victoryPanel, state == WorkshopRunState.Victory && !settingsOpen);
        SetPanel(gameOverPanel, state == WorkshopRunState.GameOver && !settingsOpen);

        if (scoreText != null) scoreText.text = $"Score: {manager.Score}/{manager.TargetCount}";
        if (livesText != null) livesText.text = $"Lives: {manager.Lives}";
        if (timerText != null) timerText.text = $"Time: {Mathf.CeilToInt(manager.TimeRemaining)}";
        if (volumeText != null) volumeText.text = $"Volume: {Mathf.RoundToInt(manager.Volume * 100f)}%";
        if (victoryText != null) victoryText.text = $"Victory!\n{manager.OutcomeMessage}\nScore: {manager.Score}";
        if (gameOverText != null) gameOverText.text = $"Game over\n{manager.OutcomeMessage}\nScore: {manager.Score}";

        if (volumeSlider != null)
        {
            volumeSlider.minValue = 0f;
            volumeSlider.maxValue = 1f;
            volumeSlider.wholeNumbers = false;
            volumeSlider.SetValueWithoutNotify(manager.Volume); // Avoid a slider-event feedback loop.
        }
        if (healthSlider != null)
        {
            healthSlider.minValue = 0f;
            healthSlider.maxValue = manager.MaxLives;
            healthSlider.wholeNumbers = true;
            healthSlider.interactable = false;
            healthSlider.SetValueWithoutNotify(manager.Lives);
        }
        if (timerSlider != null)
        {
            timerSlider.minValue = 0f;
            timerSlider.maxValue = manager.RoundLength;
            timerSlider.wholeNumbers = false;
            timerSlider.interactable = false;
            timerSlider.SetValueWithoutNotify(manager.TimeRemaining);
        }

        GameObject focusPanel = settingsOpen ? settingsPanel
            : state == WorkshopRunState.MainMenu ? mainMenuPanel
            : state == WorkshopRunState.Paused ? pausePanel
            : state == WorkshopRunState.Victory ? victoryPanel
            : state == WorkshopRunState.GameOver ? gameOverPanel
            : hudPanel;
        // Timer Changed events keep the current keyboard/slider focus. A newly
        // shown panel gets a usable selection instead of leaving it hidden.
        if (focusPanel != lastFocusPanel && EventSystem.current != null)
        {
            lastFocusPanel = focusPanel;
            EventSystem.current.SetSelectedGameObject(null);
            if (focusPanel != null)
            {
                foreach (Selectable control in focusPanel.GetComponentsInChildren<Selectable>(false))
                {
                    if (!control.isActiveAndEnabled || !control.IsInteractable()) continue;
                    control.Select();
                    break;
                }
            }
        }
    }

    private static void SetPanel(GameObject panel, bool visible)
    {
        if (panel != null && panel.activeSelf != visible) panel.SetActive(visible);
    }
}
