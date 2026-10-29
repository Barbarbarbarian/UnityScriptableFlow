using UnityEditor;
using UnityEngine;

namespace ScriptableFlow.EditorUtils {
    /// <summary>
    /// 仅当指定 bool 字段为 true 时才显示此属性。
    /// 用法：[ShowIf("fieldName")]
    /// </summary>
    public class ShowIfAttribute : PropertyAttribute {
        public string FieldName { get; }
        public ShowIfAttribute(string fieldName) => FieldName = fieldName;
    }

    [CustomPropertyDrawer(typeof(ShowIfAttribute))]
    public class ShowIfDrawer : PropertyDrawer {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) {
            if (!ShouldShow(property)) return 0;
            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) {
            if (ShouldShow(property)) {
                EditorGUI.PropertyField(position, property, label, true);
            }
        }

        private bool ShouldShow(SerializedProperty property) {
            var attr = attribute as ShowIfAttribute;
            if (attr == null || string.IsNullOrEmpty(attr.FieldName)) return true;

            var prop = property.serializedObject.FindProperty(attr.FieldName);
            return prop != null && prop.propertyType == SerializedPropertyType.Boolean && prop.boolValue;
        }
    }
}
