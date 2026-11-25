using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class InitGameConfigState : AbstractState<LaunchStates, Launch>, IController {
    public InitGameConfigState(FSM<LaunchStates> fsm, Launch target) : base(fsm, target) {
    }

    public override async void OnEnter() {
        // 统一帧率目标：移动端默认可能锁 30fps，vSync 会覆盖 targetFrameRate
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        ApplyDeviceQuality();
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        InitSettingsInfo();

        if (this.GetUtility<IPlayerPrefsStorage>().LoadInt(PrefKeys.isSuperuser) == 1) {
            this.GetSystem<IUISystem>().ShowPage(new ShowPageInfo(UIPageType.GameHelper, UILevelType.Debug));
        }

        ChangeState();
    }

    private void ChangeState() {
        mFSM.ChangeState(LaunchStates.EnterGame);
    }

    private void InitSettingsInfo() {
        this.SendCommand<SavaSettingsCommand>();
    }

    /// <summary>
    /// 低端设备降低阴影距离/逐物体灯光数并轻微降低渲染分辨率，避免为画质牺牲帧率。
    /// </summary>
    private void ApplyDeviceQuality() {
        UniversalRenderPipelineAsset urp =
            GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) {
            return;
        }

        bool lowEndDevice = SystemInfo.systemMemorySize <= 3072
                            || SystemInfo.graphicsMemorySize <= 1024;
        if (!lowEndDevice) {
            return;
        }

        urp.shadowDistance = 25f;
        urp.maxAdditionalLightsCount = 1;
        urp.renderScale = 0.9f;
    }

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}