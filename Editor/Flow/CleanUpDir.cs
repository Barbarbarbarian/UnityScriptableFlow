using System;
using System.IO;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEngine;
using UnityEngine.Serialization;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "CleanUpFolder", menuName = "Scriptable Flow/Clean Up Folder")]
	public class CleanUpDir : ScriptableFlowBase {
		// 曾名 Directory（与 System.IO.Directory 同名易冲突），改名后旧资产数据靠 FormerlySerializedAs 迁移
		[FormerlySerializedAs("Directory")]
		[FolderPath]
		public string TargetDir;

		public string Extension = "*";
		public bool Recursive = false;

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "按扩展名删除目录内文件（连 .meta 一起）";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"{Trunc(TargetDir, 40)} (ext={Extension}, recursive={Recursive})";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			try {
				DeleteFilesInDir(TargetDir, Extension, Recursive);
				return input;
			}
			catch (Exception e) {
				return FlowResult.Fail(e.ToString());
			}
		}

		public static void DeleteFilesInDir(string dir, string extension = "*", bool recursive = false) {
			var dirInfo = new DirectoryInfo(dir);
			if (!dirInfo.Exists)
				throw new DirectoryNotFoundException($"Directory not found: {dir}");

			string searchPattern = FileUtils.NormalizeExtension(extension);
			var searchOptions = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
			FileInfo[] filesToDelete = string.IsNullOrEmpty(extension) || extension == "*"
				? dirInfo.GetFiles("*", searchOptions)
				: dirInfo.GetFiles(searchPattern, searchOptions);

			foreach (var fileInfo in filesToDelete) {
				FileUtils.DeleteWithMeta(fileInfo.FullName);
			}
		}
	}
}
