using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// CG 剧情场景的运行时界面（参考 Cutscene_Stage 的 DialogueManager 那套对话框，重建为不依赖场景摆件的版本）：
/// - 全屏 CG 双层交叉淡入
/// - 底部对话框（默认用原版 TalkUI 贴图）+ 说话人 + 继续提示
/// - 章节标题淡入淡出
/// - 全屏黑幕
///
/// 由 CgDialogueScene 在运行时创建，不需要在场景里手动摆任何 UI。
/// 布局参数（字号/位置/底板大小）全部来自 CgDialogueSequence.layout，Inspector 可调。
/// </summary>
public class CgDialogueUI : MonoBehaviour
{
    public Canvas canvas;
    public RawImage cgBase;
    public RawImage cgOverlay;
    public Image fadeOverlay;

    public GameObject dialogueRoot;
    public CanvasGroup dialogueGroup;
    public TextMeshProUGUI speakerText;
    public TextMeshProUGUI dialogueText;
    public TextMeshProUGUI continueHint;
    public TextMeshProUGUI skipHint;

    public CanvasGroup titleGroup;
    public TextMeshProUGUI titleText;

    private CgDialogueLayout _layout;
    private Texture _currentTexture;
    private Coroutine _cgFade;

    public bool IsCrossfading { get { return _cgFade != null; } }

    // ==================================================================
    //  创建
    // ==================================================================

    public static CgDialogueUI Create(Sprite dialogueBoxSprite, int sortingOrder, CgDialogueLayout layout = null)
    {
        GameObject canvasGo = new GameObject(
            "CgDialogueCanvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        CgDialogueUI ui = canvasGo.AddComponent<CgDialogueUI>();
        ui.canvas = canvas;
        ui._layout = layout != null ? layout : new CgDialogueLayout();
        ui.Build(dialogueBoxSprite);
        return ui;
    }

    private void Build(Sprite dialogueBoxSprite)
    {
        RectTransform root = (RectTransform)transform;
        Stretch(root);

        BuildBackground(root);
        BuildDialogue(root, dialogueBoxSprite);
        BuildTitle(root);
        BuildFade(root);
    }

    private void BuildBackground(RectTransform root)
    {
        RectTransform bgRoot = CreateChild("Background", root);
        Stretch(bgRoot);
        Image back = bgRoot.gameObject.AddComponent<Image>();
        back.color = Color.black;
        back.raycastTarget = false;

        cgBase = CreateCG("CG_Base", bgRoot);
        cgOverlay = CreateCG("CG_Overlay", bgRoot);

        cgBase.color = new Color(1f, 1f, 1f, 1f);
        cgOverlay.color = new Color(1f, 1f, 1f, 0f);
    }

    private void BuildDialogue(RectTransform root, Sprite dialogueBoxSprite)
    {
        CgDialogueLayout L = _layout;

        RectTransform dlg = CreateChild("DialogueRoot", root);
        Stretch(dlg);
        dialogueRoot = dlg.gameObject;
        dialogueGroup = dlg.gameObject.AddComponent<CanvasGroup>();
        dialogueGroup.alpha = 0f;
        dialogueGroup.interactable = false;
        dialogueGroup.blocksRaycasts = false;

        // 对话框底板（原版 TalkUI：深色渐变压底，顶部一条细线）
        RectTransform boxRt = CreateChild("DialogueBox", dlg);
        boxRt.anchorMin = new Vector2(0f, 0f);
        boxRt.anchorMax = new Vector2(1f, 0f);
        boxRt.pivot = new Vector2(0.5f, 0f);
        boxRt.sizeDelta = new Vector2(-2f * L.boxSideMargin, L.boxHeight);
        boxRt.anchoredPosition = new Vector2(0f, L.boxBottom);
        Image box = boxRt.gameObject.AddComponent<Image>();
        box.raycastTarget = false;
        if (dialogueBoxSprite != null)
        {
            box.sprite = dialogueBoxSprite;
            box.type = Image.Type.Simple;
            box.preserveAspect = false;
            box.color = Color.white;
        }
        else
        {
            box.color = new Color(0.07f, 0.045f, 0.05f, 0.86f);
        }

        // 说话人（在对话框上沿外侧）
        speakerText = CreateText("SpeakerName", dlg, L.nameFontSize, TextAlignmentOptions.BottomLeft);
        SetRect(speakerText.rectTransform,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(L.namePosX, L.namePosY), new Vector2(900f, 62f));
        speakerText.color = new Color(1f, 0.93f, 0.8f, 1f);
        speakerText.text = "";

        // 对话正文
        dialogueText = CreateText("DialogueText", dlg, L.textFontSize, TextAlignmentOptions.TopLeft);
        SetRect(dialogueText.rectTransform,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, L.textBottom), new Vector2(-2f * L.textLeftRight, L.textHeight));
        dialogueText.color = new Color(0.98f, 0.97f, 0.94f, 1f);
        dialogueText.lineSpacing = 8f;
        dialogueText.text = "";

        // 「点击继续」提示
        continueHint = CreateText("ContinueHint", dlg, L.hintFontSize, TextAlignmentOptions.Right);
        SetRect(continueHint.rectTransform,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-L.hintRight, L.hintBottom), new Vector2(560f, 44f));
        continueHint.color = new Color(0.78f, 0.78f, 0.78f, 1f);
        continueHint.text = "▼ 点击继续（空格 / 回车）";
        continueHint.gameObject.SetActive(false);

