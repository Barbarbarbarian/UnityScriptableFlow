using System.IO;
using ScriptableFlow;
using UnityEditor;
using UnityEngine;

namespace ScriptableFlow.EditorUtils {
    /// <summary>
    /// BuildScript 专用 Inspector：Scenes 列表下方提供 "Add Scene..." 按钮，
    /// 弹出文件选择器选取场景后自动转为项目相对路径追加（项目外场景拒绝并警告）。
    /// 其余 UI（字段、Run / Open 按钮、上次执行）复用 <see cref="ScriptableFlowBaseEditor"/>。
    /// </summary>
    [CustomEditor(typeof(BuildScript))]
    public class BuildScriptEditor : ScriptableFlowBaseEditor {
        public override void OnInspectorGUI() {
            serializedObject.Update();
            DrawPropertiesExcluding("m_Script", "Scenes");
            DrawScenesField();
            serializedObject.ApplyModifiedProperties();
            DrawRunSection();
        }

        /// <summary>默认的 Scenes 列表 UI + "Add Scene..." 文件选择按钮。</summary>
        private void DrawScenesField() {
            var scenes = serializedObject.FindProperty("Scenes");
            EditorGUILayout.PropertyField(scenes, true);

            // 条目有效性警告（与执行前快速失败共用 ValidateScenes 规则）
            var problems = BuildScript.ValidateScenes(((BuildScript)target).Scenes);
            if (problems.Length > 0) {
                EditorGUILayout.HelpBox("Invalid scene entries:\n- " + string.Join("\n- ", problems), MessageType.Warning);
            }

            if (GUILayout.Button("Add Scene...", EditorStyles.miniButton)) {
                var picked = EditorUtility.OpenFilePanel("Select Scene", StartDirectory(scenes), "unity");
                if (string.IsNullOrEmpty(picked)) return;

                var relative = PathUtils.ToProjectRelative(picked);
                if (Path.IsPathRooted(relative)) {
                    Debug.LogWarning($"[BuildScript] Scene is outside the project and cannot be built - skipped: {picked}");
                    return;
                }

                scenes.arraySize++;
                scenes.GetArrayElementAtIndex(scenes.arraySize - 1).stringValue = relative;
            }
        }

        /// <summary>文件选择器的起始目录：首个场景所在目录 → Assets/Scenes → Assets。</summary>
        private static string StartDirectory(SerializedProperty scenes) {
            if (scenes != null && scenes.arraySize > 0) {
                var first = PathUtils.ToAbsoluteForDisplay(scenes.GetArrayElementAtIndex(0).stringValue);
                if (!string.IsNullOrEmpty(first)) {
                    var dir = Path.GetDirectoryName(first);
                    if (Directory.Exists(dir)) return dir;
                }
            }

            var scenesFolder = Path.Combine(PathUtils.ProjectRoot, "Assets", "Scenes");
            return Directory.Exists(scenesFolder) ? scenesFolder : Path.Combine(PathUtils.ProjectRoot, "Assets");
        }

        /// <summary>DrawDefaultInspector 的跳过版：按顺序绘制序列化属性，跳过指定字段。</summary>
        private void DrawPropertiesExcluding(params string[] excluded) {
            var prop = serializedObject.GetIterator();
            var enterChildren = true;
            while (prop.NextVisible(enterChildren)) {
                enterChildren = false;
                if (System.Array.IndexOf(excluded, prop.name) >= 0) continue;
                EditorGUILayout.PropertyField(prop, true);
            }
        }
    }
}
