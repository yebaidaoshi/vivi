#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 「给当前场景挑滤镜」的小窗口：`Tools/Vivi/画面/当前场景滤镜…`
///
/// 三种用法（按需要选一种，都写进场景/资产里，不需要记路径）：
/// 1. <b>场景里放 Global Volume</b>（推荐，最直观）：场景里会多一个 `Scene Volume`，Inspector 里能直接改、能撤销。
///    场景里一旦有自己的全局 Volume，<c>GamePostFX</c> 就不会再加默认那套。
/// 2. <b>固定用某个滤镜</b>：把选中的滤镜复制成 <c>Resources/PostFX/&lt;场景名&gt;.asset</c>，
///    以后这个场景用它（优先级最高，F8 面板也盖不掉）。
/// 3. <b>分区滤镜</b>：在场景里放一个 Box Volume（非 Global）+ Blend Distance，
///    走进去自动淡入 —— 原作就是这么干的（AlpsPartB 的 `AlpsPartA 2`→`AlpsPartA 1`、ImpFatTongue 的三段）。
/// </summary>
public class PostFXSceneTool : EditorWindow
{
    private const string LibraryDir = "Assets/Resources/PostFX/Library";
    private const string SceneProfileDir = "Assets/Resources/PostFX";

    private List<VolumeProfile> _profiles = new List<VolumeProfile>();
    private string[] _names = new string[0];
    private int _index;
    private float _blend = 5f;
    private Vector2 _scroll;

    [MenuItem("Tools/Vivi/画面/当前场景滤镜…")]
    public static void Open()
    {
        var win = GetWindow<PostFXSceneTool>(false, "场景滤镜", true);
        win.minSize = new Vector2(420, 420);
        win.Reload();
        win.Show();
    }

    private void OnEnable() { Reload(); }

    private void Reload()
    {
        _profiles.Clear();
        foreach (var guid in AssetDatabase.FindAssets("t:VolumeProfile", new[] { LibraryDir }))
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(guid));
            if (p != null) _profiles.Add(p);
        }
        _profiles.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        _names = new string[_profiles.Count];
        for (int i = 0; i < _profiles.Count; i++) _names[i] = _profiles[i].name;
    }

    private void OnGUI()
    {
        string scenePath = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path;
        string sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);

        EditorGUILayout.LabelField("当前场景", string.IsNullOrEmpty(sceneName) ? "(未保存的新场景)" : sceneName);
        var sceneAsset = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SceneProfileDir + "/" + sceneName + ".asset");
        EditorGUILayout.LabelField("场景专属 profile", sceneAsset != null ? sceneAsset.name + "（存在，优先级最高）" : "（没有）");

        GUILayout.Space(8);
        if (_names.Length == 0)
        {
            EditorGUILayout.HelpBox("没找到滤镜库：" + LibraryDir + "\n先跑 报告数据\\_import_all_postfx.py", MessageType.Warning);
            if (GUILayout.Button("重新扫描")) Reload();
            return;
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Height(200));
        _index = GUILayout.SelectionGrid(_index, _names, 2);
        EditorGUILayout.EndScrollView();

        VolumeProfile picked = (_index >= 0 && _index < _profiles.Count) ? _profiles[_index] : null;
        EditorGUILayout.LabelField("选中", picked != null ? picked.name : "（无）");

        GUILayout.Space(6);
        using (new EditorGUI.DisabledScope(picked == null))
        {
            if (GUILayout.Button("① 在场景里放一个 Global Volume（用这个滤镜）", GUILayout.Height(28)))
                AddVolume(picked, false);

            if (GUILayout.Button("② 在这个场景固定用它（写 Resources/PostFX/" + sceneName + ".asset）", GUILayout.Height(28)))
                PinToScene(picked, sceneName);

            _blend = EditorGUILayout.Slider("分区 Blend Distance", _blend, 0f, 30f);
            if (GUILayout.Button("③ 放一个分区 Volume（Box，走进去淡入）", GUILayout.Height(28)))
                AddVolume(picked, true);
        }

        GUILayout.Space(8);
        if (GUILayout.Button("移除本场景所有的 Volume"))
            RemoveAllVolumes();

        if (GUILayout.Button("删掉本场景的固定 profile（如果存在）"))
            DeleteSceneProfile(sceneName);

        EditorGUILayout.HelpBox(
            "① 最简单：场景里多一个 Scene Volume，Inspector 能直接改，Ctrl+Z 可撤销。\n" +
            "② 不往场景里加东西，但以后 F8 面板盖不掉它。\n" +
            "③ 做「小暗间 → 开阔亮处」这种切换：Box 的范围就是区域，Blend Distance 是过渡带。",
            MessageType.Info);
    }

    // ------------------------------------------------------------------

    private static void AddVolume(VolumeProfile profile, bool local)
    {
        var go = new GameObject(local ? "Zone Volume (" + profile.name + ")" : "Scene Volume (" + profile.name + ")");
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = !local;
        vol.priority = 0f;
        vol.weight = 1f;
        vol.sharedProfile = profile;

        if (local)
        {
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(20f, 12f, 5f);
            box.isTrigger = true;
            vol.blendDistance = 5f;
        }

        // 放到 Scene 视图的焦点位置（没有就原点）
        var sv = SceneView.lastActiveSceneView;
        go.transform.position = sv != null ? sv.pivot : Vector3.zero;

        Undo.RegisterCreatedObjectUndo(go, "Add PostFX Volume");
        Selection.activeGameObject = go;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
    }

    private static void PinToScene(VolumeProfile profile, string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            EditorUtility.DisplayDialog("场景还没保存", "先保存场景（Ctrl+S）再固定滤镜。", "好");
            return;
        }
        string src = AssetDatabase.GetAssetPath(profile);
        string dst = SceneProfileDir + "/" + sceneName + ".asset";
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(dst) != null)
        {
            if (!EditorUtility.DisplayDialog("已经存在", dst + " 已存在，覆盖吗？", "覆盖", "取消")) return;
            AssetDatabase.DeleteAsset(dst);
        }
        if (!AssetDatabase.CopyAsset(src, dst))
        {
            EditorUtility.DisplayDialog("失败", "复制失败：" + src + " -> " + dst, "好");
            return;
        }
        AssetDatabase.Refresh();
        Debug.Log("[PostFXSceneTool] 这个场景固定用滤镜 " + profile.name + " -> " + dst);
    }

    private static void DeleteSceneProfile(string sceneName)
    {
        string dst = SceneProfileDir + "/" + sceneName + ".asset";
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(dst) == null)
        {
            EditorUtility.DisplayDialog("没有", "这个场景没有固定 profile。", "好");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.Refresh();
        Debug.Log("[PostFXSceneTool] 已删除 " + dst);
    }

    private static void RemoveAllVolumes()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        var found = new List<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var v in root.GetComponentsInChildren<Volume>(true))
                if (v != null) found.Add(v.gameObject);
        }
        if (found.Count == 0)
        {
            EditorUtility.DisplayDialog("没有", "这个场景里没有 Volume。", "好");
            return;
        }
        if (!EditorUtility.DisplayDialog("确认", "删掉这 " + found.Count + " 个 Volume？", "删", "取消")) return;
        foreach (var go in found) Undo.DestroyObjectImmediate(go);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
    }
}
#endif
