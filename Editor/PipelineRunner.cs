using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ScriptableFlow.EditorUtils {
    /// <summary>
    /// 流程执行器窗口。列出项目中的所有 DevProcessBase 资产，递归展开 Pre/Post/子流程。
    /// </summary>
    public class PipelineRunner : EditorWindow {
        private Vector2 _scrollPosition;
        private readonly Dictionary<string, Plan> _plans = new Dictionary<string, Plan>();
        private bool _needsRefresh = true;

        // ── 展开后的执行计划 ──
        private class Plan {
            public ScriptableFlowBase Root;
            public List<PlanStep> Steps = new List<PlanStep>();
            public string Error; // cycle detection error
            public string CycleError; // 执行前环检测命中：禁止执行（预览仍展开到警告处）
        }

        private struct PlanStep {
            public ScriptableFlowBase Process;
            public string Label;
            public int Indent;
            /// <summary>步骤阶段："self" / "pre" / "child" / "post"（与 Describe 的 Kind 同构，child 归入本体段渲染）。</summary>
            public string Kind;
        }

        [MenuItem("Tools/Pipeline Runner")]
        private static void Open() {
            var w = GetWindow<PipelineRunner>("Pipeline Runner");
            w.Show();
        }

        private void OnEnable() {
            _needsRefresh = true;
            EditorApplication.projectChanged += OnProjectChanged;
        }

        private void OnDisable() {
            EditorApplication.projectChanged -= OnProjectChanged;
        }

        private void OnProjectChanged() {
            _needsRefresh = true;
            Repaint();
        }

	private void RefreshPlans() {
            _plans.Clear();

            // 只支持 BuildScript 和 FlowSequence（根扫描逻辑与 ScriptableFlowRunner 共享）
            foreach (var (process, path) in ScriptableFlowRunner.ScanRootFlows()) {
                _plans[path] = BuildPlan(process);
            }
            _needsRefresh = false;
        }

        private static Plan BuildPlan(ScriptableFlowBase root) {
            var plan = new Plan { Root = root };
            var visiting = new HashSet<ScriptableFlowBase>();
            try {
                ExpandStep(plan.Steps, root, "self", visiting, 0,
                    name => { if (plan.CycleError == null) plan.CycleError = $"Cycle detected: {name}"; });
            }
            catch (System.Exception e) {
                plan.Error = e.Message;
            }
            return plan;
        }

        private static void ExpandStep(List<PlanStep> steps, ScriptableFlowBase process, string kind, HashSet<ScriptableFlowBase> visiting, int indent, Action<string> cycle = null) {
            if (process == null) return;

            if (!visiting.Add(process)) {
                steps.Add(new PlanStep { Label = $"⚠ Cycle detected: {process.Name} (already expanded, skipped)", Indent = indent, Kind = kind });
                // 预览继续（跳过重入），但标记为不可执行——由 Execute 的入口预检兜底
                cycle?.Invoke(process.Name);
                return;
            }

            // 根流程的直接前/后处理项与本体平级（不加缩进）；嵌套链（它们自己的前/后处理）再缩进一级
            var childIndent = kind == "self" ? indent : indent + 1;

            // Pre
            if (process.PreProcesses != null) {
                foreach (var pre in process.PreProcesses) {
                    ExpandStep(steps, pre, "pre", visiting, childIndent, cycle);
                }
            }

            // 自身
            steps.Add(new PlanStep { Process = process, Label = process.Name, Indent = indent, Kind = kind });

            // FlowSequence 展开子流程
            if (process is FlowSequence seq && seq.Processes != null) {
                foreach (var child in seq.Processes) {
                    ExpandStep(steps, child, "child", visiting, indent + 1, cycle);
                }
            }

            // Post
            if (process.PostProcesses != null) {
                foreach (var post in process.PostProcesses) {
                    ExpandStep(steps, post, "post", visiting, childIndent, cycle);
                }
            }

            visiting.Remove(process);
        }

        private void OnGUI() {
            if (_needsRefresh) RefreshPlans();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Pipeline Runner", EditorStyles.boldLabel);

            if (_plans.Count == 0) {
                EditorGUILayout.HelpBox("No flow assets found in the project (BuildScript, FlowSequence, ...).\nRight-click in Project → Create → Scriptable Flow to create one.", MessageType.Info);
                return;
            }

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            foreach (var kv in _plans) {
                DrawPlan(kv.Key, kv.Value);
                EditorGUILayout.Space();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawPlan(string path, Plan plan) {
            if (plan == null || plan.Root == null) return;

            EditorGUILayout.BeginVertical(GUI.skin.box);
            {
                EditorGUILayout.LabelField(plan.Root.Name, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(path, EditorStyles.miniLabel);

                if (!string.IsNullOrEmpty(plan.Error)) {
                    EditorGUILayout.HelpBox($"Expansion failed: {plan.Error}", MessageType.Error);
                } else if (!string.IsNullOrEmpty(plan.CycleError)) {
                    EditorGUILayout.HelpBox($"{plan.CycleError} - execution disabled (the entry pre-check would block it with zero side effects)", MessageType.Warning);
                } else if (plan.Steps.Count == 0) {
                    EditorGUILayout.LabelField("(no steps)", EditorStyles.miniLabel);
                } else {
                    EditorGUI.indentLevel++;
                    // 阶段分隔（仅前处理/后处理存在时插入，单段流程不加噪音）
                    bool multiSection = false;
                    foreach (var s0 in plan.Steps) {
                        if (s0.Kind == "pre" || s0.Kind == "post") { multiSection = true; break; }
                    }
                    string currentSection = null;
                    foreach (var step in plan.Steps) {
                        var indent = new string(' ', step.Indent * 2);
                        var isInternal = step.Process == null; // label-only step
                        var section = SectionOf(step.Kind);
                        if (multiSection && section != currentSection) {
                            DrawSectionHeader(section);
                            currentSection = section;
                        }
                        if (isInternal) {
                            EditorGUILayout.LabelField($"{indent}{step.Label}", EditorStyles.miniLabel);
                        } else {
                            EditorGUILayout.LabelField($"{indent}{step.Label}", EditorStyles.miniLabel);
                        }
                    }
                    EditorGUI.indentLevel--;
                }

                EditorGUILayout.BeginHorizontal();
                {
                    GUI.enabled = !EditorApplication.isCompiling && string.IsNullOrEmpty(plan.Error) && string.IsNullOrEmpty(plan.CycleError);
                    // 两键同尺寸；用颜色区分主次：Run 绿色主操作，Open 中性次操作
                var oldBackground = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.62f, 0.92f, 0.62f);
                if (GUILayout.Button("Run", GUILayout.Width(80), GUILayout.Height(24))) {
                    GUI.backgroundColor = oldBackground;
                    ExecutePlan(plan, path);
                    GUIUtility.ExitGUI();
                }
                GUI.backgroundColor = new Color(0.82f, 0.82f, 0.82f);
                GUI.enabled = true;

                if (GUILayout.Button("Open", GUILayout.Width(80), GUILayout.Height(24))) {
                    GUI.backgroundColor = oldBackground;
                    Selection.activeObject = plan.Root;
                }
                GUI.backgroundColor = oldBackground;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
        }

        /// <summary>Kind 归段：pre → 前处理，post → 后处理，self/child/未知 → 本体。</summary>
        private static string SectionOf(string kind) {
            if (kind == "pre") return "pre";
            if (kind == "post") return "post";
            return "self";
        }

        /// <summary>阶段分隔行：暗色小字，深浅色主题均可读。</summary>
        private static void DrawSectionHeader(string section) {
            var name = section == "pre" ? "Pre-processing" : section == "post" ? "Post-processing" : "Flow";
            var old = GUI.contentColor;
            GUI.contentColor = new Color(0.65f, 0.65f, 0.65f);
            EditorGUILayout.LabelField($"── {name} ──", EditorStyles.miniLabel);
            GUI.contentColor = old;
        }

        private static void ExecutePlan(Plan plan, string path) {
            EditorUtility.DisplayProgressBar(plan.Root.Name, "Executing...", 0.5f);
            var result = plan.Root.Execute();
            EditorUtility.ClearProgressBar();

            if (result.Success) {
                Debug.Log($"[PipelineRunner] '{plan.Root.Name}' succeeded.");
                EditorUtility.DisplayDialog("Execution finished", $"'{plan.Root.Name}' succeeded.", "OK");
            } else {
                Debug.LogError($"[PipelineRunner] '{plan.Root.Name}' failed: {result.ErrorMessage}");
                EditorUtility.DisplayDialog("Execution failed", $"'{plan.Root.Name}'\n{result.ErrorMessage}", "OK");
            }
        }
    }
}