        // 「ESC 跳过」提示
        skipHint = CreateText("SkipHint", dlg, 19f, TextAlignmentOptions.Right);
        SetRect(skipHint.rectTransform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-40f, -26f), new Vector2(420f, 40f));
        skipHint.color = new Color(0.85f, 0.85f, 0.85f, 0.65f);
        skipHint.text = "ESC 跳过";
        skipHint.gameObject.SetActive(false);

        dialogueRoot.SetActive(false);
    }

    private void BuildTitle(RectTransform root)
    {
        RectTransform titleRt = CreateChild("ChapterTitle", root);
        Stretch(titleRt);
        titleGroup = titleRt.gameObject.AddComponent<CanvasGroup>();
        titleGroup.alpha = 0f;
        titleGroup.interactable = false;
        titleGroup.blocksRaycasts = false;

        titleText = CreateText("TitleText", titleGroup.transform, _layout.titleFontSize, TextAlignmentOptions.Center);
        SetRect(titleText.rectTransform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 90f), new Vector2(1500f, 120f));
        titleText.color = new Color(1f, 0.97f, 0.9f, 1f);
        titleText.enableWordWrapping = false;
        titleText.text = "";
    }

    private void BuildFade(RectTransform root)
    {
        RectTransform fadeRt = CreateChild("FadeOverlay", root);
        Stretch(fadeRt);
        fadeOverlay = fadeRt.gameObject.AddComponent<Image>();
        fadeOverlay.color = new Color(0f, 0f, 0f, 1f);
        fadeOverlay.raycastTarget = false;
    }

    // ==================================================================
    //  CG（由剧本逐句调用：换图 / 不换就保持）
    // ==================================================================

    /// <summary>立即换图（不淡入）。</summary>
    public void SetSpriteInstant(Sprite sprite)
    {
        if (sprite == null) return;
        if (_cgFade != null)
        {
            StopCoroutine(_cgFade);
            _cgFade = null;
        }
        _currentTexture = sprite.texture;
        cgBase.texture = _currentTexture;
        cgBase.color = new Color(1f, 1f, 1f, 1f);
        cgOverlay.texture = _currentTexture;
        cgOverlay.color = new Color(1f, 1f, 1f, 0f);
    }

    /// <summary>交叉淡入换图（图片切换默认用这个）。</summary>
    public void CrossfadeToSprite(Sprite sprite, float duration)
    {
        if (sprite == null) return;
        if (sprite.texture == _currentTexture && _cgFade == null) return;
        if (_cgFade != null) StopCoroutine(_cgFade);
        _cgFade = StartCoroutine(CrossfadeRoutine(sprite.texture, Mathf.Max(0.01f, duration)));
    }

    private IEnumerator CrossfadeRoutine(Texture next, float duration)
    {
        cgOverlay.texture = next;
        cgOverlay.color = new Color(1f, 1f, 1f, 0f);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(elapsed / duration);
            cgOverlay.color = new Color(1f, 1f, 1f, a);
            yield return null;
        }

        // 把淡入层的内容“提交”到底层，再清空淡入层
        cgBase.texture = next;
        cgBase.color = new Color(1f, 1f, 1f, 1f);
        cgOverlay.color = new Color(1f, 1f, 1f, 0f);
        _currentTexture = next;
        _cgFade = null;
    }

    // ==================================================================
    //  其它显示控制
    // ==================================================================

    public void ApplyFont(TMP_FontAsset font)
    {
        if (font == null) return;

        ApplyFontTo(speakerText, font);
        ApplyFontTo(dialogueText, font);
        ApplyFontTo(continueHint, font);
        ApplyFontTo(skipHint, font);
        ApplyFontTo(titleText, font);

        ApplyOutline(speakerText, 0.18f, new Color32(0, 0, 0, 255));
        ApplyOutline(dialogueText, 0.1f, new Color32(0, 0, 0, 255));
        ApplyOutline(titleText, 0.2f, new Color32(0, 0, 0, 255));
        ApplyOutline(continueHint, 0.12f, new Color32(0, 0, 0, 255));
        ApplyOutline(skipHint, 0.12f, new Color32(0, 0, 0, 255));
    }

    public void SetFadeAlpha(float alpha)
    {
        if (fadeOverlay == null) return;
        Color c = fadeOverlay.color;
        c.a = Mathf.Clamp01(alpha);
        fadeOverlay.color = c;
    }

    /// <summary>CG 层的整体透明度（开场地图演出时先隐藏 CG，演完再淡入）。</summary>
    public void SetCgAlpha(float alpha)
    {
        float a = Mathf.Clamp01(alpha);
        if (cgBase != null && cgBase.texture == null) a = 0f; // 空贴图会被 UGUI 画成纯白块
        if (cgBase != null)
        {
            Color c = cgBase.color;
            c.a = a;
            cgBase.color = c;
        }
        if (cgOverlay != null)
        {
            Color c = cgOverlay.color;
            c.a = 0f;
            cgOverlay.color = c;
        }
    }

    /// <summary>显示/隐藏 CG 层（没有初始 CG 时隐藏，避免空 RawImage 画成白块）。</summary>
    public void SetCgLayerActive(bool active)
    {
        if (cgBase != null) cgBase.gameObject.SetActive(active);
        if (cgOverlay != null) cgOverlay.gameObject.SetActive(active);
    }

    /// <summary>开场演出时隐藏/显示不透明黑底（否则会盖住别的 Canvas 上的 Spine 地图）。</summary>
    public void SetBackgroundVisible(bool visible)
    {
        Transform bg = cgBase != null ? cgBase.transform.parent : null;
        if (bg != null) bg.gameObject.SetActive(visible);
    }

    public void SetTitleAlpha(float alpha)
    {
        if (titleGroup == null) return;
        titleGroup.alpha = Mathf.Clamp01(alpha);
    }

    public void SetTitleText(string text)
    {
        if (titleText != null) titleText.text = text;
    }

    public void SetSkipVisible(bool visible)
    {
        if (skipHint != null) skipHint.gameObject.SetActive(visible);
    }

    /// <summary>呼吸闪烁「点击继续」提示（DialogueManager 自己控制显示/隐藏，这里只管透明度）。</summary>
    public void SetHintAlpha(float alpha)
    {
        if (continueHint == null) return;
        Color c = continueHint.color;
        c.a = Mathf.Clamp01(alpha);
        continueHint.color = c;
    }

    // ==================================================================
    //  工具
    // ==================================================================

    private static void ApplyFontTo(TextMeshProUGUI text, TMP_FontAsset font)
    {
        if (text != null) text.font = font;
    }

    private static void ApplyOutline(TextMeshProUGUI text, float width, Color color)
    {
        if (text == null) return;
        text.outlineWidth = width;
        text.outlineColor = color;
    }

    private static RectTransform CreateChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        rt.anchoredPosition3D = Vector3.zero;
        return rt;
    }

    private static RawImage CreateCG(string name, Transform parent)
    {
        RectTransform rt = CreateChild(name, parent);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1920f, 1080f);
        rt.anchoredPosition = Vector2.zero;

        RawImage raw = rt.gameObject.AddComponent<RawImage>();
        raw.color = Color.white;
        raw.raycastTarget = false;

        AspectRatioFitter fitter = rt.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 16f / 9f;
        return raw;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, float fontSize, TextAlignmentOptions alignment)
    {
        RectTransform rt = CreateChild(name, parent);
        TextMeshProUGUI text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.enableWordWrapping = true;
        text.raycastTarget = false;
        text.color = Color.white;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
    }
}
