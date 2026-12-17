using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEditor;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ScriptableFlow {
    /// <summary>可执行根流程的发现信息（ListFlows 返回）。</summary>
    public class FlowInfo {
        /// <summary>资产项目相对路径（可传给 Run / RunAsync）。</summary>
        public string Path;
        /// <summary>资产 Name 字段。</summary>
        public string Name;
        /// <summary>流程类名（BuildScript / FlowSequence）。</summary>
        public string TypeName;
        /// <summary>用户填写的用途说明（ScriptableFlowBase.Description）。</summary>
        public string Description;
        /// <summary>类型级一句话说明；Description 为空时的回退。</summary>
        public string TypeHint;
        /// <summary>本资产实际配置值摘要（ConfigSummary）。</summary>
        public string Config;

        /// <summary>"TypeName Path (Name) - 描述; 配置" 形式，供日志与集合渲染直接可读。</summary>
        public override string ToString() {
            var desc = string.IsNullOrEmpty(Description) ? TypeHint : Description;
            var cfg = string.IsNullOrEmpty(Config) ? "" : $"; {Config}";
            return $"{TypeName}  {Path}  ({Name}) - {desc}{cfg}";
        }
    }

    /// <summary>Describe 展开的单条步骤信息（前处理 → 根 → 后处理顺序，Depth 为层级）。</summary>
    public class StepInfo {
        /// <summary>层级：根为 0，其前/后处理与子流程为 1，依此递增。</summary>
        public int Depth;
        /// <summary>该步骤在链中的位置："root" / "pre" / "post" / "child"（FlowSequence 子流程）/ "cycle"（检测到环，跳过）/ "truncated"（超过 maxDepth 展开边界，子链未展开）。</summary>
        public string Kind;
        /// <summary>步骤资产的项目相对路径。</summary>
        public string AssetPath;
        /// <summary>资产 Name 字段。</summary>
        public string Name;
        /// <summary>流程类名。</summary>
        public string TypeName;
        /// <summary>用户填写的用途说明；空串表示未填写。</summary>
        public string Description;
        /// <summary>类型级一句话说明。</summary>
        public string TypeHint;
        /// <summary>本资产实际配置值摘要；cycle 条目为空。</summary>
        public string Config;

        /// <summary>"[kind] Name (Type) - 描述; 配置" 形式，供日志与集合渲染直接可读。</summary>
        public override string ToString() {
            var desc = string.IsNullOrEmpty(Description) ? TypeHint : Description;
            var cfg = string.IsNullOrEmpty(Config) ? "" : $"; {Config}";
            return $"[{Kind}] {Name} ({TypeName}) - {desc}{cfg}";
        }
    }

    /// <summary>
    /// 面向 Agent / 自动化工具（如 UnityUse UCMD）的静态执行入口。
    /// <para>ListFlows 发现可执行根；Run 同步执行短流程；RunAsync 派发长流程到
    /// 下一编辑器 tick 并以 Console marker 报告完成：
    /// <c>[ScriptableFlow] START {"job":...}</c> /
    /// <c>[ScriptableFlow] DONE {"job":...,"success":...,"data":{...}}</c>，
    /// 供日志过滤（UnityUse await_log）收集。</para>
    /// <para>Runner 驱动的执行自动进入 Headless 模式：跳过可取消进度条与逐步
    /// 确认对话框，无人值守会话不会因模态 UI 卡住。</para>
    /// </summary>
    public static class ScriptableFlowRunner {
        /// <summary>
        /// True = 无人值守执行中：跳过所有模态 UI（可取消进度条、逐步确认对话框）。
        /// 由 Run / RunAsync 自动置位与还原；GUI 执行保持 false。
        /// </summary>
        public static bool Headless;

        static int _running;

        /// <summary>
        /// 列出项目中所有可执行根流程（BuildScript / FlowSequence 资产）。
        /// 返回的 Path 可直接传给 <see cref="Run"/> / <see cref="RunAsync"/>。
        /// </summary>
        public static List<FlowInfo> ListFlows() {
            var flows = new List<FlowInfo>();
            foreach (var (flow, path) in ScanRootFlows()) {
                flows.Add(new FlowInfo {
                    Path = path,
                    Name = flow.Name,
                    TypeName = flow.GetType().Name,
                    Description = flow.Description,
                    TypeHint = flow.TypeHint,
                    Config = flow.ConfigSummary(),
                });
            }
            return flows;
        }

        /// <summary>
        /// 把一条流程展开成完整的执行链（前处理 → 根 → 后处理，递归 FlowSequence 子流程），
        /// 每步带层级、位置、资产路径与说明——供 Agent 在派发前理解"这条流程是干什么的"。
        /// 只读操作：与 Pipeline Runner 预览同语义，检测到环不抛错、插入 "cycle" 条目并跳过重入；
        /// 菱形引用（非环的共享引用）如实重复列出，与实际执行次数一致。
        /// 展开深度超过 <paramref name="maxDepth"/> 的子链以 "truncated" 条目标记（不静默丢弃）。
        /// </summary>
        /// <param name="assetPath">流程资产的项目相对（或项目内绝对）路径。</param>
        /// <param name="maxDepth">展开深度上限（根为 0）；默认 32，与运行时递归守卫同量级。</param>
        /// <exception cref="ArgumentException">路径无效或资产不存在。</exception>
        /// <exception cref="ArgumentOutOfRangeException">maxDepth 为负。</exception>
        public static List<StepInfo> Describe(string assetPath, int maxDepth = DefaultMaxDepth) {
            if (maxDepth < 0)
                throw new ArgumentOutOfRangeException(nameof(maxDepth), "maxDepth must be >= 0");
            var (flow, error) = LoadFlow(assetPath);
            if (flow == null) throw new ArgumentException(error, nameof(assetPath));

            var steps = new List<StepInfo>();
            var inPath = new HashSet<ScriptableFlowBase>();
            ExpandDescribe(steps, flow, 0, "root", inPath, maxDepth);
            return steps;
        }

        /// <summary>Describe 的默认展开深度上限。</summary>
        public const int DefaultMaxDepth = 32;

        static void ExpandDescribe(List<StepInfo> steps, ScriptableFlowBase node, int depth, string kind, HashSet<ScriptableFlowBase> inPath, int maxDepth) {
            if (node == null) return;
            if (!inPath.Add(node)) {
                steps.Add(new StepInfo {
                    Depth = depth,
                    Kind = "cycle",
                    Name = node.Name,
                    TypeName = node.GetType().Name,
                    Description = "Cycle detected: already expanded, skipped (execution is blocked by the entry pre-check)",
                });
                return;
            }

            if (node.PreProcesses != null)
                foreach (var c in node.PreProcesses) {
                    if (depth + 1 > maxDepth) { AddCut(steps, c, depth + 1, "pre", maxDepth); continue; }
                    ExpandDescribe(steps, c, depth + 1, "pre", inPath, maxDepth);
                }

            steps.Add(new StepInfo {
                Depth = depth,
                Kind = kind,
                AssetPath = AssetDatabase.GetAssetPath(node),
                Name = node.Name,
                TypeName = node.GetType().Name,
                Description = node.Description,
                TypeHint = node.TypeHint,
                Config = node.ConfigSummary(),
            });

            if (node is FlowSequence seq && seq.Processes != null)
                foreach (var c in seq.Processes) {
                    if (depth + 1 > maxDepth) { AddCut(steps, c, depth + 1, "child", maxDepth); continue; }
                    ExpandDescribe(steps, c, depth + 1, "child", inPath, maxDepth);
                }

            if (node.PostProcesses != null)
                foreach (var c in node.PostProcesses) {
                    if (depth + 1 > maxDepth) { AddCut(steps, c, depth + 1, "post", maxDepth); continue; }
                    ExpandDescribe(steps, c, depth + 1, "post", inPath, maxDepth);
                }

            inPath.Remove(node);
        }

        static void AddCut(List<StepInfo> steps, ScriptableFlowBase node, int depth, string kind, int maxDepth) {
            steps.Add(new StepInfo {
                Depth = depth,
                Kind = "truncated",
                AssetPath = node != null ? AssetDatabase.GetAssetPath(node) : null,
                Name = node?.Name,
                TypeName = node?.GetType().Name,
                Description = $"maxDepth={maxDepth} reached - sub-chain not expanded (does not affect execution; increase maxDepth to see more)",
            });
        }

        /// <summary>
        /// 同步执行一条流程并返回结果。适合复制、清理等短流程；
        /// 构建类长流程请用 <see cref="RunAsync"/>（避免调用方长时间阻塞）。
        /// </summary>
        public static FlowResult Run(string assetPath) {
            var (flow, error) = LoadFlow(assetPath);
            if (flow == null) return FlowResult.Fail(error);
            var cycle = ScriptableFlowBase.FindCyclePath(flow);
            if (cycle != null) return FlowResult.Fail($"cycle detected, execution blocked: {cycle}");
            if (!BeginRun()) return FlowResult.Fail("another Runner execution is already in progress (concurrent runs are not allowed)");

            var prevHeadless = Headless;
            Headless = true;
            try {
                return flow.Execute();
            }
            finally {
                Headless = prevHeadless;
                EndRun();
            }
        }

        /// <summary>
        /// 派发一条流程到下一编辑器 tick（主线程）执行，立即返回 jobId。
        /// 完成时向 Console 打
        /// <c>[ScriptableFlow] DONE {"job":"...","flow":"...","success":...,"durationSec":...,"data":{...}}</c>
        /// marker，供日志过滤收集（UnityUse await_log / get_logs）。
        /// 注意：派发与执行之间发生域重载（编译/切平台）会丢失回调——重新派发即可。
        /// </summary>
        /// <exception cref="ArgumentException">路径无效或资产不存在。</exception>
        /// <exception cref="InvalidOperationException">正在编译或已有执行在进行。</exception>
        public static string RunAsync(string assetPath) {
            var (flow, error) = LoadFlow(assetPath);
            if (flow == null) throw new ArgumentException(error, nameof(assetPath));
            var cycle = ScriptableFlowBase.FindCyclePath(flow);
            if (cycle != null)
                throw new InvalidOperationException($"cycle detected, execution blocked: {cycle}");
            if (EditorApplication.isCompiling)
                throw new InvalidOperationException("Unity is compiling scripts - dispatch after compilation finishes");
            if (!BeginRun())
                throw new InvalidOperationException("another Runner execution is already in progress (concurrent runs are not allowed)");

            var jobId = "flow_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            var prevHeadless = Headless;
            var sw = Stopwatch.StartNew();

            Debug.Log($"[ScriptableFlow] START {SummaryJson(jobId, flow.Name, null, 0, null)}");

            EditorApplication.CallbackFunction tick = null;
            tick = () => {
                EditorApplication.update -= tick;
                Headless = true;
                FlowResult result;
                try {
                    result = flow.Execute();
                }
                finally {
                    Headless = prevHeadless;
                    sw.Stop();
                    EndRun();
                }
                Debug.Log($"[ScriptableFlow] DONE {SummaryJson(jobId, flow.Name, result, sw.Elapsed.TotalSeconds, result?.ErrorMessage)}");
            };
            EditorApplication.update += tick;
            return jobId;
        }

        /// <summary>
        /// 扫描可执行根流程（BuildScript / FlowSequence）。PipelineRunner 与本类共享。
        /// </summary>
        internal static List<(ScriptableFlowBase flow, string path)> ScanRootFlows() {
            var roots = new List<(ScriptableFlowBase, string)>();
            foreach (var type in new[] { "t:BuildScript", "t:FlowSequence" }) {
                foreach (var guid in AssetDatabase.FindAssets(type)) {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var flow = AssetDatabase.LoadAssetAtPath<ScriptableFlowBase>(path);
                    if (flow != null) roots.Add((flow, path));
                }
            }
            return roots;
        }

        static (ScriptableFlowBase flow, string error) LoadFlow(string assetPath) {
            if (string.IsNullOrEmpty(assetPath))
                return (null, "asset path is empty");

            var normalized = assetPath.Replace('\\', '/');
            var root = PathUtils.ProjectRoot.Replace('\\', '/');
            if (Path.IsPathRooted(normalized)) {
                if (!normalized.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase)) {
                    return (null, $"path is outside the project root: {assetPath}");
                }
                normalized = normalized.Substring(root.Length + 1);
            }

            var flow = AssetDatabase.LoadAssetAtPath<ScriptableFlowBase>(normalized);
            if (flow == null)
                return (null, $"no ScriptableFlow asset at '{normalized}' (runnable roots: BuildScript / FlowSequence)");
            return (flow, null);
        }

        static bool BeginRun() => Interlocked.CompareExchange(ref _running, 1, 0) == 0;
        static void EndRun() => Interlocked.Exchange(ref _running, 0);

        /// <summary>marker 的 JSON 摘要。result 为 null 时（START）只含 job 与 flow。</summary>
        static string SummaryJson(string jobId, string flowName, FlowResult result, double durationSec, string error) {
            var sb = new StringBuilder(256);
            sb.Append('{');
            sb.Append("\"job\":\"").Append(EscapeJson(jobId)).Append("\",");
            sb.Append("\"flow\":\"").Append(EscapeJson(flowName)).Append('"');
            if (result != null) {
                sb.Append(",\"success\":").Append(result.Success ? "true" : "false");
                sb.Append(",\"durationSec\":").Append(durationSec.ToString("F1", CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(error))
                    sb.Append(",\"error\":\"").Append(EscapeJson(error)).Append('"');
                if (result.Data.Count > 0) {
                    sb.Append(",\"data\":{");
                    var first = true;
                    foreach (var kv in result.Data) {
                        if (!first) sb.Append(',');
                        first = false;
                        sb.Append('"').Append(EscapeJson(kv.Key)).Append("\":\"").Append(EscapeJson(kv.Value)).Append('"');
                    }
                    sb.Append('}');
                }
            }
            sb.Append('}');
            return sb.ToString();
        }

        static string EscapeJson(string s) {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (var c in s) {
                switch (c) {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
