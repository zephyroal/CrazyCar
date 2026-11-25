package com.tastsong.crazycar.service;

import java.util.List;

import cn.hutool.core.util.ObjUtil;
import com.baomidou.mybatisplus.core.conditions.query.QueryWrapper;
import com.tastsong.crazycar.dto.req.ReqCreateAdminUser;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.stereotype.Service;

import com.tastsong.crazycar.mapper.AdminUserMapper;
import com.tastsong.crazycar.model.AdminUserModel;

import cn.hutool.json.JSONArray;
import cn.hutool.json.JSONUtil;

@Service
public class BackgroundUserService {
    @Autowired
    private AdminUserMapper adminUserMapper;
    @Autowired
    private PasswordService passwordService;

    public List<AdminUserModel> getAllUser(){
        return adminUserMapper.selectList(null);
    }

    public JSONArray getRoute(int uid){
        AdminUserModel adminUserModel = adminUserMapper.selectById(uid);
        if (ObjUtil.isEmpty(adminUserModel) || adminUserModel.getRoutes() == null
                || adminUserModel.getRoutes().isBlank()) {
            return new JSONArray();
        }
        return JSONUtil.parseArray(adminUserModel.getRoutes());
    }

    public AdminUserModel getUserByUid(int uid){
        return adminUserMapper.selectById(uid);
    }

    public AdminUserModel getUserByName(String userName){
        QueryWrapper<AdminUserModel> queryWrapper = new QueryWrapper<>();
        queryWrapper.lambda().eq(AdminUserModel::getUser_name, userName);
        return adminUserMapper.selectOne(queryWrapper, false);
    }

    public boolean isExistsUser(String userName){
        QueryWrapper<AdminUserModel> queryWrapper = new QueryWrapper<>();
        queryWrapper.lambda().eq(AdminUserModel::getUser_name, userName);
        return adminUserMapper.exists(queryWrapper);
    }

    public boolean insertUser(AdminUserModel adminUserModel){
        return adminUserMapper.insert(adminUserModel) == 1;
    }

    public boolean updatePassword(int uid, String encodedPassword) {
        AdminUserModel adminUserModel = adminUserMapper.selectById(uid);
        if (ObjUtil.isEmpty(adminUserModel)) {
            return false;
        }
        adminUserModel.setUser_password(encodedPassword);
        return adminUserMapper.updateById(adminUserModel) > 0;
    }

    public boolean updateUserRoute(int uid, String routes){
        AdminUserModel adminUserModel = adminUserMapper.selectById(uid);
        if (ObjUtil.isEmpty(adminUserModel)) {
            return false;
        }
        adminUserModel.setRoutes(routes);
        return adminUserMapper.updateById(adminUserModel) > 0;
    }

    public AdminUserModel toCreateAdminUser(ReqCreateAdminUser req){
        AdminUserModel adminUserModel = new AdminUserModel();
        adminUserModel.setUser_name(req.getUser_name());
        adminUserModel.setUser_password(passwordService.encode(req.getUser_password()));
        adminUserModel.setDes(req.getDes());
        adminUserModel.setRoutes(req.getRoutes());
        return adminUserModel;
    }
}
