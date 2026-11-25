package com.tastsong.crazycar.config;

import com.tastsong.crazycar.model.AdminUserModel;
import com.tastsong.crazycar.service.BackgroundUserService;
import com.tastsong.crazycar.service.PasswordService;
import lombok.extern.slf4j.Slf4j;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.stereotype.Component;

/**
 * 后台账号引导：不再在 SQL 里写死默认口令。
 * 首次部署时通过环境变量 CRAZYCAR_ADMIN_PASSWORD 设置管理员口令；
 * 老库里遗留的明文/弱口令在启动时升级为 BCrypt。
 */
@Slf4j
@Component
public class AdminBootstrap implements ApplicationRunner {

    @Autowired
    private BackgroundUserService backgroundUserService;
    @Autowired
    private PasswordService passwordService;

    @Value("${crazycar.admin.username:admin}")
    private String adminUsername;

    @Value("${CRAZYCAR_ADMIN_PASSWORD:}")
    private String bootstrapPassword;

    @Override
    public void run(ApplicationArguments args) {
        AdminUserModel admin = backgroundUserService.getUserByName(adminUsername);

        if (bootstrapPassword == null || bootstrapPassword.isBlank()) {
            if (admin == null || !passwordService.isBcrypt(admin.getUser_password())) {
                log.warn("后台管理员口令尚未初始化：请设置环境变量 CRAZYCAR_ADMIN_PASSWORD 后重启");
            }
            return;
        }

        if (bootstrapPassword.length() < 8) {
            log.warn("CRAZYCAR_ADMIN_PASSWORD 长度不足 8，已忽略本次引导");
            return;
        }

        if (admin == null) {
            AdminUserModel created = new AdminUserModel();
            created.setUser_name(adminUsername);
            created.setUser_password(passwordService.encode(bootstrapPassword));
            created.setDes("Bootstrap administrator");
            created.setRoutes("[]");
            backgroundUserService.insertUser(created);
            log.info("已创建后台管理员账号: {}", adminUsername);
            return;
        }

        if (!passwordService.isBcrypt(admin.getUser_password())) {
            backgroundUserService.updatePassword(admin.getUid(), passwordService.encode(bootstrapPassword));
            log.info("已为后台管理员 {} 升级口令存储方式", adminUsername);
        }
    }
}
