package com.tastsong.crazycar.controller;

import javax.websocket.*;
import javax.websocket.server.ServerEndpoint;

import cn.hutool.core.convert.Convert;
import org.springframework.context.ApplicationContext;
import org.springframework.stereotype.Component;

import com.tastsong.crazycar.config.ApplicationContextRegister;
import com.tastsong.crazycar.service.PlaySessionService;
import com.tastsong.crazycar.utils.Util;

import cn.hutool.json.JSONObject;
import cn.hutool.json.JSONUtil;
import lombok.Data;
import lombok.NoArgsConstructor;
import lombok.extern.slf4j.Slf4j;

import java.io.IOException;
import java.util.concurrent.ConcurrentHashMap;


@ServerEndpoint("/websocket/MatchWebSocket")
@Data
@Slf4j
@NoArgsConstructor
@Component
public class MatchWebSocket {
    //静态变量，用来记录当前在线连接数。应该把它设计成线程安全的。
    private static int onlineCount = 0;
    //concurrent包的线程安全Set，用来存放每个客户端对应的MyWebSocket对象。若要实现服务端与单一客户端通信的话，可以使用Map来存放，其中Key可以为用户标识
    private static ConcurrentHashMap<String, MatchWebSocket> webSocketSet = new ConcurrentHashMap<>();
    private static ConcurrentHashMap<String, JSONObject> createPlayerMsgMap = new ConcurrentHashMap<>();
    //与某个客户端的连接会话，需要通过它来给客户端发送数据
    private Session WebSocketsession;
    //当前发消息的人员编号
    private String id = "";
    private boolean counted = false;
    // 由首条 CreatePlayer 消息中的 token 绑定，后续消息一律以此为准
    private int boundUid = -1;
    private int boundCid = -1;
    private PlaySessionService playSessionService;

    @OnOpen
    public void onOpen(Session WebSocketsession, EndpointConfig config) {
        this.WebSocketsession = WebSocketsession;
        addOnlineCount();
        counted = true;
        ApplicationContext act = ApplicationContextRegister.getApplicationContext();
        playSessionService = act.getBean(PlaySessionService.class);
        log.info("Match onOpen num = " + getOnlineCount());
    }

    @OnClose
    public void onClose() {
        if (!id.isEmpty()) {
            webSocketSet.remove(id);  //从set中删除
            createPlayerMsgMap.remove(id);
        }
        if (counted) {
            subOnlineCount();
            counted = false;
        }
        log.info("onclose sum = {}", getOnlineCount());
    }

    @OnMessage
    public void onMessage(String message, Session session) {
        JSONObject sendMsg = JSONUtil.parseObj(message);
        Integer typeValue = sendMsg.getInt("msg_type");
        int msgType = typeValue == null ? -1 : typeValue;

        if (boundUid < 0) {
            // 首包必须带 token 完成绑定，否则直接断开
            if (msgType != Util.msgType.CreatePlayer
                    || !Util.isLegalToken(sendMsg.getStr("token"), Util.ROLE_PLAYER)) {
                closeIllegal(session, "token required");
                return;
            }
            boundUid = Util.getUidByToken(sendMsg.getStr("token"));
            Integer cidValue = sendMsg.getInt("cid");
            boundCid = cidValue == null ? -1 : cidValue;
            if (boundUid <= 0 || boundCid <= 0) {
                closeIllegal(session, "invalid uid/cid");
                return;
            }
            if (playSessionService == null
                    || playSessionService.findOpen(boundUid, boundCid, PlaySessionService.GAME_MATCH) == null) {
                closeIllegal(session, "no play session");
                boundUid = -1;
                boundCid = -1;
                return;
            }
            id = boundUid + "," + boundCid;
            webSocketSet.put(id, this);
        }

        // 关键：忽略客户端自报的 uid/cid，统一改写为会话绑定的值
        sendMsg.set("uid", boundUid);
        sendMsg.set("cid", boundCid);

        if (msgType == Util.msgType.CreatePlayer) {
            onCreatePlayer(sendMsg);
        } else {
            sendToUser(sendMsg);
        }
    }

    private void closeIllegal(Session session, String reason) {
        try {
            session.close(new CloseReason(CloseReason.CloseCodes.VIOLATED_POLICY, reason));
        } catch (IOException e) {
            log.info("Match close illegal session failed: {}", e.getMessage());
        }
    }

    private void sendToUser(JSONObject message) {
    	String cid = message.getStr("cid");
        int uid = message.getInt("uid");

        //String now = getNowTime();
    	for (String key : webSocketSet.keySet()) {
          try {
        	  if (!key.split(",")[0].equals(Convert.toStr(uid)) && key.split(",")[1].equals(cid)){
        		  webSocketSet.get(key).sendMessage(message);
        	  }
          } catch (IOException e) {
              log.info("Match Websocket sendToUser " + e.getMessage());
          }
       }
    }

    private void onCreatePlayer(JSONObject data){
        int uid = data.getInt("uid");
        int cid = data.getInt("cid");
        log.info("Match onCreatePlayer id = {},{}", uid, cid);
        // token 只用于服务端绑定，严禁转发给其他玩家
        data.remove("token");
        createPlayerMsgMap.put(uid + "," + cid, data);
        // 把当前房间内所有已知玩家（含自己）广播一遍，供新加入者建立远端对象
        for (String key : createPlayerMsgMap.keySet()) {
            if (key.split(",")[1].equals(Convert.toStr(cid))) {
                sendToUser(createPlayerMsgMap.get(key));
            }
        }
    }

    @OnError
    public void onError(Session session, Throwable error) {
        log.info("Match Websocket onError " + error.getMessage());
    }

    private void sendMessage(JSONObject message) throws IOException {
        this.WebSocketsession.getBasicRemote().sendText(message.toString());
    }

    public static synchronized int getOnlineCount() {
        return onlineCount;
    }

    public static synchronized void addOnlineCount() {
    	MatchWebSocket.onlineCount++;
    }

    public static synchronized void subOnlineCount() {
    	MatchWebSocket.onlineCount--;
    }
}
