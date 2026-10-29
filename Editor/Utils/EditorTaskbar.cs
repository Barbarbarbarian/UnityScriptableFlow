using System.Runtime.InteropServices;
using UnityEditor;

namespace ScriptableFlow.EditorUtils {
    /// <summary>
    /// 编辑器任务栏通知工具。当前仅支持 Windows（通过 #if UNITY_EDITOR_WIN 隔离平台代码）。
    /// </summary>
    public static class EditorTaskbar {
        /// <summary>闪烁任务栏图标，提醒用户操作完成。非 Windows 平台安全无操作。</summary>
        public static void Flash() {
#if UNITY_EDITOR_WIN
            FlashWindowEx();
#endif
        }

#if UNITY_EDITOR_WIN
        // ── Windows P/Invoke ──

        [DllImport("user32.dll")]
        private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        [DllImport("user32.dll")]
        private static extern System.IntPtr GetActiveWindow();

        private const uint FLASHW_ALL = 3;          // 闪烁标题 + 任务栏按钮
        private const uint FLASHW_TIMERNOFG = 12;   // 直到窗口被激活才停止

        private static void FlashWindowEx() {
            var hwnd = GetActiveWindow();
            if (hwnd == System.IntPtr.Zero) return;

            var info = new FLASHWINFO {
                cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(),
                hwnd = hwnd,
                dwFlags = FLASHW_ALL | FLASHW_TIMERNOFG,
                uCount = 3,     // 闪烁次数（FLASHW_TIMERNOFG 下此值无效）
                dwTimeout = 0   // 默认光标闪烁速度
            };

            FlashWindowEx(ref info);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FLASHWINFO {
            public uint cbSize;
            public System.IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }
#endif
    }
}
