using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class GameBehavior : MonoBehaviour
{
    // Variables untuk menyimpan data game
    private int _itemsCollected = 0;
    private int _playerHP = 10;

    public int MaxItems;

    // Referensi UI
    public TMP_Text HealthText;
    public TMP_Text ItemText;
    public TMP_Text ProgressText;

    public Button WinButton;

    // ===== Tambahan 4.6 =====
    public Button LossButton;

    // ===== POLISH =====
    [Header("Polish")]
    public int MaxHP = 10;
    [Tooltip("After getting hit the player can't be hit again for this long")]
    public float HurtInvincibility = 0.9f;
    [Tooltip("Optional: when set, collecting every item opens this gate and you win by walking through it")]
    public LHExitGate ExitGate;
    [Tooltip("Slow motion just before the win / lose screen")]
    public float EndSlowMotion = 0.9f;

    public static GameBehavior Instance { get; private set; }
    /// <summary>False on the title screen and after winning or losing.</summary>
    public static bool IsPlaying => Instance == null || (Instance.Started && !Instance.IsOver);
    public static int ShotsFired, ShotsHit;
    /// <summary>Editor testing only (Tools > Polish > Test): the player can't be hurt.</summary>
    public static bool DebugGodMode;

    public bool Started { get; private set; } = true;
    public bool IsOver { get; private set; }
    public bool Won { get; private set; }
    public int EnemiesDefeated { get; private set; }
    public int EnemiesTotal { get; private set; }
    public float PlayTime { get; private set; }
    public float LastHurtTime { get; private set; } = -10f;
    public bool AllItemsFound => _itemsCollected >= MaxItems;

    public event System.Action<int, int> ItemsChanged;   // (collected, max)
    public event System.Action<int, int> HPChanged;      // (hp, change)
    public event System.Action<string> Message;
    public event System.Action<bool> GameEnded;          // true = won
    public event System.Action EnemiesChanged;

    private MyPlayerBehaviour _player;

    void Awake()
    {
        Instance = this;
        ShotsFired = 0;
        ShotsHit = 0;
        _playerHP = MaxHP;
        Time.timeScale = 1f;
        EnemiesTotal = FindObjectsOfType<EnemyBehavior>().Length;
    }

    void Start()
    {
        // Initialize UI display
        if (ItemText != null) ItemText.text = "Items: " + _itemsCollected;
        if (HealthText != null) HealthText.text = "Health: " + _playerHP;

        // Sembunyikan Win Button di awal
        if (WinButton != null)
            WinButton.gameObject.SetActive(false);

        // ===== Tambahan 4.6 =====
        // Sembunyikan Loss Button di awal
        if (LossButton != null)
            LossButton.gameObject.SetActive(false);

        GameObject p = GameObject.Find("Player");
        if (p != null) _player = p.GetComponent<MyPlayerBehaviour>();
    }

    void Update()
    {
        if (IsPlaying) PlayTime += Time.deltaTime;
    }

    /// <summary>POLISH: the title screen calls this to wait for the player before starting.</summary>
    public void SetStarted(bool started)
    {
        Started = started;
    }

    // ITEM SYSTEM //
    public int Items
    {
        get { return _itemsCollected; }
        set
        {
            _itemsCollected = value;
            if (ItemText != null) ItemText.text = "Items: " + _itemsCollected;
            ItemsChanged?.Invoke(_itemsCollected, MaxItems);

            // Jika semua item terkumpul
            if (_itemsCollected >= MaxItems)
            {
                if (ExitGate != null)
                {
                    // POLISH: open the gate, the player still has to reach it
                    ExitGate.Open();
                    UpdateScene("All power cells found! Get to the exit gate!");
                }
                else
                {
                    UpdateScene("You've found all the items!");
                    EndGame(true);
                }
            }
            else
            {
                int remaining = MaxItems - _itemsCollected;

                UpdateScene("Item found, only " + remaining + " more to go!");
            }
        }
    }

    // HP SYSTEM
    public int HP
    {
        get { return _playerHP; }

        set
        {
            int change = value - _playerHP;
            _playerHP = Mathf.Clamp(value, 0, MaxHP);

            if (HealthText != null) HealthText.text = "Health: " + _playerHP;

            Debug.LogFormat("Lives: {0}", _playerHP);
            HPChanged?.Invoke(_playerHP, change);

            // ===== Tambahan 4.6 =====
            // Cek Game Over
            if (_playerHP <= 0)
            {
                UpdateScene("You want another life with that?");
                EndGame(false);
            }
            else if (change < 0)
            {
                UpdateScene("Ouch... that got hurt.");
            }
        }
    }

    /// <summary>POLISH: enemies call this. Gives a short invincibility so one touch = one hit.</summary>
    public bool DamagePlayer(int amount, Vector3 from, float knockback)
    {
        if (IsOver || DebugGodMode || Time.time - LastHurtTime < HurtInvincibility) return false;
        LastHurtTime = Time.time;
        if (_player != null) _player.OnHurt(from, knockback);
        LHAudio.Play("player_hurt", 0.9f, 0.06f);
        CameraBehavior.Shake(0.45f);
        CameraBehavior.Kick(-1.5f, Random.Range(-1.5f, 1.5f), -2f);
        HP -= amount;
        return true;
    }

    public void Heal(int amount)
    {
        if (IsOver) return;
        HP = Mathf.Min(MaxHP, HP + amount);
        UpdateScene("Repaired! +" + amount + " health");
    }

    /// <summary>POLISH (challenge mode): extra drones joined the fight, so the "drones down" total grows.</summary>
    public void AddEnemies(int count)
    {
        EnemiesTotal += count;
        EnemiesChanged?.Invoke();
    }

    public void EnemyDefeated(EnemyBehavior e)
    {
        EnemiesDefeated++;
        EnemiesChanged?.Invoke();
    }

    /// <summary>POLISH: the exit gate calls this when the player walks through it.</summary>
    public void ReachedExit()
    {
        if (IsOver || !AllItemsFound) return;
        UpdateScene("You escaped!");
        EndGame(true);
    }

    private void EndGame(bool won)
    {
        if (IsOver) return;
        IsOver = true;
        Won = won;
        StartCoroutine(EndRoutine(won));
    }

    private IEnumerator EndRoutine(bool won)
    {
        LHAudio.Play(won ? "win" : "lose", 0.9f, 0f);
        // a moment of slow motion so the ending can be seen
        Time.timeScale = 0.3f;
        yield return new WaitForSecondsRealtime(EndSlowMotion);
        Time.timeScale = 0f;

        // POLISH: free the mouse so the buttons can be clicked
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        GameEnded?.Invoke(won);
        // the old buttons (used when the new end screen is not in the scene)
        if (GameEnded == null || GameEnded.GetInvocationList().Length == 0)
        {
            if (won && WinButton != null) WinButton.gameObject.SetActive(true);
            if (!won && LossButton != null) LossButton.gameObject.SetActive(true);
        }
    }

    // ==========================
    // UPDATE STATUS TEXT
    // ==========================
    public void UpdateScene(string updatedText)
    {
        if (ProgressText != null) ProgressText.text = updatedText;
        Message?.Invoke(updatedText);
    }

    public void ShowMessage(string text)
    {
        UpdateScene(text);
    }

    // ==========================
    // RESTART GAME
    // ==========================
    public void RestartScene()
    {
        // POLISH: reset time first so the new scene starts at normal speed
        Debug.Log("[Polish] Restarting the level");
        Time.timeScale = 1f;
        SceneManager.LoadScene("SampleScene3DOnly");
    }
}
