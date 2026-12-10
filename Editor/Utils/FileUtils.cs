using System.IO;
using UnityEngine;

namespace ScriptableFlow.EditorUtils {
    /// <summary>
    /// 文件操作工具类：扩展名标准化 + .meta 同步。
    /// </summary>
    public static class FileUtils {
        /// <summary>
        /// 将用户输入的扩展名规范化为 GetFiles 可用的格式。
        /// 支持 "*.txt", ".txt", "txt", "*" 四种写法，统一输出 "*.txt" 或 "*"。
        /// </summary>
        public static string NormalizeExtension(string ext) {
            if (string.IsNullOrEmpty(ext) || ext == "*")
                return "*";

            ext = ext.Trim();
            if (ext.StartsWith("*."))
                return ext;                     // "*.txt" → 保持
            if (ext.StartsWith("."))
                return $"*{ext}";               // ".txt" → "*.txt"
            return $"*.{ext}";                  // "txt" → "*.txt"
        }

        /// <summary>
        /// 判断目标路径是否在 Unity Assets/ 或 Packages/ 目录下。
        /// 若是，文件操作需同步处理 .meta。
        /// </summary>
        public static bool IsUnityManagedPath(string path) {
            if (string.IsNullOrEmpty(path)) return false;
            // 相对路径按项目根解析而不是进程 CWD，编辑器从其他工作目录启动时结果才稳定
            string absolute = Path.IsPathRooted(path)
                ? path
                : Path.Combine(PathUtils.ProjectRoot, path);
            var full = Path.GetFullPath(absolute);
            var assets = Path.GetFullPath(Application.dataPath);          // .../Assets
            var packages = Path.GetFullPath(Path.Combine(                 // .../Packages
                Application.dataPath.Substring(0, Application.dataPath.Length - "/Assets".Length), "Packages"));
            return full.StartsWith(assets) || full.StartsWith(packages);
        }

        /// <summary>
        /// 复制文件，若目标在 Unity 管理目录下则同步复制 .meta。
        /// </summary>
        public static void CopyWithMeta(string sourceFile, string destFile, bool overwrite) {
            File.Copy(sourceFile, destFile, overwrite);
            // 同步 .meta
            var sourceMeta = sourceFile + ".meta";
            var destMeta = destFile + ".meta";
            if (IsUnityManagedPath(destFile) && File.Exists(sourceMeta)) {
                File.Copy(sourceMeta, destMeta, overwrite);
            }
        }

        /// <summary>
        /// 删除文件，若文件在 Unity 管理目录下则同步删除 .meta。
        /// </summary>
        public static void DeleteWithMeta(string filePath) {
            File.Delete(filePath);
            if (IsUnityManagedPath(filePath)) {
                var metaFile = filePath + ".meta";
                if (File.Exists(metaFile))
                    File.Delete(metaFile);
            }
        }
    }
}
