using UnityEditor;
using UnityEditor.Callbacks;

namespace ScriptableFlow.EditorUtils {
    /// <summary>
    /// 允许在 Project 面板中双击 DevProcessBase 子类资产直接执行。
    /// </summary>
    public static class ScriptableFlowAssetHandler {
        /// <summary>双击资产时回调。优先级 1（比默认的 Inspector 打开优先）。</summary>
        [OnOpenAsset(1)]
        public static bool OnOpenAsset(int instanceId, int line) {
            var obj = EditorUtility.InstanceIDToObject(instanceId) as ScriptableFlowBase;
            if (obj == null) return false;

            // 确认对话框，防止误触
            if (EditorUtility.DisplayDialog(
                "Run Flow",
                $"Run flow '{obj.Name}'?",
                "Run", "Cancel")) {
                obj.Execute();
            }
            return true; // 已处理，Unity 不再打开 Inspector
        }
    }
}
