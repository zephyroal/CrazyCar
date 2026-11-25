using System.Collections;
using System.Collections.Generic;
using QFramework;
using UnityEngine;

public class InitGameConfigState : AbstractState<LaunchStates, Launch>, IController {
    public InitGameConfigState(FSM<LaunchStates> fsm, Launch target) : base(fsm, target) {
    }

    public override async void OnEnter() {
        // 统一帧率目标：移动端默认可能锁 30fps，vSync 会覆盖 targetFrameRate
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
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

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}