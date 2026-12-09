using UnityEngine;
using UnityEngine.UI;

// 피격 순간 화면 테두리만 하얀 빛으로 가볍게 점멸 (기획서 A14 '화면 점멸 효과 / 피격').
// 화면 전체가 아니라 가장자리만 밝아지고 가운데는 투명하다. 눈 아프지 않게 알파는 낮게(기본 0.35).
// 어디서든 ScreenEdgeFlash.Flash(색, 시간)만 부르면 된다 — 필요할 때 화면 위 캔버스를 스스로 만든다(씬 배치 불필요).
public class ScreenEdgeFlash : MonoBehaviour
{
    static ScreenEdgeFlash instance;
    static Texture2D vignette;

    RawImage image;
    Color color;
    float duration;
    float timer;

    public static void Flash(Color c, float seconds)
    {
        if (seconds <= 0f || c.a <= 0f) return;
        if (instance == null) Create();
        instance.color = c;
        instance.duration = seconds;
        instance.timer = seconds;
        instance.Apply();
    }

    static void Create()
    {
        var go = new GameObject("ScreenEdgeFlash");
        DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900; // HUD보다 위, 페이드(보통 1000 이상)보다는 아래
        instance = go.AddComponent<ScreenEdgeFlash>();

        var imgGo = new GameObject("Edge");
        imgGo.transform.SetParent(go.transform, false);
        var rt = imgGo.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        instance.image = imgGo.AddComponent<RawImage>();
        instance.image.texture = Vignette();
        instance.image.raycastTarget = false;
        instance.image.enabled = false;
    }

    // 가운데 투명 → 가장자리 불투명 (흰색, 색은 RawImage.color로 곱한다)
    static Texture2D Vignette()
    {
        if (vignette != null) return vignette;
        const int size = 128;
        vignette = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "EdgeFlashVignette" };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // 가장자리까지의 거리 (0=가장자리, 0.5=가운데)
                float dx = Mathf.Min(x, size - 1 - x) / (float)(size - 1);
                float dy = Mathf.Min(y, size - 1 - y) / (float)(size - 1);
                float d = Mathf.Min(dx, dy);
                float a = Mathf.Clamp01(1f - d / 0.18f); // 테두리 폭 = 화면의 약 18%
                px[y * size + x] = new Color(1f, 1f, 1f, a * a);
            }
        vignette.SetPixels(px);
        vignette.Apply();
        return vignette;
    }

    void Update()
    {
        if (timer <= 0f) return;
        timer -= Time.unscaledDeltaTime;
        Apply();
    }

    void Apply()
    {
        if (image == null) return;
        float k = duration > 0f ? Mathf.Clamp01(timer / duration) : 0f;
        image.enabled = k > 0f;
        image.color = new Color(color.r, color.g, color.b, color.a * k);
    }
}
