using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using QFramework;
using UnityEngine.ResourceManagement.AsyncOperations;
using Utils;

public class MatchRoomPlayerItem : MonoBehaviour, IController {
    public Text nickName;
    public GameObject defaultImage;
    public Image avatarImage;

    // 房间状态每 4 秒刷新一次，同一头像不重复加载
    private int loadedAid = int.MinValue;
    private int contentVersion = 0;

    public async void SetContent(MatchRoomMemberInfo info) {
        int version = ++contentVersion;
        nickName.text = info.memberName;
        defaultImage.gameObject.SetActiveFast(false);
        avatarImage.gameObject.SetActiveFast(true);

        if (loadedAid == info.aid && avatarImage.sprite != null) {
            return;
        }

        var obj = await this.GetSystem<IAddressableSystem>().LoadAssetAsync<Sprite>(Util.GetAvatarUrl(info.aid));
        if (obj.Status == AsyncOperationStatus.Succeeded && version == contentVersion) {
            avatarImage.sprite = obj.Result;
            loadedAid = info.aid;
        }
    }

    public void CleanItem() {
        contentVersion++;
        nickName.text = this.GetSystem<II18NSystem>().GetText("Waiting...");
        defaultImage.gameObject.SetActiveFast(true);
        avatarImage.gameObject.SetActiveFast(false);
        loadedAid = int.MinValue;
    }

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}
