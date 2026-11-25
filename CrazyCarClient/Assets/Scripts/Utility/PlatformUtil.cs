using UnityEngine;

/// <summary>
/// 平台差异收口。微信小游戏如需原生退出/弹窗，后续在 Wx 程序集内实现，
/// 避免 Main 程序集直接依赖 SDK 造成未安装 SDK 时无法编译。
/// </summary>
public static class PlatformUtil {
    public static void Quit() {
        Application.Quit();
    }

    public static void OpenUrl(string url) {
        Application.OpenURL(url);
    }
}
