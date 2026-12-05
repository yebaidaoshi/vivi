using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一个场景的 2D 灯光配置（原作是靠场景里几十个 Light2D 叠出「色彩」的，不只是 Volume 滤镜）。
///
/// 用法：在 <c>Assets/Resources/Lighting/</c> 下建一个和**场景名同名**的 profile（例如 <c>forest.asset</c>），
/// 进 Play 时 <see cref="SceneLightingRig"/> 会自动按它调整全局光、生成点光。
/// 场景名对不上时可以改 <see cref="SceneLightingRig"/> 的查找规则，或复制一份改名的资产。
/// </summary>
[CreateAssetMenu(menuName = "Vivi/灯光/场景灯光配置", fileName = "LightRigProfile")]
public class LightRigProfile : ScriptableObject
{
    [Header("全局光（控制场景里已有的 Global Light 2D）")]
    [Tooltip("关掉就是不碰场景原有的全局光，只用下面的点光")]
    public bool overrideGlobalLights = true;

    [Tooltip("全局光强度：1 = 原样（很亮很平），0.7~0.85 比较像原作的森林")]
    [Range(0f, 3f)] public float globalIntensity = 0.78f;

    public Color globalColor = Color.white;

    [Tooltip("勾上会把全局光的阴影关掉（原作森林的全局光没有阴影）")]
    public bool disableGlobalShadows = true;

    [Header("点光（运行时生成，按顺序摆）")]
    public List<LightRigEntry> lights = new List<LightRigEntry>();
}

/// <summary>一条点光。世界坐标，单位和场景一致（1 = 1 像素 / 100 PPU = 1 个 tile）。</summary>
[Serializable]
public class LightRigEntry
{
    [Tooltip("世界坐标（x 向右，y 向上）")]
    public Vector2 position;

    public Color color = Color.white;

    [Tooltip("强度：Multiply（0 号混合样式）下 1.0 约等于原本亮度，<1 会压暗")]
    [Range(0f, 8f)] public float intensity = 1f;

    [Tooltip("外半径：光能照到多远")]
    [Range(0.1f, 400f)] public float radius = 50f;

    [Tooltip("内半径：这个范围内是满亮度")]
    [Range(0f, 400f)] public float innerRadius = 0f;

    [Tooltip("衰减硬度：0 = 很软，1 = 很硬")]
    [Range(0f, 1f)] public float falloff = 0.5f;

    [Tooltip("混合样式：0 = Multiply（压暗/染色）1 = Additive（加亮/发光）2 = Multiply with Mask 3 = Additive with Mask")]
    [Range(0, 3)] public int blendStyle = 0;

    [Tooltip("锥形光的张角（360 = 全向）")]
    [Range(0f, 360f)] public float outerAngle = 360f;

    [Range(0f, 360f)] public float innerAngle = 360f;

    public bool shadowsEnabled = false;

    [Range(0f, 1f)] public float shadowIntensity = 0f;
}
