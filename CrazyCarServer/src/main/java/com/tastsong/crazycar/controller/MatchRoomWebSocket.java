package com.tastsong.crazycar.controller;

import javax.websocket.*;
import javax.websocket.server.ServerEndpoint;

import com.tastsong.crazycar.common.ResultCode;
import com.tastsong.crazycar.dto.req.ReqRoomMsg;
import com.tastsong.crazycar.dto.resp.RespRoomMsg;
import com.tastsong.crazycar.dto.resp.RespExitRoom;
import com.tastsong.crazycar.model.UserModel;
import com.tastsong.crazycar.service.*;
import org.springframework.context.ApplicationContext;
import org.springframework.stereotype.Component;

import com.tastsong.crazycar.config.ApplicationContextRegister;
import com.tastsong.crazycar.model.MatchClassModel;
import com.tastsong.crazycar.dto.resp.RespMatchRoomPlayer;
import com.tastsong.crazycar.utils.Util;

import cn.hutool.json.JSONArray;
import cn.hutool.json.JSONUtil;
import lombok.Data;
import lombok.NoArgsConstructor;
import lombok.extern.slf4j.Slf4j;

import java.io.IOException;
import java.util.ArrayList;
import java.util.concurrent.ConcurrentHashMap;

@ServerEndpoint("/websocket/MatchRoomWebSocket")
@Data
@Slf4j
@NoArgsConstructor
@Component
public class MatchRoomWebSocket {
    private static ConcurrentHashMap<String, ArrayList<RespMatchRoomPlayer>> roomMap = new ConcurrentHashMap<>();
    private static int onlineCount = 0;
    private static ConcurrentHashMap<String, MatchRoomWebSocket> webSocketSet = new ConcurrentHashMap<>();
    private ArrayList<RespMatchRoomPlayer> playerLists = new ArrayList<>();
    private int maxNum = 2;
    private EquipService equipService;
    private MatchRecordService matchRecordService;
    private MatchClassService matchClassService;
    private UserService userService;

    // 由于ws每个连接一个对象，所以可以有内部变量区别于KCP
    private Session WebSocketsession;
    private String id = "";
    private int curUid;
    private int curMap;
    private String roomId = "";
    // 是否已经通过 token 完成身份绑定
    private boolean bound = false;

    // id = uid + "," + room_id
    @OnOpen
    public void onOpen(Session WebSocketsession, EndpointConfig config) {
        this.WebSocketsession = WebSocketsession;
        addOnlineCount();

        ApplicationContext act = ApplicationContextRegister.getApplicationContext();
        equipService = act.getBean(EquipService.class);
        matchRecordService = act.getBean(MatchRecordService.class);
        matchClassService = act.getBean(MatchClassService.class);
        userService = act.getBean(UserService.class);
        log.info("Match Room onOpen, num = " + getOnlineCount());
    }


    @OnClose
    public void onClose() {
        if (!id.isEmpty()) {
            removeFromRoom();
            webSocketSet.remove(id);
            id = "";
            subOnlineCount();
            log.info("Match Room onClose, roomId = " + roomId + " num" + getOnlineCount());
        } else {
            subOnlineCount();
        }
    }

    private void removeFromRoom() {
        if (!roomMap.containsKey(roomId)) {
            return;
        }
        ArrayList<RespMatchRoomPlayer> players = roomMap.get(roomId);
        for (int i = 0; i < players.size(); i++) {
            if (players.get(i).getUid() == curUid) {
                players.remove(i);
                break;
            }
        }
        if (players.isEmpty()) {
            roomMap.remove(roomId);
        }
    }

    // todo: 加入一个Dispatcher，使用Dispatcher进行消息分发
    @OnMessage
    public void onMessage(String message, Session session) {
        log.info("Match Room onMessage : " + message);
        ReqRoomMsg req = JSONUtil.toBean(message, ReqRoomMsg.class);
        int msgType = req.getMsg_type();
        if (msgType == Util.msgType.MatchRoomCreate) {
            onCreateRoom(req);
        } else if (msgType == Util.msgType.MatchRoomJoin) {
            onJoinRoom(req);
        } else if (msgType == Util.msgType.MatchRoomExit) {
            onExitRoom();
        } else if (msgType == Util.msgType.MatchRoomStart) {
            onStartRoom(req);
        } else if (msgType == Util.msgType.MatchRoomStatus) {
            onStatusRoom();
        }
    }

