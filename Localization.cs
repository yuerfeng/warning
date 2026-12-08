using System;
using System.Drawing;
using System.Globalization;

namespace WarningApp
{
    // 界面语言：跟随系统 / 中文 / 英文
    public enum AppLanguage
    {
        Auto = 0,       // 中文系统用中文，其余用英文
        Chinese = 1,
        English = 2
    }

    // 轻量本地化：启动时确定语言，各界面从这里取文案与字体
    public static class UiStrings
    {
        private static string? bodyFamily;
        private static string? displayFamily;

        public static bool IsEnglish { get; private set; }

        public static void Apply(AppLanguage preference)
        {
            IsEnglish = preference switch
            {
                AppLanguage.Chinese => false,
                AppLanguage.English => true,
                _ => !IsChineseSystem()
            };
            // 语言变化时重新挑选字体
            bodyFamily = null;
            displayFamily = null;
        }

        // 系统界面语言为中文（简体/繁体）时默认中文，其余默认英文
        private static bool IsChineseSystem()
        {
            string name = CultureInfo.InstalledUICulture.TwoLetterISOLanguageName;
            return string.Equals(name, "zh", StringComparison.OrdinalIgnoreCase);
        }

        // 正文/控件字体：英文环境优先 Segoe UI
        public static string BodyFont => bodyFamily ??= IsEnglish
            ? PickFamily("Segoe UI", "Microsoft YaHei UI", "Arial")
            : PickFamily("Microsoft YaHei UI", "微软雅黑", "Segoe UI", "Arial");

        // 大号倒计时与标题字体：英文环境优先 Segoe UI Light
        public static string DisplayFont => displayFamily ??= IsEnglish
            ? PickFamily("Segoe UI Light", "Segoe UI", "Microsoft YaHei UI Light", "Arial")
            : PickFamily("Microsoft YaHei UI Light", "Microsoft YaHei UI", "微软雅黑", "Segoe UI");

        public static string PickFamily(params string[] names)
        {
            foreach (string name in names)
            {
                try
                {
                    using (var family = new FontFamily(name))
                    {
                        return name;
                    }
                }
                catch
                {
                    // 字体不存在时继续尝试下一个
                }
            }
            return FontFamily.GenericSansSerif.Name;
        }

        private static string T(string chinese, string english)
        {
            return IsEnglish ? english : chinese;
        }

        // 应用与托盘
        public static string AppName => T("休息提醒", "Break Reminder");
        public static string StartedHint => T("应用已启动，将在右下角托盘运行。", "Running in the notification area.");
        public static string MenuSettings => T("设置", "Settings");
        public static string MenuExit => T("退出", "Exit");

        // 设置界面
        public static string SettingsTitle => T("设置", "Settings");
        public static string LabelInterval => T("休息间隔：", "Interval:");
        public static string LabelRest => T("休息时长：", "Break time:");
        public static string UnitMinutes => T("分钟", "min");
        public static string UnitSeconds => T("秒", "sec");
        public static string LabelExitMode => T("退出方式：", "Exit mode:");
        public static string LabelLanguage => T("语言：", "Language:");
        public static string SaveButton => T("保存", "Save");
        public static string SettingsSaved => T("设置已保存，休息间隔从现在重新计时", "Settings saved. The interval restarts from now.");

        public static string[] ExitModeItems => IsEnglish
            ? new[] { "Hold 3 seconds", "Enter a code", "Locked first 70%" }
            : new[] { "长按 3 秒退出", "输入验证码退出", "前 70% 时间禁止退出" };

        public static string[] LanguageItems => IsEnglish
            ? new[] { "System default", "中文", "English" }
            : new[] { "跟随系统", "中文", "English" };

        // 休息界面
        public static string RestTitle => T("休息一下", "Take a break");
        public static string ExitHold => T("长按 3 秒退出", "Hold 3 s to exit");
        public static string ExitNeedCode => T("退出（需验证码）", "Exit (code required)");
        public static string ExitEarly => T("提前结束", "End early");
        public static string ExitEarlyFormat => T("提前结束（{0}）", "End early ({0})");
        public static string CaptchaTitle => T("请输入验证码以结束休息", "Enter the code to end the break");
        public static string CaptchaHint => T("输入上面的数字后按回车确认", "Type the digits above, then press Enter");
        public static string CaptchaWrong => T("验证码不正确，请按新验证码重新输入", "Wrong code, please type the new one");

        public static string[] Tips => IsEnglish
            ? new[]
            {
                "Breathe in for 4 seconds, then out for 6",
                "Look at something about 20 feet away",
                "Stand up, walk a little, roll your shoulders",
                "Close your eyes and relax the muscles around them",
                "Sip some water and let your body pause",
                "Roll your eyes slowly, then look far away"
            }
            : new[]
            {
                "慢慢吸气 4 秒，再缓缓呼气 6 秒",
                "把视线移到 6 米以外的地方",
                "站起来走动一下，活动肩膀和脖子",
                "闭上眼，放松一下眼周肌肉",
                "喝口水，让身体歇一会儿",
                "转转眼球，再看看远处"
            };
    }
}
