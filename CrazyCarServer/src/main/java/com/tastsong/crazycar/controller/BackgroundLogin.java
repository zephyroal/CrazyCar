package com.tastsong.crazycar.controller;

import com.tastsong.crazycar.dto.req.ReqBackgroundLogin;
import com.tastsong.crazycar.dto.resp.RespAdminLogin;
import com.tastsong.crazycar.service.PasswordService;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.context.annotation.Scope;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import com.tastsong.crazycar.common.Result;
import com.tastsong.crazycar.common.ResultCode;
import com.tastsong.crazycar.model.AdminUserModel;
import com.tastsong.crazycar.service.BackgroundUserService;
import com.tastsong.crazycar.utils.Util;

import javax.validation.Valid;

@RestController
@Scope("prototype")
@RequestMapping(value = "/v1/Background")
public class BackgroundLogin {

    @Autowired
    private BackgroundUserService backgroundUserService;
    @Autowired
    private PasswordService passwordService;

    @PostMapping(value = "/login")
    public Object login(@Valid @RequestBody ReqBackgroundLogin req) throws Exception {
        String userName = req.getUsername();
        String password = req.getPassword();

        if (!backgroundUserService.isExistsUser(userName)){
            return Result.failure(ResultCode.RC404, "用户不存在");
        }

        AdminUserModel userModel = backgroundUserService.getUserByName(userName);
        if (!passwordService.matches(password, userModel.getUser_password())) {
            return Result.failure(ResultCode.RC423, "密码错误");
        }
        if (passwordService.needsUpgrade(userModel.getUser_password())) {
            backgroundUserService.updatePassword(userModel.getUid(), passwordService.encode(password));
        }

        // 后台令牌与玩家令牌彻底分离：role=admin，uid 为后台账号 ID
        String token = Util.createToken(userModel.getUid(), Util.ROLE_ADMIN);
        return new RespAdminLogin(userModel.getUid(), userModel.getUser_name(), token);
    }
}
