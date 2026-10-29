using System.IO;
using UnityEditor;
using UnityEngine;

namespace ScriptableFlow.EditorUtils {
    /// <summary>标记字符串字段为文件夹路径，Inspector 显示 Browse 按钮。</summary>
    public class FolderPathAttribute : PropertyAttribute {
        /// <summary>false = 存相对于项目根目录的路径（如 "Assets/..."），这是推荐且默认的行为。
        /// true = 存绝对路径。</summary>
        public bool AbsolutePath { get; set; } = false;
    }

    /// <summary>标记字符串字段为文件路径，Inspector 显示 Browse 按钮。</summary>
    public class FilePathAttribute : PropertyAttribute {
        /// <summary>false = 存相对于项目根目录的路径（默认）；true = 存绝对路径。</summary>
        public bool AbsolutePath { get; set; } = false;
        public string Extensions { get; set; } = "";
    }

    internal static class PathUtils {
        /// <summary>项目根目录（Assets/ 的父级）。</summary>
        public static string ProjectRoot {
            get {
                var dataPath = Application.dataPath; // .../ProjectName/Assets
                return dataPath.Substring(0, dataPath.Length - "/Assets".Length);
            }
        }

        /// <summary>若路径在项目根目录下，转为相对路径；否则保留绝对路径。</summary>
        public static string ToProjectRelative(string absolutePath) {
            var root = ProjectRoot;
            if (absolutePath.StartsWith(root + "/") || absolutePath.StartsWith(root + "\\")) {
                return absolutePath.Substring(root.Length + 1).Replace('\\', '/');
            }
            return absolutePath;
        }

        /// <summary>若字段存的是相对路径，还原为绝对路径（供 OpenPanel 等 API 使用）。</summary>
        public static string ToAbsoluteForDisplay(string storedPath) {
            if (string.IsNullOrEmpty(storedPath) || Path.IsPathRooted(storedPath))
                return storedPath;
            // 相对路径 → 相对于项目根
            return Path.GetFullPath(Path.Combine(ProjectRoot, storedPath));
        }
    }

    [CustomPropertyDrawer(typeof(FolderPathAttribute))]
    public class FolderPathDrawer : PropertyDrawer {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) {
            if (property.propertyType != SerializedPropertyType.String) {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            label = EditorGUI.BeginProperty(position, label, property);
            position = EditorGUI.PrefixLabel(position, label);

            var btnRect = new Rect(position.xMax - 30, position.y, 30, position.height);
            var fieldRect = new Rect(position.x, position.y, position.width - 33, position.height);

            EditorGUI.BeginChangeCheck();
            var newValue = EditorGUI.TextField(fieldRect, property.stringValue);
            if (EditorGUI.EndChangeCheck()) {
                property.stringValue = newValue;
            }

            if (GUI.Button(btnRect, "...")) {
                var attr = attribute as FolderPathAttribute;
                var absoluteDefault = PathUtils.ToAbsoluteForDisplay(property.stringValue);
                string path = EditorUtility.OpenFolderPanel("选择文件夹",
                    string.IsNullOrEmpty(absoluteDefault) ? Application.dataPath : absoluteDefault, "");
                if (!string.IsNullOrEmpty(path)) {
                    property.stringValue = attr.AbsolutePath ? path : PathUtils.ToProjectRelative(path);
                    property.serializedObject.ApplyModifiedProperties();
                    EditorGUIUtility.ExitGUI();
                }
            }

            EditorGUI.EndProperty();
        }
    }

    [CustomPropertyDrawer(typeof(FilePathAttribute))]
    public class FilePathDrawer : PropertyDrawer {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) {
            if (property.propertyType != SerializedPropertyType.String) {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            label = EditorGUI.BeginProperty(position, label, property);
            position = EditorGUI.PrefixLabel(position, label);

            var btnRect = new Rect(position.xMax - 30, position.y, 30, position.height);
            var fieldRect = new Rect(position.x, position.y, position.width - 33, position.height);

            EditorGUI.BeginChangeCheck();
            var newValue = EditorGUI.TextField(fieldRect, property.stringValue);
            if (EditorGUI.EndChangeCheck()) {
                property.stringValue = newValue;
            }

            if (GUI.Button(btnRect, "...")) {
                var attr = attribute as FilePathAttribute;
                var absoluteDefault = PathUtils.ToAbsoluteForDisplay(property.stringValue);
                string path = EditorUtility.OpenFilePanel("选择文件",
                    string.IsNullOrEmpty(absoluteDefault)
                        ? Application.dataPath
                        : Path.GetDirectoryName(absoluteDefault), attr.Extensions);
                if (!string.IsNullOrEmpty(path)) {
                    property.stringValue = attr.AbsolutePath ? path : PathUtils.ToProjectRelative(path);
                    property.serializedObject.ApplyModifiedProperties();
                    EditorGUIUtility.ExitGUI();
                }
            }

            EditorGUI.EndProperty();
        }
    }
}
