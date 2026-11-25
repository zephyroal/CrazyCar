package com.tastsong.crazycar.service;

import cn.hutool.core.date.DateUtil;
import com.baomidou.mybatisplus.core.conditions.query.QueryWrapper;
import com.baomidou.mybatisplus.core.conditions.update.UpdateWrapper;
import com.tastsong.crazycar.mapper.PlaySessionMapper;
import com.tastsong.crazycar.model.PlaySessionModel;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.stereotype.Service;

@Service
public class PlaySessionService {
    public static final int GAME_TIME_TRIAL = 0;
    public static final int GAME_MATCH = 1;

    private static final int STATUS_OPEN = 0;
    private static final int STATUS_FINISHED = 1;

    @Autowired
    private PlaySessionMapper playSessionMapper;

    public void start(int uid, int cid, int gameType) {
        // 同一玩家同一关卡只保留一个有效会话，避免重复进场留下可复用的旧会话
        UpdateWrapper<PlaySessionModel> expire = new UpdateWrapper<>();
        expire.eq("uid", uid)
                .eq("cid", cid)
                .eq("game_type", gameType)
                .eq("status", STATUS_OPEN)
                .set("status", 2);
        playSessionMapper.update(null, expire);

        PlaySessionModel session = new PlaySessionModel();
        session.setUid(uid);
        session.setCid(cid);
        session.setGame_type(gameType);
        session.setStart_time(DateUtil.currentSeconds());
        session.setFinish_time(0);
        session.setStatus(STATUS_OPEN);
        playSessionMapper.insert(session);
    }

    public PlaySessionModel findOpen(int uid, int cid, int gameType) {
        QueryWrapper<PlaySessionModel> query = new QueryWrapper<>();
        query.lambda()
                .eq(PlaySessionModel::getUid, uid)
                .eq(PlaySessionModel::getCid, cid)
                .eq(PlaySessionModel::getGame_type, gameType)
                .eq(PlaySessionModel::getStatus, STATUS_OPEN)
                .orderByDesc(PlaySessionModel::getId)
                .last("LIMIT 1");
        return playSessionMapper.selectOne(query, false);
    }

    public boolean finish(long id) {
        PlaySessionModel session = playSessionMapper.selectById(id);
        if (session == null || session.getStatus() != STATUS_OPEN) {
            return false;
        }
        session.setStatus(STATUS_FINISHED);
        session.setFinish_time(DateUtil.currentSeconds());
        return playSessionMapper.updateById(session) > 0;
    }
}
