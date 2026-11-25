using System;
using UnityEngine;
using Utils;
using QFramework;

public class InputSystemPanel : MonoBehaviour, IController {
    public GameObject uiController;
    public GameCtrBtn frontBtn;
    public GameCtrBtn backBtn;
    public GameCtrBtn leftBtn;
    public GameCtrBtn rightBtn;
    public GameCtrBtn spaceBtn;
    public GameCtrBtn attackBtn;
    public GameObject xboxConnect;
    public GameObject xboxDisconnect;

    private const float AxisDeadZone = 0.2f;
    private const float JoystickCheckInterval = 1.0f;

    private bool isUseKeyboard = false;
    private bool isConnectXBOX = false;
    private bool curIsConnectXBOX = false;
    private int uid;
    private IInputModel inputModel;

    private string[] joystickNames = new string[0];
    private float nextJoystickCheck;
    // 手柄轴只在取值变化时上报，避免每帧发送 PlayerOperat 造成网络洪泛
    private int lastVertical = int.MinValue;
    private int lastHorizontal = int.MinValue;
    private int lastSpeed = int.MinValue;

    private void Awake() {
        inputModel = this.GetModel<IInputModel>();
        isUseKeyboard = inputModel.IsUseKeyboard.Value == 1;
    }

    private bool IsStartGame {
        get {
            if (this.GetModel<IGameModel>().CurGameType == GameType.TimeTrial) {
                return this.GetModel<ITimeTrialModel>().IsStartGame;
            } else if (this.GetModel<IGameModel>().CurGameType == GameType.Match) {
                return this.GetModel<IMatchModel>().IsStartGame;
            }

            return false;
        }
    }

    private void Start() {
        uid = this.GetModel<IUserModel>().Uid;
        frontBtn.SetClick(() => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Vertical, 1)); });
        backBtn.SetClick(() => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Vertical, -1)); });
        leftBtn.SetClick(() => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Horizontal, -1)); },
            () => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Horizontal, 0)); });
        rightBtn.SetClick(() => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Horizontal, 1)); },
            () => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Horizontal, 0)); });
        spaceBtn.SetClick(() => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Speed, 1)); },
            () => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Speed, -1)); });
        attackBtn.SetClick(() => { this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Attack, 0)); });
    }

    [Obsolete]
    private void Update() {
        bool startGame = IsStartGame;

        if (Input.GetKeyDown(KeyCode.K)) {
            isUseKeyboard = !isUseKeyboard;
            inputModel.IsUseKeyboard.Value = isUseKeyboard ? 1 : 0;
        }

        if (isUseKeyboard && startGame) {
            if (Input.GetKeyDown(KeyCode.W)) {
                this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Vertical, 1));
            }

            if (Input.GetKeyDown(KeyCode.S)) {
                this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Vertical, -1));
            }

            if (Input.GetKeyUp(KeyCode.W) || Input.GetKeyUp(KeyCode.S)) {
                this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Vertical, 0));
            }

            if (Input.GetKeyDown(KeyCode.A)) {
                this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Horizontal, -1));
            }

            if (Input.GetKeyDown(KeyCode.D)) {
                this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Horizontal, 1));
            }

            if (Input.GetKeyUp(KeyCode.A) || Input.GetKeyUp(KeyCode.D)) {
                this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Horizontal, 0));
            }

            // 只在按下/抬起时各发一次，避免按住加速键每帧上报
            if (Input.GetKeyDown(KeyCode.Space)) {
                this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Speed, 1));
            }

            if (Input.GetKeyUp(KeyCode.Space)) {
                this.SendCommand(new ExecuteOperateCommand(uid, ControllerType.Speed, -1));
            }
        }

        // GetJoystickNames 每次调用都会分配数组，降低检测频率
        if (Time.unscaledTime >= nextJoystickCheck) {
            nextJoystickCheck = Time.unscaledTime + JoystickCheckInterval;
            joystickNames = Input.GetJoystickNames();
        }

        isConnectXBOX = joystickNames.Length > 0 && !string.IsNullOrEmpty(joystickNames[0]);

        if (isConnectXBOX != curIsConnectXBOX) {
            curIsConnectXBOX = isConnectXBOX;
            lastVertical = int.MinValue;
            lastHorizontal = int.MinValue;
            lastSpeed = int.MinValue;
            if (curIsConnectXBOX) {
                uiController.SetActiveFast(false);
                PlayConnectAnim();
            } else {
                uiController.SetActiveFast(true);
                PlayDisconnectAnim();
            }
        }

        if (isConnectXBOX && startGame) {
            SendAxisIfChanged(ref lastVertical,
                AxisToInt(Input.GetAxis("XBOX_Vertical_Left")), ControllerType.Vertical);
            SendAxisIfChanged(ref lastHorizontal,
                AxisToInt(Input.GetAxis("XBOX_Horizontal_Right")), ControllerType.Horizontal);
            SendAxisIfChanged(ref lastSpeed,
                AxisToInt(Input.GetAxis("XBOX_LRT")), ControllerType.Speed);
        } else {
            lastVertical = int.MinValue;
            lastHorizontal = int.MinValue;
            lastSpeed = int.MinValue;
        }
    }

    private void SendAxisIfChanged(ref int lastValue, int value, ControllerType type) {
        if (lastValue == value) {
            return;
        }

        lastValue = value;
        this.SendCommand(new ExecuteOperateCommand(uid, type, value));
    }

    private static int AxisToInt(float axis) {
        if (axis > AxisDeadZone) {
            return 1;
        }

        if (axis < -AxisDeadZone) {
            return -1;
        }

        return 0;
    }

    [Obsolete]
    private void PlayConnectAnim() {
        if (xboxConnect != null) {
            xboxConnect.gameObject.SetActiveFast(true);
            float time = 1;
            Util.DelayExecuteWithSecond(time, () => { xboxConnect.gameObject.SetActiveFast(false); });
        }
    }

    [Obsolete]
    private void PlayDisconnectAnim() {
        if (xboxDisconnect != null) {
            xboxDisconnect.gameObject.SetActiveFast(true);
            float time = 1;
            Util.DelayExecuteWithSecond(time, () => { xboxDisconnect.gameObject.SetActiveFast(false); });
        }
    }

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}
