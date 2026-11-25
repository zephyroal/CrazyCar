using LitJson;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Utils;
using QFramework;

public class MatchNet : MonoBehaviour, IController {
    private Coroutine matchNerCor;
    private WaitForSeconds sendInterval;

    private void Start() {
        sendInterval = new WaitForSeconds(this.GetModel<IGameModel>().SendMsgOffTime.Value);
        if (this.GetModel<IGameModel>().CurGameType == GameType.Match) {
            this.GetSystem<INetworkSystem>()
                .Connect(RequestUrl.matchWSUrl, RequestUrl.kcpServerUrl, RequestUrl.matchKCPPort);

            this.GetSystem<INetworkSystem>().ConnectSuccAction = () => {
                Debug.Log("MatchNet Connect Succ");
                this.SendCommand<PostCreatePlayerMsgCommand>();
                matchNerCor = CoroutineController.Instance.StartCoroutine(SendMsg());
            };
        }

        this.RegisterEvent<ExitGameSceneEvent>(OnExitGameScene).UnRegisterWhenGameObjectDestroyed(gameObject);
    }

    private void OnExitGameScene(ExitGameSceneEvent e) {
        if (matchNerCor != null) {
            CoroutineController.Instance.StopCoroutine(matchNerCor);
        }
    }

    private IEnumerator SendMsg() {
        while (true) {
            yield return sendInterval;
            // 倒计时阶段不再上报位置；开赛后持续上报，避免完赛后远端车被 4s 超时移除
            if (this.GetModel<IMatchModel>().IsStartGame) {
                this.SendCommand<PostPlayerStateMsgCommand>();
            }
        }
    }

    private void OnDestroy() {
        this.GetSystem<INetworkSystem>().CloseConnect();
    }

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}