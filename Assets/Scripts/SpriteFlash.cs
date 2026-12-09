using UnityEngine;

// 스프라이트를 잠깐 흰 빛으로 점멸시킨다 (기획서 A14 '몬스터 점멸 효과 / 타격').
// 원래 스프라이트 위에 같은 그림을 단색으로 칠한 사본(자식 SpriteRenderer)을 겹쳐 그린다.
//   → SpriteRenderer.color를 흰색으로 바꾸는 방식은 곱하기라 그림이 하얘지지 않아서 이렇게 한다.
// 애니메이션·좌우 반전·Draw Mode(Sliced 등)를 매 프레임 원본에서 따라간다.
// MonsterBase가 피격 때 자동으로 붙여 쓰므로 직접 붙일 필요는 없다.
[DisallowMultipleComponent]
public class SpriteFlash : MonoBehaviour
{
    static Material sharedMaterial;
    static bool materialMissingWarned;

    SpriteRenderer source;
    SpriteRenderer overlay;
    Color color = Color.white;
    float duration;
    float timer;

    public static SpriteFlash For(SpriteRenderer sr)
    {
        if (sr == null) return null;
        var f = sr.GetComponent<SpriteFlash>();
        if (f == null) f = sr.gameObject.AddComponent<SpriteFlash>();
        f.source = sr;
        return f;
    }

    // color의 알파 = 점멸 최대 세기. 시간이 지나며 0으로 줄어든다
    public void Flash(Color flashColor, float seconds)
    {
        if (source == null) source = GetComponent<SpriteRenderer>();
        if (source == null || seconds <= 0f) return;
        if (!EnsureOverlay()) return;
        color = flashColor;
        duration = seconds;
        timer = seconds;
        overlay.enabled = true;
        Sync();
    }

    public void Stop()
    {
        timer = 0f;
        if (overlay != null) overlay.enabled = false;
    }

    bool EnsureOverlay()
    {
        if (overlay != null) return true;
        if (sharedMaterial == null)
        {
            Shader sh = Resources.Load<Shader>("Effects/CellariumSpriteFlash");
            if (sh == null) sh = Shader.Find("Cellarium/SpriteFlash");
            if (sh == null)
            {
                if (!materialMissingWarned) Debug.LogWarning("[SpriteFlash] Resources/Effects/CellariumSpriteFlash 셰이더를 못 찾음 — 흰색 점멸 생략");
                materialMissingWarned = true;
                return false;
            }
            sharedMaterial = new Material(sh) { name = "SpriteFlash (runtime)" };
        }
        var go = new GameObject("HitFlash");
        go.transform.SetParent(transform, false);
        go.layer = gameObject.layer;
        overlay = go.AddComponent<SpriteRenderer>();
        overlay.sharedMaterial = sharedMaterial;
        overlay.enabled = false;
        return true;
    }

    void LateUpdate()
    {
        if (overlay == null || !overlay.enabled) return;
        timer -= Time.deltaTime;
        if (timer <= 0f || source == null || !source.enabled) { Stop(); return; }
        Sync();
    }

    void Sync()
    {
        overlay.sprite = source.sprite;
        overlay.flipX = source.flipX;
        overlay.flipY = source.flipY;
        overlay.drawMode = source.drawMode;
        if (source.drawMode != SpriteDrawMode.Simple) overlay.size = source.size;
        overlay.sortingLayerID = source.sortingLayerID;
        overlay.sortingOrder = source.sortingOrder + 1;
        float k = duration > 0f ? Mathf.Clamp01(timer / duration) : 0f;
        overlay.color = new Color(color.r, color.g, color.b, color.a * k);
    }

    void OnDisable() => Stop();
}
