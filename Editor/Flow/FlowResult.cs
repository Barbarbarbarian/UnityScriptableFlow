using System.Collections.Generic;

namespace ScriptableFlow {
    /// <summary>
    /// Process 执行结果上下文。替代旧的 <see cref="Dictionary{TKey,TValue}"/> 传参模式。
    /// <para>Success 明确定义成功/失败，ErrorMessage 携带错误信息，Data 字典传递业务参数。</para>
    /// </summary>
    public class FlowResult {
        /// <summary>是否执行成功。</summary>
        public bool Success { get; set; } = true;

        /// <summary>失败时的错误信息。</summary>
        public string ErrorMessage { get; set; }

        /// <summary>业务参数/返回值（替代旧版魔法字符串 key）。</summary>
        public Dictionary<string, string> Data { get; } = new Dictionary<string, string>();

        public FlowResult() { }

        private FlowResult(bool success, string error = null) {
            Success = success;
            ErrorMessage = error;
        }

        /// <summary>创建成功结果。</summary>
        public static FlowResult Ok() => new FlowResult(true);

        /// <summary>创建失败结果。</summary>
        public static FlowResult Fail(string error = null) => new FlowResult(false, error ?? "Unknown error");
    }

    /// <summary>
    /// 跨步骤共享的 Data 键集中定义，防止各步骤内拼写漂移。
    /// 值沿用历史字符串，保持既有资产与外部脚本兼容。
    /// </summary>
    public static class FlowResultKeys {
        /// <summary>构建输出目录（BuildScript 写入）。</summary>
        public const string BuildPath = "BuildPath";
        /// <summary>Burst 调试符号目录（BuildScript 写入）。</summary>
        public const string DoNotShipDir = "DoNotShipDir";
        /// <summary>Debug / Release（BuildScript 写入）。</summary>
        public const string BuildType = "Type";
        /// <summary>目标平台名（BuildScript 写入）。</summary>
        public const string Platform = "Platform";
        /// <summary>附加信息（BuildScript 写入）。</summary>
        public const string AdditionalInfo = "AdditionalInfo";
        /// <summary>构建号（BuildScript 写入）。</summary>
        public const string BuildNum = "BuildNum";
        /// <summary>压缩包路径（CompressAndCopy 写入）。</summary>
        public const string ZipPath = "ZipPath";
        /// <summary>已删除的调试符号目录数（DeleteDebugSymbols 写入）。</summary>
        public const string DeletedCount = "DeletedCount";
        /// <summary>已删除的调试符号目录列表，分号分隔（DeleteDebugSymbols 写入）。</summary>
        public const string DeletedDirectories = "DeletedDirectories";
    }
}
