using System;
using System.Collections.Generic;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEditor;
using UnityEngine;

namespace ScriptableFlow {
    /// <summary>
    /// 编辑器自动化 Process 基类。ScriptableObject，支持链式调用 + 进度上报 + 取消。
    /// <para>执行顺序：PreProcesses → ExecuteInternal → PostProcesses。
    /// 任何环节返回 <see cref="FlowResult.Success"/> 为 false 时中断链式。
    /// 用户点取消时，<see cref="CancellationToken"/> 触发。</para>
    /// </summary>
    public abstract class ScriptableFlowBase : ScriptableObject {
        private static int _recursionDepth;
        private const int MaxRecursionDepth = 32;

        public string Name;

        /// <summary>这个流程是干什么的（人写的用途说明）。Agent 经 Describe/ListFlows 读取；
        /// 留空时下游展示回退到 <see cref="TypeHint"/>。</summary>
        [TextArea] public string Description;

        /// <summary>类型级的一句话说明（"目录复制…"之类）。内置步骤各自覆写；
        /// 自定义步骤可 override 提供默认描述，用户填了 <see cref="Description"/> 时以其为准。</summary>
        public virtual string TypeHint => GetType().Name;

        /// <summary>
        /// 本资产的实际配置值摘要（实例级，与类型级的 <see cref="TypeHint"/> 互补）。
        /// 内置步骤覆写为精选字段；基类反射兜底遍历公共字段（自定义步骤零成本自动内联）。
        /// 供 Describe/ListFlows/ToString 内联输出。
        /// </summary>
        public virtual string ConfigSummary() {
            var sb = new System.Text.StringBuilder();
            foreach (var f in GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)) {
                if (f.Name == nameof(Name) || f.Name == nameof(Description) ||
                    f.Name == nameof(PreProcesses) || f.Name == nameof(PostProcesses)) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(f.Name).Append('=');
                var v = f.GetValue(this);
                if (v == null || (v is UnityEngine.Object uo && !uo)) { sb.Append("null"); continue; }
                if (v is System.Collections.ICollection col) { sb.Append($"[{col.Count} items]"); continue; }
                sb.Append(Trunc(v.ToString(), 60));
            }
            return sb.ToString();
        }

        /// <summary>截断过长的值（配置摘要与路径展示用）。</summary>
        protected static string Trunc(string s, int max) {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return s.Substring(0, max - 1) + "…";
        }

        /// <summary>
        /// "Name (Type) - 描述; 配置" 形式的摘要：任何日志/字符串插值/集合渲染
        /// （如 UCMD 的 log）都自动可读。结构化消费请走 Describe/ListFlows。
        /// </summary>
        public override string ToString() {
            var desc = string.IsNullOrEmpty(Description) ? TypeHint : Description;
            var cfg = ConfigSummary();
            return string.IsNullOrEmpty(cfg)
                ? $"{Name} ({GetType().Name}) - {desc}"
                : $"{Name} ({GetType().Name}) - {desc}; {cfg}";
        }

        public List<ScriptableFlowBase> PreProcesses;
        public List<ScriptableFlowBase> PostProcesses;

        [SerializeField] private string _lastRunTime;
        [SerializeField] private string _lastResult;

        /// <summary>上次执行时间（只读），供 Inspector 展示。</summary>
        public string LastRunTime => _lastRunTime;
        /// <summary>上次执行结果（只读），供 Inspector 展示。</summary>
        public string LastResult => _lastResult;

        private void Awake() {
            if (string.IsNullOrEmpty(Name)) {
                Name = GetType().ToString();
            }
        }

        /// <summary>
        /// 执行本 Process 及其 Pre/Post 链。
        /// </summary>
        public FlowResult Execute(FlowResult input = null, IProgress<float> progress = null) {
            if (_recursionDepth == 0) {
                // 最外层调用做一次环检测：发现即阻止，零副作用（否则运行时守卫中止前
                // 前 32 层的 ExecuteInternal 都是真实执行的——循环里的构建/压缩会反复真跑）
                var cycle = FindCyclePath(this);
                if (cycle != null) {
                    var fail = FlowResult.Fail($"cycle detected, execution blocked: {cycle}");
                    Debug.LogError($"[{Name}] {fail.ErrorMessage}");
                    SaveLastResult(fail);
                    return fail;
                }
            }

            if (++_recursionDepth > MaxRecursionDepth) {
                // 配对递减，保持计数器平衡；祖先帧的 finally 会继续减回 0
                _recursionDepth--;
                Debug.LogError($"[{Name}] Recursion depth limit ({MaxRecursionDepth}) exceeded - possible flow cycle detected, aborting.");
                var overflow = FlowResult.Fail("flow cycle (recursion depth limit exceeded)");
                SaveLastResult(overflow);
                return overflow;
            }

            var cts = new CancellationTokenSource();
            IProgress<float> progressReporter = progress;
            if (progressReporter == null) {
                // Headless（Runner 驱动）下跳过可取消进度条——无人值守没有"点取消"的人
                progressReporter = ScriptableFlowRunner.Headless
                    ? NullProgress.Instance
                    : new EditorProgressReporter(Name, cts);
            }
            try {
                var result = input ?? FlowResult.Ok();
                if (!result.Success) {
                    Debug.LogWarning($"[{Name}] 上游返回失败，跳过。原因：{result.ErrorMessage}");
                    SaveLastResult(result);
                    return result;
                }

                // ── PreProcesses ──
                if (PreProcesses != null) {
                    for (int i = 0; i < PreProcesses.Count; i++) {
                        var pre = PreProcesses[i];
                        if (pre == null) continue;
                        result = pre.Execute(result, progressReporter);
                        if (!result.Success) {
                            Debug.LogError($"[{Name}] PreProcess '{pre.Name}' 失败：{result.ErrorMessage}");
                            SaveLastResult(result);
                            return result;
                        }
                    }
                }

                cts.Token.ThrowIfCancellationRequested();

                // ── 主处理 ──
                result = ExecuteInternal(result, progressReporter, cts.Token);
                if (!result.Success) {
                    Debug.LogError($"[{Name}] 执行失败：{result.ErrorMessage}");
                    SaveLastResult(result);
                    return result;
                }

                // ── PostProcesses ──
                if (PostProcesses != null) {
                    for (int i = 0; i < PostProcesses.Count; i++) {
                        var post = PostProcesses[i];
                        if (post == null) continue;
                        result = post.Execute(result, progressReporter);
                        if (!result.Success) {
                            Debug.LogError($"[{Name}] PostProcess '{post.Name}' 失败：{result.ErrorMessage}");
                            SaveLastResult(result);
                            return result;
                        }
                    }
                }

                SaveLastResult(result);

                return result;
            }
            catch (OperationCanceledException) {
                Debug.LogWarning($"[{Name}] Cancelled by user.");
                SaveLastResult(FlowResult.Fail("Cancelled"));
                return FlowResult.Fail("Cancelled");
            }
            catch (Exception e) {
                Debug.LogError($"[{Name}] 异常：{e.Message}\n{e.StackTrace}");
                SaveLastResult(FlowResult.Fail(e.Message));
                return FlowResult.Fail(e.Message);
            }
            finally {
                (progressReporter as IDisposable)?.Dispose();
                cts.Dispose();
                // 每一帧 Execute 必须配对递减（含上方所有提前 return）：
                // 否则计数器漂移会误报"流程循环"，且 Flash 的归零判断永久失效。
                _recursionDepth--;
                if (_recursionDepth == 0) {
                    EditorTaskbar.Flash();
                }
            }
        }

