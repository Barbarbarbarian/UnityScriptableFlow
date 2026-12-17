using System.IO;
using UnityEditor;
using UnityEngine;

namespace ScriptableFlow.EditorUtils {
    /// <summary>
    /// DevProcessBase 及其所有子类的自定义 Inspector。
    /// 在默认 Inspector 下方添加"执行"按钮和上次执行结果。
    /// <para>子类重写 <see cref="ScriptableFlowBase.GetGeneratedFilePath"/> 返回产物路径后，
    /// 这里会显示"打开生成文件"按钮（HTML 用浏览器打开，其他文件在文件管理器中定位选中）。</para>
    /// </summary>
    [CustomEditor(typeof(ScriptableFlowBase), true)]
    public class ScriptableFlowBaseEditor : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();
            DrawRunSection();
            }

            /// <summary>Run / Open Generated File buttons and last-run readout (reused by derived editors).</summary>
            protected void DrawRunSection() {
            var process = target as ScriptableFlowBase;
            if (process == null) return;

            EditorGUILayout.Space();

            // ── 执行 / 打开生成文件 ──
            string generatedPath = process.GetGeneratedFilePath();
            if (string.IsNullOrEmpty(generatedPath)) {
                if (GUILayout.Button("Run", GUILayout.Height(30))) {
                    process.Execute();
                }
            }
            else {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Run", GUILayout.Height(30))) {
                    process.Execute();
                }
                if (GUILayout.Button("Open Generated File", GUILayout.Height(30))) {
                    OpenGeneratedFile(generatedPath);
                }
                EditorGUILayout.EndHorizontal();
            }

            // ── 上次执行结果（只读） ──
            // 不使用 SerializedProperty：Execute() 会同步运行整个流水线并多次 SetDirty，
            // 期间 Inspector 持有的 SerializedObject 可能被 Dispose，此时即使重新
            // FindProperty 拿到的 SerializedProperty 仍指向已失效对象，访问其
            // stringValue 会抛 "SerializedObject of SerializedProperty has been Disposed"。
            // 改为直接读 C# 对象的只读属性，绕开 SerializedObject。
            string runTime = process.LastRunTime;
            string result = process.LastResult;

            if (!string.IsNullOrEmpty(runTime) || !string.IsNullOrEmpty(result)) {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Last Run", EditorStyles.boldLabel);
                GUI.enabled = false;
                EditorGUILayout.LabelField("Time", runTime);
                EditorGUILayout.LabelField("Result", result);
                GUI.enabled = true;
            }
        }

        /// <summary>
        /// 打开产物文件：HTML 用系统默认浏览器打开（可视化地图即点即看），
        /// 其他文件在文件管理器中定位并选中（不误触打开二进制）。
        /// </summary>
        private static void OpenGeneratedFile(string path) {
            string absolute = path;
            if (!Path.IsPathRooted(absolute)) {
                string root = Application.dataPath.Substring(0, Application.dataPath.Length - "/Assets".Length);
                absolute = Path.GetFullPath(Path.Combine(root, path));
            }

            if (!File.Exists(absolute)) {
                Debug.LogWarning($"[DevProcess] Generated file does not exist yet (run once first): {absolute}");
                return;
            }

            if (absolute.EndsWith(".html", System.StringComparison.OrdinalIgnoreCase)) {
                Application.OpenURL("file:///" + absolute.Replace('\\', '/'));
            }
            else {
                // explorer /select 定位选中；路径用引号包裹防空格
                System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{absolute}\"");
            }
        }
    }
}
