using System;
using System.IO;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEditor;
using UnityEngine;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "CopyFiles", menuName = "Scriptable Flow/Copy Files From Folder", order = 0)]
	public class CopyFiles : ScriptableFlowBase {
		[FolderPath]
		public string SourceDir;

		[FolderPath]
		public string DestDir = "Assets/StreamingAssets";

		public string Extension = "*";
		public bool ForceOverwrite = true;
		public bool Recursive = true;
		public bool CleanUpBeforeCopy = false;

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "目录复制，典型用于拷配置进 Assets/StreamingAssets；支持扩展名过滤、递归、复制前清理、.meta 同步";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"{Trunc(SourceDir, 40)} -> {Trunc(DestDir, 40)} (ext={Extension}, recursive={Recursive}, cleanFirst={CleanUpBeforeCopy})";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			if (Directory.Exists(SourceDir)) {
				try {
					if (CleanUpBeforeCopy) {
						CleanUpDir.DeleteFilesInDir(DestDir, Extension, Recursive);
					}
					CopyDirectory(SourceDir, DestDir, Recursive, Extension, ForceOverwrite);
				}
				catch (Exception e) {
					return FlowResult.Fail(e.ToString());
				}
			} else {
				return FlowResult.Fail("Source Dir Not Found!");
			}

			// 目标在 Unity 管理目录（Assets/Packages）下时刷新资产数据库，单步执行后无需手动触发
			if (FileUtils.IsUnityManagedPath(DestDir)) {
				AssetDatabase.Refresh();
			}

			return input;
		}

		public static void CopyDirectory(string sourceDir, string destinationDir, bool recursive = true, string extension = "*", bool forceOverwrite = true) {
			var dir = new DirectoryInfo(sourceDir);
			if (!dir.Exists)
				throw new DirectoryNotFoundException($"Source directory not found: {dir.FullName}");

			DirectoryInfo[] dirs = dir.GetDirectories();
			Directory.CreateDirectory(destinationDir);

			string searchPattern = FileUtils.NormalizeExtension(extension);
			FileInfo[] filesToCopy = string.IsNullOrEmpty(extension) || extension == "*"
				? dir.GetFiles()
				: dir.GetFiles(searchPattern);

			foreach (FileInfo file in filesToCopy) {
				string targetFilePath = Path.Combine(destinationDir, file.Name);
				FileUtils.CopyWithMeta(file.FullName, targetFilePath, forceOverwrite);
			}

			if (recursive) {
				foreach (DirectoryInfo subDir in dirs) {
					string newDestinationDir = Path.Combine(destinationDir, subDir.Name);
					CopyDirectory(subDir.FullName, newDestinationDir, true, extension, forceOverwrite);
				}
			}
		}
	}
}
