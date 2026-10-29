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
}
