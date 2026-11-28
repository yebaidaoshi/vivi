using Player;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 全局鼠标光标：
/// - 游玩中（场景里有 PlayerController、不在过场、暂停菜单没开）→ MousePointer（准星）
/// - 其它时候（主菜单 / 对话 / 过场 / ESC 菜单打开）→ Cursor_Arrow（金色箭头）
/// 用 Resources/UI/Cursor 下的两张 Cursor 类型贴图，启动时自动创建，不需要摆在场景里。
/// </summary>
public class GameCursor : MonoBehaviour
{
    private const string ArrowPath = "UI/Cursor/Cursor_Arrow";
    private const string PointerPath = "UI/Cursor/MousePointer";

    private static GameCursor _instance;
    private static readonly Vector2 ArrowHotspot = new Vector2(32f, 32f);
    private static readonly Vector2 PointerHotspot = new Vector2(32f, 32f);

    private Texture2D _arrow;
    private Texture2D _pointer;
    private bool _texturesLoaded;
    private PlayerController _player;
    private int _lastMode = -1; // -1 未设置 / 0 箭头 / 1 准星
    private float _nextFindTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        if (_instance != null) return;

        var go = new GameObject("[Game Cursor]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GameCursor>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        FindPlayer();
        _lastMode = -1;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_instance == this) _instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        FindPlayer();
        _lastMode = -1;
    }

    private void Update()
    {
        // 场景里的玩家可能晚一点生成：没找到时每 0.5 秒再找一次
        if (_player == null && Time.unscaledTime >= _nextFindTime)
        {
            FindPlayer();
            _nextFindTime = Time.unscaledTime + 0.5f;
        }

        int mode = WantPointer() ? 1 : 0;
        if (mode == _lastMode) return;
        _lastMode = mode;
        Apply();
    }

    private bool WantPointer()
    {
        if (_player == null) return false;
        if (_player.cutsceneMode) return false;
        if (PauseMenu.IsOpen) return false;
        return true;
    }

    private void FindPlayer()
    {
        _player = FindObjectOfType<PlayerController>();
    }

    private void Apply()
    {
        if (!_texturesLoaded)
        {
            _texturesLoaded = true;
            _arrow = Resources.Load<Texture2D>(ArrowPath);
            _pointer = Resources.Load<Texture2D>(PointerPath);

            if (_arrow == null && _pointer == null)
                Debug.LogWarning("[GameCursor] 没找到 Resources/UI/Cursor 下的光标贴图，使用系统默认光标。");
        }

        Texture2D texture = _lastMode == 1 ? _pointer : _arrow;
        if (texture != null)
        {
            Cursor.SetCursor(texture, _lastMode == 1 ? PointerHotspot : ArrowHotspot, CursorMode.Auto);
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }
}
