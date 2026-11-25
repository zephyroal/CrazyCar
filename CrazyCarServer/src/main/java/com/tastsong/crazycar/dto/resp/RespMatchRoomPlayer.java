package com.tastsong.crazycar.dto.resp;

import com.fasterxml.jackson.annotation.JsonIgnore;
import com.fasterxml.jackson.annotation.JsonProperty;
import lombok.AllArgsConstructor;
import lombok.Data;
import lombok.NoArgsConstructor;
import lombok.ToString;

@NoArgsConstructor
@AllArgsConstructor
@ToString
@Data
public class RespMatchRoomPlayer {
    private int uid;
    private String member_name;
    private int aid;
    @JsonProperty("is_house_owner")
    private boolean is_house_owner;
    private boolean can_wade;

    /**
     * Lombok 对 is_xxx 形式的布尔字段会生成 isIs_xxx，这里显式提供语义化读取方法。
     */
    @JsonIgnore
    public boolean isHouseOwner() {
        return is_house_owner;
    }
}
