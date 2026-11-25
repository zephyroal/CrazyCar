package com.tastsong.crazycar.service;

import org.springframework.security.crypto.bcrypt.BCryptPasswordEncoder;
import org.springframework.stereotype.Service;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.regex.Pattern;

/**
 * 口令校验与存储。
 *
 * 客户端（Unity/后台）历史上直接提交 32 位 MD5，服务端也原样入库。
 * 这里保留“接收 MD5”的协议不变，但落库统一为 BCrypt；老数据在首次成功登录时自动升级。
 */
@Service
public class PasswordService {
    private static final Pattern BCRYPT_PATTERN = Pattern.compile("^\\$2[aby]\\$\\d{2}\\$.{53}$");
    private static final Pattern MD5_PATTERN = Pattern.compile("^[0-9a-fA-F]{32}$");

    private final BCryptPasswordEncoder encoder = new BCryptPasswordEncoder();

    public String encode(String raw) {
        return encoder.encode(raw);
    }

    public boolean isBcrypt(String stored) {
        return stored != null && BCRYPT_PATTERN.matcher(stored).matches();
    }

    public boolean isLegacyMd5(String stored) {
        return stored != null && MD5_PATTERN.matcher(stored).matches();
    }

    /**
     * 校验客户端提交的口令（对玩家而言是 MD5 十六进制串，对后台而言是明文）。
     * 空口令一律视为不可用，避免历史上被置空的账号被空串登录。
     */
    public boolean matches(String raw, String stored) {
        if (raw == null || raw.isEmpty() || stored == null || stored.isBlank()) {
            return false;
        }
        if (isBcrypt(stored)) {
            return encoder.matches(raw, stored);
        }
        if (isLegacyMd5(stored)) {
            return MessageDigest.isEqual(
                    stored.toLowerCase().getBytes(StandardCharsets.UTF_8),
                    raw.toLowerCase().getBytes(StandardCharsets.UTF_8));
        }
        return false;
    }

    public boolean needsUpgrade(String stored) {
        return stored != null && !stored.isBlank() && !isBcrypt(stored);
    }
}
