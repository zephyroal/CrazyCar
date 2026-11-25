package com.tastsong.crazycar.utils;

import java.util.HashMap;
import java.util.Map;

import cn.hutool.core.date.DateField;
import cn.hutool.core.date.DateTime;
import cn.hutool.jwt.JWTPayload;
import cn.hutool.jwt.JWTUtil;

public class Util {
	public static int getSum(String[] str) {
		int result = 0;
		for (int i = 0; i < str.length; i++){
			result += Integer.parseInt(str[i]) * Math.pow(10, (str.length - i -1));
		}
		return result;
	}

	public static String getRequestName = "/CrazyCarSpringBootServer";

	public static final String  TOKEN  = "authorization";

	public static final String ROLE_PLAYER = "player";
	public static final String ROLE_ADMIN = "admin";

	private static final int MIN_SECRET_LENGTH = 32;

	/**
	 * 签名密钥只从环境变量/系统属性读取，禁止再写进仓库。
	 * 缺失或过短时直接启动失败，避免带着弱密钥静默上线。
	 */
	private static final String jwtKey = resolveJwtKey();

	private static String resolveJwtKey() {
		String key = System.getenv("CRAZYCAR_JWT_SECRET");
		if (key == null || key.isBlank()) {
			key = System.getProperty("crazycar.jwt.secret");
		}
		if (key == null || key.trim().length() < MIN_SECRET_LENGTH) {
			throw new IllegalStateException(
					"CRAZYCAR_JWT_SECRET 未配置或长度不足 " + MIN_SECRET_LENGTH + " 个字符，拒绝启动");
		}
		return key.trim();
	}

	public static String createToken(int uid){
		return createToken(uid, ROLE_PLAYER);
	}

	public static String createToken(int uid, String role){
		DateTime now = DateTime.now();
		DateTime newTime = now.offsetNew(DateField.HOUR, 14);

		Map<String,Object> payload = new HashMap<String,Object>();
		//签发时间
		payload.put(JWTPayload.ISSUED_AT, now);
		//过期时间
		payload.put(JWTPayload.EXPIRES_AT, newTime);
		//生效时间
		payload.put(JWTPayload.NOT_BEFORE, now);
		//载荷
		payload.put("uid", uid);
		payload.put("role", role);

		String token = JWTUtil.createToken(payload, jwtKey.getBytes());
		return token;
	}

	public static boolean isLegalToken(String token){
		if (token == null || token.isBlank()) {
			return false;
		}
		try {
			cn.hutool.jwt.JWT jwt = JWTUtil.parseToken(token);
			boolean verifyKey = jwt.setKey(jwtKey.getBytes()).verify();
			boolean verifyTime = jwt.validate(0);
			return verifyKey && verifyTime;
		} catch (Exception e) {
			return false;
		}
	}

	public static boolean isLegalToken(String token, String requiredRole) {
		if (!isLegalToken(token)) {
			return false;
		}
		return requiredRole != null && requiredRole.equals(getRoleByToken(token));
	}

	public static int getUidByToken(String token){
		cn.hutool.jwt.JWT jwt = JWTUtil.parseToken(token);
		int uid = Integer.valueOf(jwt.getPayload("uid").toString());
		return uid;
	}

	public static String getRoleByToken(String token) {
		try {
			cn.hutool.jwt.JWT jwt = JWTUtil.parseToken(token);
			Object role = jwt.getPayload("role");
			return role == null ? null : role.toString();
		} catch (Exception e) {
			return null;
		}
	}

	public static class MsgType {
		public int CreatePlayer = 0,
		PlayerState = 1,
		DelPlayer = 2,
		MatchRoomCreate = 3,
		MatchRoomJoin = 4,
		MatchRoomStatus = 5,
		MatchRoomExit = 6,
		MatchRoomStart = 7;
	}

	public static MsgType msgType = new MsgType();
}
