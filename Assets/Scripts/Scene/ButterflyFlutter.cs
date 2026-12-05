using UnityEngine;

/// <summary>
/// 蝴蝶：5 帧扇翅 + 缓慢漂移，按实际飞行方向左右翻转。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class ButterflyFlutter : MonoBehaviour
{
    [Header("翅膀")]
    [Tooltip("按顺序循环播放的帧")]
    public Sprite[] frames;
    public float fps = 9f;

    [Header("朝向")]
    [Tooltip("素材本身是不是朝右。true = 朝右，false = 朝左")]
    public bool spriteFacesRight = false;

    [Header("漂移")]
    public float swaySpeed = 0.25f;
    public float swayRadius = 2.5f;
    public float riseAmount = 0.8f;

    private SpriteRenderer sr;
    private Vector3 basePos;
    private float phase;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        basePos = transform.position;
        phase = Random.Range(0f, 10f);
        if (frames != null && frames.Length > 0 && sr != null) sr.sprite = frames[0];
    }

    private void Update()
    {
        if (frames != null && frames.Length > 0 && sr != null)
        {
            int idx = Mathf.Abs((int)((Time.time + phase) * fps)) % frames.Length;
            sr.sprite = frames[idx];
        }

        float t = Time.time * swaySpeed + phase;
        Vector3 target = basePos + new Vector3(
            Mathf.Sin(t) * swayRadius,
            Mathf.Cos(t * 1.3f) * riseAmount,
            0f);

        // 用实际位移判断方向，避免速度过零时抖动
        float dx = target.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.0005f && sr != null)
        {
            bool movingRight = dx > 0f;
            sr.flipX = spriteFacesRight ? !movingRight : movingRight;
        }

        transform.position = target;
    }
}