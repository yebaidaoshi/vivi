using System.Collections.Generic;
using Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 运行时给游玩场景套一套 2D 灯光（原作 NewForest1 有 59 个 Light2D，本工程 forest 只有 2 个全局光，
/// 这是「色彩不如原作」的最大剩余原因）。
///
/// 做法：
/// - 场景里有 <see cref="PlayerController"/> 才算游玩场景；
/// - 按场景名去 <c>Resources/Lighting/&lt;场景名&gt;</c> 找 <see cref="LightRigProfile"/>（找不到就什么都不做）；
/// - 有的话先把场景里已有的 Global Light 2D 的强度/颜色改成 profile 里的值（原作森林是 0.75 左右，
///   本工程原来两个全局光都是 1 → 整片亮平）；
/// - 再按 profile 里的列表生成一批点光（<c>[Lighting Rig]</c> 物体下），每次换场景先清掉旧的。
///
/// 编辑器里（非 Play）看不到这些灯，进 Play 才有；想关掉整个系统把本脚本删掉即可。
/// </summary>
[DisallowMultipleComponent]
public class SceneLightingRig : MonoBehaviour
{
    private const string ProfileFolder = "Lighting/";

    private static SceneLightingRig _instance;

    private readonly List<GameObject> _created = new List<GameObject>();
    private readonly List<Light2D> _touchedGlobals = new List<Light2D>();
    private readonly List<bool> _savedEnabled = new List<bool>();
    private readonly List<float> _savedIntensity = new List<float>();
    private readonly List<Color> _savedColor = new List<Color>();
    private readonly List<bool> _savedShadowEnabled = new List<bool>();
    private readonly List<float> _savedShadowIntensity = new List<float>();

    private LightRigProfile _profile;
    private string _profileSceneName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (_instance != null) return;

        var go = new GameObject("[SceneLightingRig]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<SceneLightingRig>();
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
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        ClearRig();
        RestoreGlobals();

        if (FindObjectOfType<PlayerController>() == null) return;

        LightRigProfile profile = GetProfile(scene.name);
        if (profile == null) return;

        ApplyGlobalLights(profile);
        BuildPointLights(profile);
    }

    // ------------------------------------------------------------------

    private LightRigProfile GetProfile(string sceneName)
    {
        if (_profile != null && _profileSceneName == sceneName) return _profile;

        _profile = Resources.Load<LightRigProfile>(ProfileFolder + sceneName);
        _profileSceneName = sceneName;

        if (_profile == null)
        {
            LightRigProfile[] all = Resources.LoadAll<LightRigProfile>("Lighting");
            Debug.Log("[SceneLightingRig] 诊断：Load('" + ProfileFolder + sceneName + "')=null；LoadAll('Lighting') 找到 " +
                      all.Length + " 个" + (all.Length > 0 ? ("（" + all[0].name + "）") : ""));
            // 没有专属配置就退回到默认那套（有就绝对不会没有；没有就整体不生效）
            _profile = Resources.Load<LightRigProfile>(ProfileFolder + "DefaultRig");
            if (_profile == null)
                Debug.Log("[SceneLightingRig] 场景 \"" + sceneName + "\" 没有灯光配置（Resources/" + ProfileFolder +
                          sceneName + "），跳过 2D 灯光。");
        }

        return _profile;
    }

    private void ApplyGlobalLights(LightRigProfile profile)
    {
        if (!profile.overrideGlobalLights) return;

        Light2D[] lights = FindObjectsOfType<Light2D>(true);
        bool usedOne = false;
        for (int i = 0; i < lights.Length; i++)
        {
            Light2D light = lights[i];
            if (light == null || light.lightType != Light2D.LightType.Global) continue;

            _touchedGlobals.Add(light);
            _savedEnabled.Add(light.enabled);
            _savedIntensity.Add(light.intensity);
            _savedColor.Add(light.color);
            _savedShadowEnabled.Add(light.shadowsEnabled);
            _savedShadowIntensity.Add(light.shadowIntensity);

            if (!usedOne)
            {
                usedOne = true;
                light.enabled = true;
                light.intensity = profile.globalIntensity;
                light.color = profile.globalColor;
                if (profile.disableGlobalShadows)
                {
                    light.shadowsEnabled = false;
                    light.shadowIntensity = 0f;
                }
            }
            else
            {
                // URP 2D 每种混合样式只认第一个全局光（多出来的会每帧报
                // "More than one global light ..."），所以只留一个，其余关掉。
                light.enabled = false;
            }
        }

        if (!usedOne)
        {
            // 场景里一个全局光都没有：补一个，否则点光叠在纯黑底上会很怪
            var go = new GameObject("[Lighting Rig] Global Light 2D");
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.color = profile.globalColor;
            light.intensity = profile.globalIntensity;
            light.shadowsEnabled = false;
            _created.Add(go);
        }
    }

    private void BuildPointLights(LightRigProfile profile)
    {
        if (profile.lights == null || profile.lights.Count == 0) return;

        var root = new GameObject("[Lighting Rig]");
        _created.Add(root);

        for (int i = 0; i < profile.lights.Count; i++)
        {
            LightRigEntry entry = profile.lights[i];
            if (entry == null) continue;

            var go = new GameObject("Light " + i);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(entry.position.x, entry.position.y, 0f);

            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = entry.color;
            light.intensity = entry.intensity;
            light.pointLightOuterRadius = Mathf.Max(0.1f, entry.radius);
            light.pointLightInnerRadius = Mathf.Clamp(entry.innerRadius, 0f, Mathf.Max(0.1f, entry.radius));
            light.pointLightOuterAngle = entry.outerAngle;
            light.pointLightInnerAngle = entry.innerAngle;
            light.falloffIntensity = entry.falloff;
            light.blendStyleIndex = entry.blendStyle;
            light.shadowsEnabled = entry.shadowsEnabled;
            light.shadowIntensity = entry.shadowsEnabled ? entry.shadowIntensity : 0f;
            light.volumeIntensityEnabled = false; // 不画体积雾（那个要额外贴图，本工程没有）
        }
    }

    // ------------------------------------------------------------------

    private void ClearRig()
    {
        for (int i = 0; i < _created.Count; i++)
        {
            if (_created[i] != null) Destroy(_created[i]);
        }
        _created.Clear();
    }

    private void RestoreGlobals()
    {
        for (int i = 0; i < _touchedGlobals.Count; i++)
        {
            Light2D light = _touchedGlobals[i];
            if (light == null) continue;
            light.intensity = _savedIntensity[i];
            light.color = _savedColor[i];
            light.shadowsEnabled = _savedShadowEnabled[i];
            light.shadowIntensity = _savedShadowIntensity[i];
            light.enabled = _savedEnabled[i];
        }
        _touchedGlobals.Clear();
        _savedEnabled.Clear();
        _savedIntensity.Clear();
        _savedColor.Clear();
        _savedShadowEnabled.Clear();
        _savedShadowIntensity.Clear();
    }
}