    private void onCreateRoom(ReqRoomMsg req) {
        RespRoomMsg resp = new RespRoomMsg();
        resp.setMsg_type(Util.msgType.MatchRoomCreate);
        resp.setUid(req.getUid());
        resp.setRoom_id(req.getRoom_id());
        if (bound) {
            resp.setCode(ResultCode.RC421.getCode());
            reply(resp);
            return;
        }
        if (!Util.isLegalToken(req.getToken(), Util.ROLE_PLAYER)) {
            resp.setCode(ResultCode.RC423.getCode());
            reply(resp);
            return;
        }
        int tokenUid = Util.getUidByToken(req.getToken());
        resp.setUid(tokenUid);
        if (tokenUid != req.getUid() || !isValidRoomId(req.getRoom_id())) {
            resp.setCode(ResultCode.RC421.getCode());
            reply(resp);
            return;
        }
        if (MatchRoomWebSocket.roomMap.containsKey(req.getRoom_id())) {
            resp.setCode(ResultCode.RC421.getCode());
            reply(resp);
            return;
        }

        bind(tokenUid, req.getRoom_id());
        UserModel userModel = userService.getUserByUid(curUid);
        RespMatchRoomPlayer info = matchClassService.toRespMatchRoom(curUid, userModel.getEid(), true);
        ArrayList<RespMatchRoomPlayer> list = new ArrayList<>();
        list.add(info);
        MatchRoomWebSocket.roomMap.put(roomId, list);
        resp.setCode(ResultCode.RC200.getCode());
        log.info("OnCreateRoom : " + JSONUtil.toJsonStr(resp));
        sendToUser(JSONUtil.toJsonStr(resp), roomId);
    }

    private void onJoinRoom(ReqRoomMsg req) {
        RespRoomMsg resp = new RespRoomMsg();
        resp.setMsg_type(Util.msgType.MatchRoomJoin);
        resp.setUid(req.getUid());
        resp.setRoom_id(req.getRoom_id());
        if (bound) {
            resp.setCode(ResultCode.RC421.getCode());
            reply(resp);
            return;
        }
        if (!Util.isLegalToken(req.getToken(), Util.ROLE_PLAYER)) {
            resp.setCode(ResultCode.RC423.getCode());
            reply(resp);
            return;
        }
        int tokenUid = Util.getUidByToken(req.getToken());
        resp.setUid(tokenUid);
        if (tokenUid != req.getUid() || !isValidRoomId(req.getRoom_id())) {
            resp.setCode(ResultCode.RC421.getCode());
            reply(resp);
            return;
        }
        if (!MatchRoomWebSocket.roomMap.containsKey(req.getRoom_id())) {
            resp.setCode(ResultCode.RC404.getCode());
            reply(resp);
            return;
        }
        if (MatchRoomWebSocket.roomMap.get(req.getRoom_id()).size() >= maxNum) {
            resp.setCode(ResultCode.RC423.getCode());
            reply(resp);
            return;
        }

        bind(tokenUid, req.getRoom_id());
        UserModel userModel = userService.getUserByUid(curUid);
        RespMatchRoomPlayer info = matchClassService.toRespMatchRoom(curUid, userModel.getEid(), false);
        MatchRoomWebSocket.roomMap.get(roomId).add(info);
        resp.setCode(ResultCode.RC200.getCode());
        log.info("onJoinRoom : " + JSONUtil.toJsonStr(resp));
        sendToUser(JSONUtil.toJsonStr(resp), roomId);
    }

    private void reply(RespRoomMsg resp) {
        try {
            log.info("reply : " + JSONUtil.toJsonStr(resp));
            sendMessage(JSONUtil.toJsonStr(resp));
        } catch (IOException e) {
            log.info("Match Room reply failed: " + e.getMessage());
        }
    }

    private void bind(int uid, String roomId) {
        this.curUid = uid;
        this.roomId = roomId;
        this.id = uid + "," + roomId;
        this.bound = true;
        webSocketSet.put(id, this);
    }

    private boolean isValidRoomId(String roomId) {
        return roomId != null && roomId.length() == 4;
    }

