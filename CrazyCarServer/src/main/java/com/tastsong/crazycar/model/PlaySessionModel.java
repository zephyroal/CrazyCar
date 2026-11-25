package com.tastsong.crazycar.model;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.AllArgsConstructor;
import lombok.Data;
import lombok.NoArgsConstructor;
import lombok.ToString;

import javax.persistence.Entity;
import javax.persistence.GeneratedValue;
import javax.persistence.GenerationType;
import javax.persistence.Id;
import javax.persistence.Table;

/**
 * 一次“进入游戏”的会话记录，用于服务端校验结算成绩的时间窗口。
 */
@Entity
@Table(name = "play_session")
@TableName("play_session")
@NoArgsConstructor
@AllArgsConstructor
@ToString
@Data
public class PlaySessionModel {
    @Id
    @TableId(type = IdType.AUTO)
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private long id;
    private int uid;
    private int cid;
    private int game_type;
    private long start_time;
    private long finish_time;
    /** 0=进行中, 1=已结算, 2=已过期 */
    private int status;
}
