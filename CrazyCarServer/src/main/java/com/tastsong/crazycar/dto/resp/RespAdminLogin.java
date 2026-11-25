package com.tastsong.crazycar.dto.resp;

import lombok.AllArgsConstructor;
import lombok.Data;
import lombok.NoArgsConstructor;

/**
 * 后台登录响应：只暴露后台身份，不再借用游戏用户详情。
 */
@Data
@NoArgsConstructor
@AllArgsConstructor
public class RespAdminLogin {
    private int uid;
    private String user_name;
    private String token;
}
