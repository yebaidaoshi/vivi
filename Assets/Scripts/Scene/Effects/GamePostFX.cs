using Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 原作是「**每个场景一套**」后处理：48 个场景一共 56 个 VolumeProfile（`Forest1`、`Beach`、`Village`、`MENU`…），
/// 每个场景 1~7 个 Global Volume 叠着；主相机都开着 Post Processing。
/// 本脚本在运行时给「有玩家、且场景里还没有 Volume」的游玩场景补一个 Global Volume，并打开主相机后处理。
///
/// 找 profile 的顺序（和 <see cref="SceneLightingRig"/> 一致，都是「按场景名」）：
/// 1. `Resources/PostFX/&lt;场景名&gt;`（例如 `Resources/PostFX/forest.asset`）—— 这个场景自己的调色；
/// 2. 找不到就用 `Resources/PostFX/GamePostFX.asset` 当默认（= 原作 Forest1 那套）。
///
/// - 场景里已经有生效的全局 Volume（例如 Cutscene_Stage 相机上的 Main Camera Profile）时不会重复添加；
/// - 主菜单 / 纯过场（场景里没有 PlayerController）不处理，交给自己场景的 Volume。
/// </summary>
[DisallowMultipleComponent]
public class GamePostFX : MonoBehaviour
{
    private const string ProfileFolder = "PostFX/";
    private const string DefaultProfilePath = "PostFX/GamePostFX";

    private static GamePostFX _instance;

    private VolumeProfile _profile;
    private string _profileSceneName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (_instance != null) return;

        var go = new GameObject("[GamePostFX]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GamePostFX>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_instance == this) _instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Apply();
    }

    private void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        // 只处理有玩家的游玩场景；菜单 / 纯过场由它们自己的 Volume 管
        if (FindObjectOfType<PlayerController>() == null) return;

        // 场景里已经有「真正生效」的全局 Volume 就不插手（原作也是每个场景各自一套）
        // 注意：暂停菜单自己那个 MENU Volume 平时 weight = 0（不参与混合），不能算数。
        var volumes = FindObjectsOfType<Volume>(true);
        for (int i = 0; i < volumes.Length; i++)
        {
            var v = volumes[i];
            if (v == null || !v.isGlobal) continue;
            if (v.sharedProfile == null) continue;
            if (!v.enabled || v.weight <= 0.0001f) continue;
            return;
        }

        var cam = Camera.main;
        if (cam == null)
        {
            // 兜底：找一台没有 RT 的启用相机（有的场景主相机没打 MainCamera 标签）
            var cameras = FindObjectsOfType<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                var c = cameras[i];
                if (c != null && c.isActiveAndEnabled && c.targetTexture == null)
                {
                    cam = c;
                    break;
                }
            }
        }
        if (cam == null) return;

        var camData = cam.GetUniversalAdditionalCameraData();
        if (camData != null) camData.renderPostProcessing = true;

        var profile = GetProfile(scene.name);
        if (profile == null) return;

        // 先建好再激活，保证 VolumeManager 拿到的是完整状态
        var go = new GameObject("[GamePostFX Volume]");
        go.layer = 0; // 主相机的 Volume Layer Mask = Default
        go.SetActive(false);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 0f;
        volume.blendDistance = 0f;
        volume.weight = 1f;
        volume.sharedProfile = profile;
        go.SetActive(true);
    }

    /// <summary>
    /// 找调色 profile 的顺序：
    /// 1. <c>Resources/PostFX/&lt;场景名&gt;</c> —— 这个场景固定用的（最优先，想让某场景固定用某个滤镜就放这个）；
    /// 2. <c>Resources/PostFX/Library/&lt;名字&gt;</c> —— 在游戏里按 F8 的滤镜面板里选过的那个（PlayerPrefs 记住）；
    /// 3. <c>Resources/PostFX/GamePostFX</c> —— 默认（= 原作 Forest1 那套）。
    /// </summary>
    private VolumeProfile GetProfile(string sceneName)
    {
        if (_profile != null && _profileSceneName == sceneName) return _profile;

        _profile = Resources.Load<VolumeProfile>(ProfileFolder + sceneName);
        if (_profile == null) _profile = PostFXLibrary.Saved;
        if (_profile == null) _profile = Resources.Load<VolumeProfile>(DefaultProfilePath);
        if (_profile == null)
        {
            Debug.LogWarning("[GamePostFX] 没找到 Resources/" + DefaultProfilePath + "，改用代码内置的 Forest1 参数。");
            _profile = BuildFallbackProfile();
        }

        _profileSceneName = sceneName;
        return _profile;
    }

    /// <summary>原作 NewForest1 的 Forest1 那套参数（Bloom + Vignette + SplitToning）。</summary>
    private static VolumeProfile BuildFallbackProfile()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "GamePostFX (Runtime)";

        var bloom = profile.Add<Bloom>();
        bloom.active = true;
        bloom.threshold.Override(0.4f);
        bloom.intensity.Override(0.4f);
        bloom.scatter.Override(0.5f);
        bloom.clamp.Override(65472f);
        bloom.tint.Override(new Color(0.8537736f, 0.9905703f, 1f, 1f));

        var vignette = profile.Add<Vignette>();
        vignette.active = true;
        vignette.color.Override(new Color(0.106532566f, 0.17377618f, 0.3962264f, 1f));
        vignette.center.Override(new Vector2(0.5f, 0.4f));
        vignette.intensity.Override(0.5f);
        vignette.smoothness.Override(0.2f);
        vignette.rounded.Override(false);

        var splitToning = profile.Add<SplitToning>();
        splitToning.active = true;
        splitToning.shadows.Override(new Color(0.16665184f, 0.23550947f, 0.3301887f, 1f));
        splitToning.highlights.Override(new Color(0.764151f, 0.6499171f, 0.53706837f, 1f));
        splitToning.balance.Override(0f);

        return profile;
    }
}
