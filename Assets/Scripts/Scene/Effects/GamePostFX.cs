using Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 原作在每个场景里都放了一套（或几套）URP Global Volume：Bloom / Vignette / SplitToning 为主，
/// 部分场景还有 ColorAdjustments / Tonemapping / FilmGrain / LensDistortion 等；主相机也都开着 Post Processing。
/// 本脚本在运行时给「有玩家、且场景里还没有 Volume」的游玩场景补一个默认 Volume，
/// 并打开主相机的后处理，让所有场景都带上原作的色彩，不需要往每个场景里摆物体。
///
/// - 默认参数来自原作 NewForest1 的 Forest1 profile（见 Resources/PostFX/GamePostFX.asset）；
/// - 场景里已经有全局 Volume（例如 Cutscene_Stage 的 Main Camera Profile）时不会重复添加；
/// - 主菜单 / 纯过场（场景里没有 PlayerController）不处理，交给自己场景的 Volume。
/// </summary>
[DisallowMultipleComponent]
public class GamePostFX : MonoBehaviour
{
    private const string ProfilePath = "PostFX/GamePostFX";

    private static GamePostFX _instance;

    private VolumeProfile _profile;
    private bool _profileLoaded;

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

        // 场景里已经有全局 Volume 就不插手（原作也是每个场景各自一套）
        var volumes = FindObjectsOfType<Volume>(true);
        for (int i = 0; i < volumes.Length; i++)
        {
            if (volumes[i] != null && volumes[i].isGlobal) return;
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

        var profile = GetProfile();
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

    private VolumeProfile GetProfile()
    {
        if (_profileLoaded) return _profile;
        _profileLoaded = true;

        _profile = Resources.Load<VolumeProfile>(ProfilePath);
        if (_profile == null)
        {
            Debug.LogWarning("[GamePostFX] 没找到 Resources/" + ProfilePath + "，改用代码内置的 Forest1 参数。");
            _profile = BuildFallbackProfile();
        }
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
