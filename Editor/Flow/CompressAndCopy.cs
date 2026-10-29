using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using System.IO.Compression;

using Debug = UnityEngine.Debug;
using System.Threading;
using ScriptableFlow.EditorUtils;

namespace ScriptableFlow {
	using ScriptableFlow.EditorUtils;
	[CreateAssetMenu(fileName = "CompressAndCopy", menuName = "Scriptable Flow/Compress And Copy", order = 0)]
	public class CompressAndCopy : ScriptableFlowBase {
		[FolderPath]
		public string SourceDir;
		[FolderPath]
		public string DestDir;
		public bool AppendTimestamp = true;
		public bool Use7ZExe = false;
		
		[ShowIf("Use7ZExe")]
		[FilePath]
		public string ExePathFor7Z;

		[ContextMenu("Open Target Folder")]
		public void OnOpenTargetFolderClicked() {
			if (!string.IsNullOrEmpty(DestDir) && Directory.Exists(DestDir))
				Process.Start(DestDir);
			else
				Debug.LogError($"目标目录不存在：{DestDir}");
		}

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			var source = !input.Data.ContainsKey("BuildPath") || string.IsNullOrEmpty(input.Data["BuildPath"]) 
				? SourceDir 
				: input.Data["BuildPath"];
			if (!source.EndsWith("/") && !source.EndsWith("\\")) {
				source += "/";
			}
			var fileName = new DirectoryInfo(source).Name;
			if (AppendTimestamp) {
				fileName += DateTime.Now.ToString("_yyyy-MM-dd_hh-mm");
			}

			Debug.Log("Compressing...");
			var destZipPath = Path.Combine(
				DestDir,
				$"{fileName}.zip");

#if UNITY_2019
			string cmd = "";
			Process process;
			if (Use7ZExe) {
				var argsFor7z = $"a {destZipPath} {source}";
				process = Process.Start(ExePathFor7Z, argsFor7z);
				cmd = $"&'{ExePathFor7Z}' {argsFor7z}";
			} else {
				cmd = $"Compress-Archive -Path {source} -DestinationPath {destZipPath}";
				process = Process.Start("pwsh.exe", $"-NoExit -Command \"{cmd}\"");
			}
			Debug.Log($"cmd: {cmd}");
			process.WaitForExit();
			if (process.ExitCode != 0)
				return FlowResult.Fail(process.ExitCode.ToString());
#else
			ZipFile.CreateFromDirectory(source, destZipPath);
#endif
			input.Data["ZipPath"] = destZipPath;
			Debug.Log($"[{Name}] 打包完成：{destZipPath}");
			return input;
		}
	}
}
