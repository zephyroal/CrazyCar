using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using QFramework;
using Cinemachine;

public class ScreenEffectsController : MonoBehaviour, IController {
    public CinemachineImpulseSource cinemachineImpulseSource;
    public MotionBlurEffects motionBlurEffects;

    [Header("Runtime Post FX")]
    public bool enablePostFx = true;
    public bool enableFxaa = true;
    [Range(0f, 2f)] public float bloomIntensity = 0.35f;
    [Range(0f, 1f)] public float vignetteIntensity = 0.18f;
    [Range(-20f, 20f)] public float contrast = 6f;
    [Range(-20f, 20f)] public float saturation = 4f;

    private Volume runtimeVolume;
    private VolumeProfile runtimeProfile;

    private void Awake() {
        this.GetSystem<IScreenEffectsSystem>().CinemachineImpulseSource = cinemachineImpulseSource;
        this.GetSystem<IScreenEffectsSystem>().MotionBlurEffects = motionBlurEffects;
        SetupCameraAndPostFx();
    }

    private void SetupCameraAndPostFx() {
        Camera targetCamera = Camera.main;
        if (targetCamera == null) {
            return;
        }

        UniversalAdditionalCameraData cameraData =
            targetCamera.GetComponent<UniversalAdditionalCameraData>();
        if (cameraData == null) {
            cameraData = targetCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        }

        if (enableFxaa) {
            // FXAA 比 MSAA 便宜，先补上边缘抗锯齿
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            cameraData.antialiasingQuality = AntialiasingQuality.Medium;
            // URP 的 FXAA 在 post-processing pass 中执行
            cameraData.renderPostProcessing = true;
        }

        if (!enablePostFx) {
            return;
        }

        cameraData.renderPostProcessing = true;

        GameObject volumeGo = new GameObject("RuntimePostFx");
        volumeGo.transform.SetParent(transform, false);
        runtimeVolume = volumeGo.AddComponent<Volume>();
        runtimeVolume.isGlobal = true;
        runtimeVolume.priority = 0f;
        runtimeVolume.weight = 1f;

        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

        Bloom bloom = runtimeProfile.Add<Bloom>(true);
        bloom.intensity.Override(bloomIntensity);
        bloom.threshold.Override(1.05f);
        bloom.scatter.Override(0.55f);

        Vignette vignette = runtimeProfile.Add<Vignette>(true);
        vignette.intensity.Override(vignetteIntensity);
        vignette.smoothness.Override(0.35f);

        ColorAdjustments color = runtimeProfile.Add<ColorAdjustments>(true);
        color.contrast.Override(contrast);
        color.saturation.Override(saturation);

        runtimeVolume.sharedProfile = runtimeProfile;
    }

    private void OnDestroy() {
        if (runtimeVolume != null) {
            runtimeVolume.sharedProfile = null;
        }

        if (runtimeProfile != null) {
            Destroy(runtimeProfile);
            runtimeProfile = null;
        }
    }

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}
