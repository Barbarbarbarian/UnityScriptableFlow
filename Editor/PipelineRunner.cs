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
                ExpandStep(plan.Steps, root, visiting, 0,
                    name => { if (plan.CycleError == null) plan.CycleError = $"循环引用：{name}"; });
            }
            catch (System.Exception e) {
                plan.Error = e.Message;
            }
            return plan;
        }

        private static void ExpandStep(List<PlanStep> steps, ScriptableFlowBase process, HashSet<ScriptableFlowBase> visiting, int indent, Action<string> cycle = null) {
            if (process == null) return;

            if (!visiting.Add(process)) {
                steps.Add(new PlanStep { Label = $"⚠ 循环引用：{process.Name}（已展开过，跳过）", Indent = indent });
                // 预览继续（跳过重入），但标记为不可执行——由 Execute 的入口预检兜底
                cycle?.Invoke(process.Name);
                return;
            }

            // Pre
            if (process.PreProcesses != null) {
                foreach (var pre in process.PreProcesses) {
                    ExpandStep(steps, pre, visiting, indent + 1, cycle);
                }
            }

            // 自身
            steps.Add(new PlanStep { Process = process, Label = process.Name, Indent = indent });

            // FlowSequence 展开子流程
            if (process is FlowSequence seq && seq.Processes != null) {
                foreach (var child in seq.Processes) {
                    ExpandStep(steps, child, visiting, indent + 1, cycle);
                }
            }

            // Post
            if (process.PostProcesses != null) {
                foreach (var post in process.PostProcesses) {
                    ExpandStep(steps, post, visiting, indent + 1, cycle);
                }
            }

            visiting.Remove(process);
        }

        private void OnGUI() {
            if (_needsRefresh) RefreshPlans();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Pipeline Runner", EditorStyles.boldLabel);

            if (_plans.Count == 0) {
                EditorGUILayout.HelpBox("项目中未找到 Process 资产（BuildScript、FlowSequence 等）。\n右键 Project → Create → Tools → 创建。", MessageType.Info);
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
                    EditorGUILayout.HelpBox($"展开失败：{plan.Error}", MessageType.Error);
                } else if (!string.IsNullOrEmpty(plan.CycleError)) {
                    EditorGUILayout.HelpBox($"{plan.CycleError}——已禁止执行（点击执行也会被入口预检拦下，零副作用）", MessageType.Warning);
                } else if (plan.Steps.Count == 0) {
                    EditorGUILayout.LabelField("（无步骤）", EditorStyles.miniLabel);
                } else {
                    EditorGUI.indentLevel++;
                    foreach (var step in plan.Steps) {
                        var indent = new string(' ', step.Indent * 2);
                        var isInternal = step.Process == null; // label-only step
                        if (isInternal) {
                            EditorGUILayout.LabelField($"{indent}{step.Label}", EditorStyles.miniLabel);
                        } else {
                            EditorGUILayout.LabelField($"{indent}▶ {step.Label}", EditorStyles.miniLabel);
                        }
                    }
                    EditorGUI.indentLevel--;
                }

                EditorGUILayout.BeginHorizontal();
                {
                    GUI.enabled = !EditorApplication.isCompiling && string.IsNullOrEmpty(plan.Error) && string.IsNullOrEmpty(plan.CycleError);
                    if (GUILayout.Button("▶ 执行", GUILayout.Width(100), GUILayout.Height(24))) {
                        ExecutePlan(plan, path);
                        GUIUtility.ExitGUI();
                    }
                    GUI.enabled = true;

                    if (GUILayout.Button("打开", GUILayout.Width(60))) {
                        Selection.activeObject = plan.Root;
                    }
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
        }

        private static void ExecutePlan(Plan plan, string path) {
            EditorUtility.DisplayProgressBar(plan.Root.Name, "执行中…", 0.5f);
            var result = plan.Root.Execute();
            EditorUtility.ClearProgressBar();

            if (result.Success) {
                Debug.Log($"[PipelineRunner] 「{plan.Root.Name}」执行成功。");
                EditorUtility.DisplayDialog("执行完成", $"「{plan.Root.Name}」执行成功。", "确定");
            } else {
                Debug.LogError($"[PipelineRunner] 「{plan.Root.Name}」执行失败：{result.ErrorMessage}");
                EditorUtility.DisplayDialog("执行失败", $"「{plan.Root.Name}」\n{result.ErrorMessage}", "确定");
            }
        }
    }
}
