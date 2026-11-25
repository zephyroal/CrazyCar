package com.tastsong.crazycar.controller;

import cn.hutool.core.date.DateUtil;
import com.tastsong.crazycar.dto.req.ReqResult;
import com.tastsong.crazycar.dto.resp.RespMatchResult;
import com.tastsong.crazycar.model.MatchClassModel;
import com.tastsong.crazycar.model.PlaySessionModel;
import com.tastsong.crazycar.service.MatchClassService;
import com.tastsong.crazycar.service.MatchMapService;
import com.tastsong.crazycar.service.PlaySessionService;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.context.annotation.Scope;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import com.tastsong.crazycar.service.MatchRecordService;
import com.tastsong.crazycar.utils.Util;
import com.tastsong.crazycar.common.Result;
import com.tastsong.crazycar.common.ResultCode;
import com.tastsong.crazycar.model.MatchRecordModel;

import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;

import javax.validation.Valid;


@RestController
@Scope("prototype")
@RequestMapping(value = "/v2/Match")
public class MatchController {
    /** 客户端上报与服务器时间差允许的误差（秒） */
    private static final long RESULT_TOLERANCE = 30;

    @Autowired
    private MatchRecordService matchRecordService;
    @Autowired
    private MatchMapService matchMapService;
    @Autowired
    private MatchClassService matchClassService;
    @Autowired
    private PlaySessionService playSessionService;

    @PostMapping(value="/Map")
    public Object getMapDetail() throws Exception {
        return matchMapService.getMatchMapDetail();
    }

    @PostMapping(value = "/Result")
    public Object getResult(@RequestHeader(Util.TOKEN) String token, @Valid @RequestBody ReqResult req) throws Exception {
        int uid = Util.getUidByToken(token);
        int cid = req.getCid();
        int reported = req.getComplete_time();
        if (cid == 0) {
            return Result.failure(ResultCode.RC404);
        }

        // 必须先通过 EnterGame 建立会话，避免只凭 cid 就能提交成绩
        PlaySessionModel session = playSessionService.findOpen(uid, cid, PlaySessionService.GAME_MATCH);
        if (session == null) {
            return Result.failure(ResultCode.RC423, "无有效对局会话");
        }

        MatchClassModel matchClassModel = matchClassService.getMatchClassByCid(cid);
        if (matchClassModel == null) {
            return Result.failure(ResultCode.RC404, "对局不存在");
        }

        // 以服务端记录的开赛时间为基准，客户端上报只作为“实际完赛时刻”的近似值
        long now = DateUtil.currentSeconds();
        long elapsed = now - matchClassModel.getStart_time();
        if (elapsed < 0) {
            return Result.failure(ResultCode.RC423, "对局尚未开始");
        }
        if (reported > 0 && Math.abs(elapsed - reported) > RESULT_TOLERANCE) {
            return Result.failure(ResultCode.RC423, "成绩校验失败");
        }

        MatchRecordModel recordModel = new MatchRecordModel();
        recordModel.setUid(uid);
        recordModel.setCid(cid);
        recordModel.setComplete_time(reported);
        recordModel.setRecord_time(now);

        int limitTime = matchClassModel.getLimit_time();
        RespMatchResult resp = new RespMatchResult();
        if (reported > 0 && reported < limitTime) {
            resp.set_win(true);
            resp.setComplete_time(reported);
        } else {
            resp.set_win(false);
            resp.setComplete_time(-1);
        }

        // 事务结算：判定破纪录 + 发奖励 + 写入记录原子化，避免部分失败导致星币与记录不一致
        boolean isBreakRecord = matchRecordService.settleResult(recordModel);
        playSessionService.finish(session.getId());

        resp.set_break_record(isBreakRecord);
        resp.setReward(isBreakRecord ? matchClassModel.getStar() : 0);
        resp.setRank(matchRecordService.getMatchRankListByCid(recordModel.getCid()));
        return resp;
    }
}