        /// <summary>
        /// 从 root 沿 Pre / 子流程 / Post 边做 DFS 环检测（白灰黑三色）。
        /// 返回环路径字符串（如 "A → B → A"），无环返回 null。
        /// 图规模是资产级的小（几十节点），每次最外层执行付出一次 O(V+E) 可忽略。
        /// 公开给自动化工具：派发前可先探测目标流程是否存在环。
        /// </summary>
        public static string FindCyclePath(ScriptableFlowBase root) {
            var inPath = new HashSet<ScriptableFlowBase>();
            var done = new HashSet<ScriptableFlowBase>();
            var path = new List<ScriptableFlowBase>();
            string found = null;

            void Visit(ScriptableFlowBase node) {
                if (found != null || node == null || done.Contains(node)) return;
                if (!inPath.Add(node)) {
                    // 灰节点命中：从其在当前路径首次出现处截出环
                    var idx = path.IndexOf(node);
                    var cycle = path.GetRange(idx, path.Count - idx);
                    cycle.Add(node);
                    found = string.Join(" → ", cycle.ConvertAll(c => c.Name));
                    return;
                }
                path.Add(node);
                if (node.PreProcesses != null)
                    foreach (var c in node.PreProcesses) Visit(c);
                if (found == null && node is FlowSequence seq && seq.Processes != null)
                    foreach (var c in seq.Processes) Visit(c);
                if (found == null && node.PostProcesses != null)
                    foreach (var c in node.PostProcesses) Visit(c);
                if (found == null) {
                    done.Add(node);
                    path.RemoveAt(path.Count - 1);
                    inPath.Remove(node);
                }
            }

            Visit(root);
            return found;
        }

        /// <summary>子类实现具体的处理逻辑。</summary>
        protected abstract FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct);

        /// <summary>
        /// 本 Process 的主要产物文件路径（绝对或项目相对），供 Inspector 的"打开生成文件"按钮使用。
        /// 返回 null / 空表示本 Process 没有单一产物（如拷贝、清理类），Inspector 不显示按钮。
        /// 默认实现返回 null。
        /// </summary>
        public virtual string GetGeneratedFilePath() {
            return null;
        }

        private void SaveLastResult(FlowResult result) {
            _lastRunTime = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            _lastResult = result.Success ? "Success" : $"Failed: {result.ErrorMessage}";
            UnityEditor.EditorUtility.SetDirty(this);
        }

        /// <summary>Headless 执行用的空进度上报器：不渲染进度条，无取消入口。</summary>
        private sealed class NullProgress : IProgress<float> {
            public static readonly NullProgress Instance = new NullProgress();
            public void Report(float value) { }
        }

        /// <summary>
        /// 用 <see cref="EditorUtility.DisplayCancelableProgressBar"/> 实现的进度上报器。
        /// Report 时显示进度条；用户点 Cancel 时触发取消。
        /// </summary>
        private class EditorProgressReporter : IProgress<float>, IDisposable {
            private readonly string _title;
            private readonly CancellationTokenSource _cts;
            private bool _done;

            public EditorProgressReporter(string title, CancellationTokenSource cts) {
                _title = title;
                _cts = cts;
            }

            public void Report(float value) {
                if (_done) return;
                if (EditorUtility.DisplayCancelableProgressBar(_title, $"{(value * 100):F0}%", value)) {
                    _cts.Cancel();
                }
                if (value >= 1f) {
                    EditorUtility.ClearProgressBar();
                    _done = true;
                }
            }

            public void Dispose() {
                if (!_done) EditorUtility.ClearProgressBar();
                _done = true;
            }
        }
    }
}
