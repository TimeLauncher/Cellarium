using Unity.Cinemachine;
using UnityEngine;

// 화면 진동 (기획서 A14 '카메라 진동 추가 / 타격 + 피격').
// 어디서든 CameraShake.Shake(설정)만 부르면 된다. 씬의 시네머신 카메라에 이 확장이 없으면 그 순간 자동으로 붙는다.
// (시네머신이 매 프레임 카메라 위치를 덮어쓰므로 Main Camera를 직접 흔들면 안 먹는다 → 시네머신 확장으로 마지막에 더한다)
// 진동 세기·시간은 부르는 쪽 인스펙터(PlayerController '화면 진동 / 피격 점멸', 엔카 '화면 진동')에서 조절한다.
public class CameraShake : CinemachineExtension
{
    [System.Serializable]
    public struct Settings
    {
        [Tooltip("흔들림 세기 (타일). 0이면 진동 없음")]
        [Min(0f)] public float amplitude;
        [Tooltip("흔들리는 시간 (초). 점점 약해지며 끝난다")]
        [Min(0f)] public float duration;
        [Tooltip("초당 흔들림 횟수 느낌 (클수록 잘게 떤다)")]
        [Min(1f)] public float frequency;

        public Settings(float amplitude, float duration, float frequency = 30f)
        {
            this.amplitude = amplitude;
            this.duration = duration;
            this.frequency = frequency;
        }
    }

    static float amp, dur, freq = 30f, startTime = -999f;
    static float seedX, seedY;

    public static void Shake(Settings s) => Shake(s.amplitude, s.duration, s.frequency);

    public static void Shake(float amplitude, float duration, float frequency = 30f)
    {
        if (amplitude <= 0f || duration <= 0f) return;
        // 이미 더 센 진동이 남아 있으면 그걸 유지한다 (약한 진동이 강한 진동을 끊지 않게)
        if (CurrentAmplitude() > amplitude) return;
        amp = amplitude;
        dur = duration;
        freq = Mathf.Max(1f, frequency);
        startTime = Time.time;
        seedX = Random.value * 100f;
        seedY = Random.value * 100f + 50f;
        EnsureOnCameras();
    }

    static float CurrentAmplitude()
    {
        if (dur <= 0f) return 0f;
        float k = 1f - (Time.time - startTime) / dur;
        if (k <= 0f) return 0f;
        return amp * k * k;
    }

    static void EnsureOnCameras()
    {
        foreach (var cam in Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
            if (cam.GetComponent<CameraShake>() == null) cam.gameObject.AddComponent<CameraShake>();
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Noise) return;
        float a = CurrentAmplitude();
        if (a <= 0f) return;
        float t = (Time.time - startTime) * freq;
        float x = (Mathf.PerlinNoise(seedX, t) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(seedY, t) - 0.5f) * 2f;
        state.PositionCorrection += state.RawOrientation * new Vector3(x * a, y * a, 0f);
    }
}
