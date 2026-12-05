using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 滤镜库：原作的 56 个 VolumeProfile 全都导在 <c>Resources/PostFX/Library/</c> 下（名字和原作资产一致）。
///
/// 用途：在游戏里按 <b>F8</b> 打开滤镜预览面板（<see cref="PostFXPicker"/>），
/// 一个一个看效果，挑好之后它就记住了（PlayerPrefs <c>vivi.postfx.filter</c>），下次进游戏还用这个。
///
/// 场景专属优先：如果 <c>Resources/PostFX/&lt;场景名&gt;.asset</c> 存在，那个会盖过这里的"记住的滤镜"——
/// 也就是说：想让某个场景固定用某个滤镜，就把库里的资产复制一份改名成场景名放进 <c>Resources/PostFX/</c>。
/// </summary>
public static class PostFXLibrary
{
    public const string Folder = "PostFX/Library";
    public const string PrefKey = "vivi.postfx.filter";

    private static VolumeProfile[] _all;
    private static string[] _names;

    public static VolumeProfile[] All
    {
        get
        {
            if (_all == null)
            {
                _all = Resources.LoadAll<VolumeProfile>(Folder);
                System.Array.Sort(_all, (a, b) => string.CompareOrdinal(a.name, b.name));
            }
            return _all;
        }
    }

    public static string[] Names
    {
        get
        {
            if (_names == null || _names.Length != All.Length)
            {
                _names = new string[All.Length];
                for (int i = 0; i < All.Length; i++) _names[i] = All[i] != null ? All[i].name : "(null)";
            }
            return _names;
        }
    }

    public static VolumeProfile Find(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        for (int i = 0; i < All.Length; i++)
        {
            if (All[i] != null && All[i].name == name) return All[i];
        }
        return null;
    }

    /// <summary>上一次在滤镜面板里选中的那个（没有就返回 null）。</summary>
    public static VolumeProfile Saved
    {
        get { return Find(PlayerPrefs.GetString(PrefKey, string.Empty)); }
    }

    public static string SavedName
    {
        get { return PlayerPrefs.GetString(PrefKey, string.Empty); }
    }

    public static void Save(string name)
    {
        if (string.IsNullOrEmpty(name)) PlayerPrefs.DeleteKey(PrefKey);
        else PlayerPrefs.SetString(PrefKey, name);
        PlayerPrefs.Save();
    }

    /// <summary>这个场景有没有自己的 <c>Resources/PostFX/&lt;场景名&gt;.asset</c>（有的话面板选择不生效）。</summary>
    public static bool SaveSceneOverrideExists()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!scene.IsValid()) return false;
        return Resources.Load<VolumeProfile>("PostFX/" + scene.name) != null;
    }

    /// <summary>把当前场景里 GamePostFX 建的那个 Volume 换成指定 profile。</summary>
    public static bool ApplyToScene(VolumeProfile profile)
    {
        if (profile == null) return false;
        var volumes = Object.FindObjectsOfType<Volume>(true);
        for (int i = 0; i < volumes.Length; i++)
        {
            var v = volumes[i];
            if (v == null || !v.isGlobal || v.sharedProfile == null) continue;
            if (!v.gameObject.name.Contains("GamePostFX")) continue;
            v.sharedProfile = profile;
            return true;
        }
        return false;
    }
}
