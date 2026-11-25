package com.tastsong.crazycar.config;

import java.io.IOException;
import java.io.PrintWriter;

import javax.servlet.Filter;
import javax.servlet.FilterChain;
import javax.servlet.FilterConfig;
import javax.servlet.ServletException;
import javax.servlet.ServletRequest;
import javax.servlet.ServletResponse;
import javax.servlet.annotation.WebFilter;
import javax.servlet.http.HttpServletRequest;
import javax.servlet.http.HttpServletResponse;

import org.springframework.core.annotation.Order;

import com.tastsong.crazycar.common.Result;
import com.tastsong.crazycar.common.ResultCode;
import com.tastsong.crazycar.utils.Util;

import cn.hutool.json.JSONUtil;
import lombok.extern.slf4j.Slf4j;

@Slf4j
@Order(2)
@WebFilter(filterName = "tokenFilter", urlPatterns = {"/v2/*"})
public class TokenFilter implements Filter{
    @Override
    public void init(FilterConfig filterConfig) throws ServletException {
        log.info("Init TokenFilter");
    }

    @Override
    public void doFilter(ServletRequest servletRequest, ServletResponse servletResponse, FilterChain filterChain) throws IOException, ServletException {
        HttpServletResponse response = (HttpServletResponse) servletResponse;
        HttpServletRequest request = (HttpServletRequest) servletRequest;
        log.info("TokenFilter, URL:{}", request.getRequestURI());
        String token = request.getHeader(Util.TOKEN);
        if (token == null || token.isEmpty()) {
            log.info("missing Token,or interface error:{}", request.getRequestURI());
            reject(response, ResultCode.RC203);
            return;
        }

        // 后台接口必须使用管理员令牌；其余 v2 接口必须是玩家令牌，避免两种身份互相通用
        boolean adminApi = request.getRequestURI().contains("/Background/");
        String requiredRole = adminApi ? Util.ROLE_ADMIN : Util.ROLE_PLAYER;
        if (!Util.isLegalToken(token, requiredRole)) {
            log.info("illegality or wrong role, URL:{}", request.getRequestURI());
            reject(response, ResultCode.RC204);
            return;
        }

        log.info("legal URL:{}", request.getRequestURI());
        filterChain.doFilter(servletRequest, servletResponse);
    }

    private void reject(HttpServletResponse response, ResultCode code) throws IOException {
        response.setStatus(HttpServletResponse.SC_METHOD_NOT_ALLOWED);
        PrintWriter writer = response.getWriter();
        writer.print(JSONUtil.toJsonStr(Result.failure(code)));
    }

    @Override
    public void destroy() {
        log.info("Des TokenFilter");
    }
}
