using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using QFramework;


public class PlayerController : MonoBehaviour, IController {
    public MPlayer mPlayerPrefab;
    public Transform cinemachineTF;
    public Transform firstAngle;
    public Transform thirdAngle;

    private float widthUnit = 4.4f;
    private EasyObjectsFade _easyObjectsFade;

    private void Awake() {
        _easyObjectsFade = Camera.main.GetComponent<EasyObjectsFade>();
        this.RegisterEvent<MakeNewPlayerEvent>(OnMakeNewPlayer).UnRegisterWhenGameObjectDestroyed(gameObject);
        this.RegisterEvent<ChangeAngleViewEvent>(OnChangeAngleView).UnRegisterWhenGameObjectDestroyed(gameObject);
        this.RegisterEvent<PeerControllerEvent>(OnPeerController).UnRegisterWhenGameObjectDestroyed(gameObject);
    }

    private void OnEnable() {
        MakeSelfPlayer();
    }

    private void MakeSelfPlayer() {
        this.GetSystem<IPlayerManagerSystem>().SelfPlayer =
            Instantiate(mPlayerPrefab, GetStartPosition(), Quaternion.identity);
        MPlayer selfPlayer = this.GetSystem<IPlayerManagerSystem>().SelfPlayer;
        selfPlayer.transform.SetParent(transform, false);
        selfPlayer.userInfo = this.SendQuery(new UserInfoQuery());
        selfPlayer.UpdateParameter();
        MPlayerStyle selfStyle = selfPlayer.GetComponent<MPlayerStyle>();
        selfStyle.ChangeEquip(this.GetModel<IUserModel>().EquipInfo.Value.eid,
            this.GetModel<IUserModel>().EquipInfo.Value.rid);
        cinemachineTF.SetParent(selfPlayer.transform, false);
        firstAngle.SetParent(selfPlayer.transform, false);
        thirdAngle.SetParent(selfPlayer.transform, false);
        selfStyle.SetNameText(this.GetModel<IUserModel>().Name.Value,
            this.GetModel<IUserModel>().IsVIP.Value);

        if (_easyObjectsFade != null) {
            _easyObjectsFade.playerTransform = selfPlayer.transform;
        }
    }

    private void OnMakeNewPlayer(MakeNewPlayerEvent e) {
        if (this.GetSystem<IPlayerManagerSystem>().peers.ContainsKey(e.playerCreateMsg.userInfo.uid)) {
            return;
        }

        UserInfo userInfo = e.playerCreateMsg.userInfo;
        MPlayer mPlayer = Instantiate(mPlayerPrefab, e.playerCreateMsg.pos, e.playerCreateMsg.rot);
        mPlayer.transform.SetParent(transform, false);
        mPlayer.SetAsRemote();
        mPlayer.userInfo = userInfo;
        mPlayer.UpdateParameter();
        MPlayerStyle peerStyle = mPlayer.GetComponent<MPlayerStyle>();
        peerStyle.ChangeEquip(e.playerCreateMsg.userInfo.equipInfo.eid,
            e.playerCreateMsg.userInfo.equipInfo.rid);
        peerStyle.SetNameText(userInfo.name, userInfo.isVIP);
        this.GetSystem<IPlayerManagerSystem>().peers.Add(userInfo.uid, mPlayer);
    }

    private void OnChangeAngleView(ChangeAngleViewEvent e) {
        if (e.angleView == AngleView.FirstAngle) {
            cinemachineTF.localPosition = firstAngle.localPosition;
        } else {
            cinemachineTF.localPosition = thirdAngle.localPosition;
        }
    }

    private void OnPeerController(PeerControllerEvent e) {
        this.SendCommand(new ExecuteOperateCommand(e.playerOperatMsg.uid, e.playerOperatMsg.controllerType,
            e.playerOperatMsg.value));
    }

    private Vector3 GetStartPosition() {
        Vector3 pos = this.GetModel<IMapControllerModel>().StartPos;
        double num = this.GetModel<IRoomMsgModel>().Num;
        if (num % 2 == 0) {
            pos += new Vector3((int)(num / 2 * widthUnit), 0, 0);
        } else {
            pos -= new Vector3((int)(Math.Ceiling(num / 2) * widthUnit), 0, 0);
        }

        return pos;
    }

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}