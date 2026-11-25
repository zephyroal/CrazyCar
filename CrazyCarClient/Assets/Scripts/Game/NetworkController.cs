﻿using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Utils;
using QFramework;

public enum ServerType {
    Local = 0,
    Remote,
    TestServer,
    MiniGame
}

public enum NetType {
    WebSocket = 0,
    KCP
}

public enum MsgType {
    CreatePlayer = 0,
    PlayerState = 1,
    DelPlayer = 2,
    MatchRoomCreate = 3,
    MatchRoomJoin = 4,
    MatchRoomStatus = 5,
    MatchRoomExit = 6,
    MatchRoomStart = 7,
    PlayerOperat = 8, // 用户操作
    PlayerCompleteGame = 9
}


public class NetworkController : MonoBehaviour, IController {
    private const float ReconnectIntervalSeconds = 1f;

    public ServerType serverType;
    public NetType netType;
    [SerializeField] public string host;

    private INetworkSystem network;
    private IPlayerManagerSystem playerManager;
    private IMatchRoomSystem matchRoomSystem;
    private IGameModel gameModel;
    private readonly WaitForSeconds reconnectInterval = new WaitForSeconds(ReconnectIntervalSeconds);

    private void Awake() {
        // FixedUpdate 是热路径，缓存 IoC 查询结果
        network = this.GetSystem<INetworkSystem>();
        playerManager = this.GetSystem<IPlayerManagerSystem>();
        matchRoomSystem = this.GetSystem<IMatchRoomSystem>();
        gameModel = this.GetModel<IGameModel>();

#if UNITY_MINIGAME
        // 微信小游戏必须走 HTTPS/WSS 与白名单域名
        serverType = ServerType.MiniGame;
#endif
#if UNITY_MINIGAME || UNITY_WEBGL
        // WebGL/小游戏没有 UDP，禁止 KCP
        netType = NetType.WebSocket;
#endif

        this.RegisterEvent<InitNetworkEvent>(OnInitNetwork).UnRegisterWhenGameObjectDestroyed(gameObject);
        DontDestroyOnLoad(gameObject);
    }

    private void OnInitNetwork(InitNetworkEvent obj) {
        network.ServerType = serverType;
        network.NetType = netType;
        network.HttpBaseUrl = Util.GetServerBaseUrl(serverType);
        host = network.HttpBaseUrl;

        network.BreakLineAction = () => {
            StopCoroutine(Reconnect());
            StartCoroutine(Reconnect());
        };
    }

    private IEnumerator Reconnect() {
        int times = gameModel.ReconnectionTimeout;
        while (times > 0 && network.NeedReconnect && !network.IsConnected) {
            network.Reconnect();
            times--;
            yield return reconnectInterval;
        }

        network.NeedReconnect = false;
    }

    private void FixedUpdate() {
        // KCP 开了线程所以只能把 RespondAction放进主线程 或者开个线程
        lock (network.MsgLock) {
            if (network.PlayerCreateMsgs.Count > 0) {
                this.SendCommand(new MakeNewPlayerCommand(network.PlayerCreateMsgs.Peek()));
                network.PlayerCreateMsgs.Dequeue();
            }

            if (network.PlayerStateMsgs.Count > 0) {
                playerManager.RespondStateAction(network.PlayerStateMsgs.Peek());
                network.PlayerStateMsgs.Dequeue();
            }

            if (network.PlayerOperatMsgs.Count > 0) {
                playerManager.RespondOperatAction(network.PlayerOperatMsgs.Peek());
                network.PlayerOperatMsgs.Dequeue();
            }

            if (network.PlayerCompleteMsgs.Count > 0) {
                this.SendCommand(new UpdateMatchResultUICommand(network.PlayerCompleteMsgs.Peek()));
                network.PlayerCompleteMsgs.Dequeue();
            }

            if (network.OnMatchRoomCreateMsg != null) {
                matchRoomSystem.OnCreateMsg(network.OnMatchRoomCreateMsg);
                network.OnMatchRoomCreateMsg = null;
            }

            if (network.OnMatchRoomJoinMsg != null) {
                matchRoomSystem.OnJoinMsg(network.OnMatchRoomJoinMsg);
                network.OnMatchRoomJoinMsg = null;
            }

            if (network.OnMatchRoomExitMsg != null) {
                matchRoomSystem.OnExitMsg(network.OnMatchRoomExitMsg);
                network.OnMatchRoomExitMsg = null;
            }

            if (network.OnMatchRoomStartMsg != null) {
                matchRoomSystem.OnStartMsg(network.OnMatchRoomStartMsg);
                network.OnMatchRoomStartMsg = null;
            }

            if (network.OnMatchRoomStatusMsg != null) {
                matchRoomSystem.OnStatusMsg(network.OnMatchRoomStatusMsg);
                network.OnMatchRoomStatusMsg = null;
            }
        }
    }

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}
