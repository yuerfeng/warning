namespace WarningApp
{
    // 结束休息的方式（三选一，可在设置界面切换）
    public enum RestExitMode
    {
        // 按住“退出”按钮 3 秒才会结束
        LongPress = 0,

        // 输入屏幕上显示的 4 位验证码才会结束
        Captcha = 1,

        // 前 70% 休息时间禁止退出，只能在最后 30% 提前结束
        TimeGate = 2
    }
}
