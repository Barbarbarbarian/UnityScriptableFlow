using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEngine;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "CompressAndCopy", menuName = "Scriptable Flow/Compress And Copy")]
	public class CompressAndCopy : ScriptableFlowBase {
		[FolderPath]
		public string SourceDir;
		[FolderPath]
		public string DestDir;
		public bool AppendTimestamp = true;

		[ContextMenu("Open Target Folder")]
		public void OnOpenTargetFolderClicked() {
			if (!string.IsNullOrEmpty(DestDir) && Directory.Exists(DestDir))
				System.Diagnostics.Process.Start(DestDir);
			else
				Debug.LogError($"目标目录不存在：{DestDir}");
		}

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "把构建目录压缩成 zip（可带 24h 制时间戳），ZipPath 传给下游";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"{Trunc(SourceDir, 40)} -> {Trunc(DestDir, 40)} (timestamp={AppendTimestamp})";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			var source = !input.Data.TryGetValue(FlowResultKeys.BuildPath, out var buildPath) || string.IsNullOrEmpty(buildPath)
				? SourceDir
				: buildPath;
			if (!source.EndsWith("/") && !source.EndsWith("\\")) {
				source += "/";
			}
			var fileName = new DirectoryInfo(source).Name;
			if (AppendTimestamp) {
				// HH 为 24 小时制：hh 会在同日 AM/PM 各构建一次时产生重名 zip，导致压缩失败
				fileName += DateTime.Now.ToString("_yyyy-MM-dd_HH-mm");
			}

			Debug.Log("Compressing...");
			var destZipPath = Path.Combine(
				DestDir,
				$"{fileName}.zip");

			ZipFile.CreateFromDirectory(source, destZipPath);
			input.Data[FlowResultKeys.ZipPath] = destZipPath;
			Debug.Log($"[{Name}] 打包完成：{destZipPath}");
			return input;
		}
	}
}
