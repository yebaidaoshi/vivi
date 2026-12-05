using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 运行时滤镜预览面板：按 <b>F8</b> 开关（只在有 <see cref="Player.PlayerController"/> 的游玩场景里创建）。
///
/// - 面板列出 <see cref="PostFXLibrary"/> 里的全部滤镜（原作 56 个），点一下立刻套到画面上；
/// - 用的是**自己临时建的一个 preview Volume**（priority 500），所以：
///   - 不会改场景里你自己的 Volume；
///   - 场景里有没有滤镜都能预览；
///   - 关掉面板（F8）或按「退出预览」，画面立刻回到场景原本的样子；
/// - 选中的会记进 PlayerPrefs（<c>vivi.postfx.filter</c>）——**只在场景自己没有 Volume、也没有
///   <c>Resources/PostFX/&lt;场景名&gt;.asset</c> 时**才会在下次进场景时自动用上，不会盖掉你摆好的场景。
///
/// 这是调试/预览用的 IMGUI，不属于正式 UI；发布前把 <see cref="Enabled"/> 设 false 或删掉脚本即可。
/// </summary>
public class PostFXPicker : MonoBehaviour
{
    public static bool Enabled = true;

    private const string PreviewName = "[FX Preview Volume]";

    private bool _open;
    private Vector2 _scroll;
    private Volume _preview;
    private string _current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!Enabled) return;
        if (FindObjectOfType<Player.PlayerController>() == null) return;
        if (FindObjectOfType<PostFXPicker>() != null) return;
        var go = new GameObject("[PostFX Picker]");
        DontDestroyOnLoad(go);
        go.AddComponent<PostFXPicker>();
        Debug.Log("[PostFXPicker] 已创建：按 F8 打开滤镜面板（" + PostFXLibrary.Names.Length + " 个滤镜）");
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F8))
        {
            _open = !_open;
            if (!_open) ClearPreview();
            Debug.Log("[PostFXPicker] " + (_open ? "打开" : "关闭"));
        }

        if (!_open) return;
        if (Input.GetKeyDown(KeyCode.RightArrow)) Step(1);
        if (Input.GetKeyDown(KeyCode.LeftArrow)) Step(-1);
    }

    private void OnDestroy() { ClearPreview(); }

    private void Step(int delta)
    {
        string[] names = PostFXLibrary.Names;
        if (names.Length == 0) return;
        int idx = System.Array.IndexOf(names, _current);
        if (idx < 0) idx = 0;
        idx = (idx + delta + names.Length) % names.Length;
        Preview(names[idx]);
    }

    private void Preview(string name)
    {
        VolumeProfile p = PostFXLibrary.Find(name);
        if (p == null) return;

        if (_preview == null)
        {
            var go = new GameObject(PreviewName);
            go.layer = 0;
            DontDestroyOnLoad(go);
            _preview = go.AddComponent<Volume>();
            _preview.isGlobal = true;
            _preview.priority = 500f;   // 高于场景自己的 Volume（一般 0）、也高于 GamePostFX（0）
            _preview.blendDistance = 0f;
        }
        _preview.weight = 1f;
        _preview.sharedProfile = p;
        _current = name;
        Debug.Log("[PostFXPicker] 预览滤镜：" + name);
    }

    private void ClearPreview()
    {
        if (_preview != null)
        {
            Destroy(_preview.gameObject);
            _preview = null;
        }
        _current = null;
    }

    private void OnGUI()
    {
        if (!_open) return;

        GUILayout.BeginArea(new Rect(12f, 12f, 330f, Screen.height - 24f), GUI.skin.box);

        GUILayout.Label("滤镜库预览（F8 关闭 / ←→ 切换 / 只影响画面，不改场景）");
        GUILayout.Label("预览中： " + (string.IsNullOrEmpty(_current) ? "(场景原样)" : _current));
        GUILayout.Label("记住的选择： " + (string.IsNullOrEmpty(PostFXLibrary.SavedName) ? "(无)" : PostFXLibrary.SavedName));

        _scroll = GUILayout.BeginScrollView(_scroll, false, true, GUILayout.ExpandHeight(true));
        string[] names = PostFXLibrary.Names;
        for (int i = 0; i < names.Length; i++)
        {
            bool selected = names[i] == _current;
            if (GUILayout.Button((selected ? "● " : "   ") + names[i]))
                Preview(names[i]);
        }
        GUILayout.EndScrollView();

        if (GUILayout.Button("记住这个（下次进没有 Volume 的场景时用它）"))
        {
            PostFXLibrary.Save(_current);
            Debug.Log("[PostFXPicker] 记住滤镜：" + _current);
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("退出预览")) ClearPreview();
        if (GUILayout.Button("忘掉选择")) { PostFXLibrary.Save(null); ClearPreview(); }
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }
}

