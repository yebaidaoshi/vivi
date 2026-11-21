using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    public ScreenFader screenFader;

    [Tooltip("点击「开始游戏」后加载的场景名（必须在 Build Settings 里）")]
    public string gameSceneName = "island_map_tex";

    public void StartGame()
    {
        StartCoroutine(LoadGameScene());
    }

    IEnumerator LoadGameScene()
    {
        if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            Debug.LogError("[MainMenuManager] 场景 '" + gameSceneName + "' 不在 Build Settings 里，无法开始游戏");
            yield break;
        }

        // 1. 淡出并显示"加载中..."（此时内部会标记 _pendingFadeIn = true）
        if (screenFader != null)
            yield return StartCoroutine(screenFader.FadeOutWithLoading());

        // 2. 异步加载场景
        AsyncOperation async = SceneManager.LoadSceneAsync(gameSceneName);
        while (!async.isDone)
            yield return null;

        // ★ 不再调用 FadeInAndHideLoading()！
        // ScreenFader 会在 SceneManager.sceneLoaded 事件中自动淡入。
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}