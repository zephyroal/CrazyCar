package com.tastsong.crazycar.controller;

import cn.hutool.core.date.DateUtil;
import com.tastsong.crazycar.dto.req.ReqMatchInfo;
import com.tastsong.crazycar.dto.req.ReqResult;
import com.tastsong.crazycar.dto.resp.RespTimeTrailResult;
import com.tastsong.crazycar.model.PlaySessionModel;
import com.tastsong.crazycar.service.PlaySessionService;
import com.tastsong.crazycar.service.TimeTrialClassService;
import com.tastsong.crazycar.service.UserService;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.context.annotation.Scope;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import com.tastsong.crazycar.common.Result;
import com.tastsong.crazycar.common.ResultCode;
import com.tastsong.crazycar.model.TimeTrialRecordModel;
import com.tastsong.crazycar.service.TimeTrialRecordService;
import com.tastsong.crazycar.utils.Util;

import javax.validation.Valid;

@RestController
@Scope("prototype")
@RequestMapping(value = "/v2/TimeTrial")
public class TimeTrialController {
    /** 进场后允许的“未开始比赛”空转上限（秒），用于拦截隔很久再补交成绩 */
    private static final long MAX_IDLE_SECONDS = 60;
    /** 客户端上报与服务器时间差允许的误差（秒） */
    private static final long CLOCK_TOLERANCE = 5;

    @Autowired
    private TimeTrialRecordService timeTrialRecordService;
    @Autowired
    private TimeTrialClassService timeTrialClassService;
    @Autowired
    private UserService userService;
    @Autowired
    private PlaySessionService playSessionService;

    @PostMapping(value = "/Rank")
    public Object getRank(@Valid @RequestBody ReqMatchInfo req) throws Exception {
        int cid = req.getCid();
        return timeTrialRecordService.getTimeTrialRankListByCid(cid);
    }

    @PostMapping(value = "/Detail")
    public Object getDetail(@RequestHeader(Util.TOKEN) String token) throws Exception {
        int uid = Util.getUidByToken(token);
        return timeTrialClassService.getTimeTrialClassList(uid);
    }

    @PostMapping(value = "/BuyClass")
    public Object budClass(@RequestHeader(Util.TOKEN) String token, @Valid @RequestBody ReqMatchInfo req) throws Exception {
        int uid = Util.getUidByToken(token);
        int cid = req.getCid();
        if (timeTrialClassService.hasClass(uid, cid)) {
            System.out.print("++++++++ isHasClass ");
            return userService.getUserByUid(uid);
        } else if (timeTrialClassService.canBuyClass(uid, cid)) {
            timeTrialClassService.buyClass(uid, cid);
            System.out.print("++++++++ buyClass ");
            return userService.getUserByUid(uid);
        } else {
            return Result.failure(ResultCode.RC423, "购买失败");
        }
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
        PlaySessionModel session = playSessionService.findOpen(uid, cid, PlaySessionService.GAME_TIME_TRIAL);
        if (session == null) {
            return Result.failure(ResultCode.RC423, "无有效对局会话");
        }

        long now = DateUtil.currentSeconds();
        long elapsed = now - session.getStart_time();
        if (elapsed < 0) {
            return Result.failure(ResultCode.RC423, "对局时间异常");
        }
        // 完赛：上报时间不能超过实际耗时，也不能比实际耗时少太多（防止隔很久补交 1 秒成绩）
        if (reported > 0 && (reported > elapsed + CLOCK_TOLERANCE
                || elapsed - reported > MAX_IDLE_SECONDS)) {
            return Result.failure(ResultCode.RC423, "成绩校验失败");
        }

        TimeTrialRecordModel recordModel = new TimeTrialRecordModel();
        recordModel.setUid(uid);
        recordModel.setCid(cid);
        recordModel.setComplete_time(reported);
        recordModel.setRecord_time(now);

        int limitTime = timeTrialClassService.getTimeTrialClass(cid).getLimit_time();
        RespTimeTrailResult resp = new RespTimeTrailResult();
        if (reported > 0 && reported < limitTime) {
            resp.set_win(true);
            resp.setComplete_time(reported);
        } else {
            resp.set_win(false);
            resp.setComplete_time(-1);
        }

        // 事务结算：判定破纪录 + 发奖励 + 写入记录原子化，避免部分失败导致星币与记录不一致
        boolean isBreakRecord = timeTrialRecordService.settleResult(recordModel);
        playSessionService.finish(session.getId());

        resp.set_break_record(isBreakRecord);
        resp.setReward(isBreakRecord ? timeTrialClassService.getTimeTrialClass(recordModel.getCid()).getStar() : 0);

        if (isBreakRecord) {
            resp.setRank(timeTrialRecordService.getRankByUid(recordModel.getUid(), recordModel.getCid()));
        } else {
            resp.setRank(-1);
        }
        return resp;
    }
}