    private void onStatusRoom() {
        if (!bound) {
            return;
        }
        RespRoomMsg resp = getBasicRespRoomMsg();
        resp.setMsg_type(Util.msgType.MatchRoomStatus);
        if (!MatchRoomWebSocket.roomMap.containsKey(roomId)) {
            resp.setCode(ResultCode.RC404.getCode());
        } else {
            JSONArray jsonArray = new JSONArray();
            playerLists = MatchRoomWebSocket.roomMap.get(roomId);
            jsonArray.addAll(playerLists);
            resp.setData(jsonArray);
            resp.setCode(ResultCode.RC200.getCode());
        }
        log.info("OnStatusRoom : " + JSONUtil.toJsonStr(resp));
        sendToUser(JSONUtil.toJsonStr(resp), roomId);
    }

    private void onExitRoom() {
        if (!bound) {
            return;
        }
        RespRoomMsg resp = getBasicRespRoomMsg();
        resp.setMsg_type(Util.msgType.MatchRoomExit);
        if (!MatchRoomWebSocket.roomMap.containsKey(roomId)) {
            resp.setCode(ResultCode.RC404.getCode());
        } else {
            RespExitRoom data = new RespExitRoom();
            data.setExit_uid(curUid);
            JSONArray jsonArray = new JSONArray();
            playerLists = MatchRoomWebSocket.roomMap.get(roomId);
            // 不能在此处删除此Player在roomMap的数据，因为一会还需要发送给此玩家发消息
            for (RespMatchRoomPlayer playerList : playerLists) {
                if (curUid != playerList.getUid()) {
                    jsonArray.add(playerList);
                }
            }
            data.setPlayers(jsonArray);
            resp.setData(data);
            resp.setCode(ResultCode.RC200.getCode());
        }
        log.info("onExitRoom : " + JSONUtil.toJsonStr(resp));
        sendToUser(JSONUtil.toJsonStr(resp), roomId);

        removeFromRoom();
        webSocketSet.remove(id);
        bound = false;
        id = "";
    }

    private void onStartRoom(ReqRoomMsg req) {
        if (!bound) {
            return;
        }
        RespRoomMsg resp = getBasicRespRoomMsg();
        resp.setMsg_type(Util.msgType.MatchRoomStart);
        if (!MatchRoomWebSocket.roomMap.containsKey(roomId)) {
            resp.setCode(ResultCode.RC404.getCode());
        } else if (!isHouseOwner()) {
            resp.setCode(ResultCode.RC403.getCode());
        } else if (req.getCid() <= 0) {
            resp.setCode(ResultCode.RC421.getCode());
        } else {
            int mapCid = req.getCid();
            MatchClassModel infoModel = matchClassService.createOneMatch(mapCid, roomId);
            if (infoModel == null) {
                resp.setCode(ResultCode.RC404.getCode());
            } else {
                resp.setData(infoModel);
                resp.setCode(ResultCode.RC200.getCode());
            }
        }
        log.info("onStartRoom : " + JSONUtil.toJsonStr(resp));
        sendToUser(JSONUtil.toJsonStr(resp), roomId);
    }

    private boolean isHouseOwner() {
        ArrayList<RespMatchRoomPlayer> players = MatchRoomWebSocket.roomMap.get(roomId);
        if (players == null || players.isEmpty()) {
            return false;
        }
        for (RespMatchRoomPlayer player : players) {
            if (player.getUid() == curUid) {
                return player.isHouseOwner();
            }
        }
        return false;
    }

    public void sendToUser(String message, String roomId) {
        //String now = getNowTime();
    	for (String key : webSocketSet.keySet()) {
          try {
        	  if (key.split(",")[1].equals(roomId)){
        		  webSocketSet.get(key).sendMessage(message);
        	  }
          } catch (IOException e) {
              log.info("Match Room sendToUser " + e.getMessage());
          }
       }
    }

    @OnError
    public void onError(Session session, Throwable error) {
        log.info("onError app strong back");
    }

    public void sendMessage(String message) throws IOException {
        this.WebSocketsession.getBasicRemote().sendText(message);
        //this.session.getAsyncRemote().sendText(message);
    }
    public static synchronized int getOnlineCount() {
        return onlineCount;
    }
    public static synchronized void addOnlineCount() {
    	MatchRoomWebSocket.onlineCount++;
    }
    public static synchronized void subOnlineCount() {
    	MatchRoomWebSocket.onlineCount--;
    }

    private RespRoomMsg getBasicRespRoomMsg() {
        RespRoomMsg resp = new RespRoomMsg();
        resp.setUid(curUid);
        resp.setRoom_id(roomId);
        return resp;
    }
}
