using System;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEditor;
using UnityEngine;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "CreateDiffPackage", menuName = "Scriptable Flow/Create Diff Package")]
	public class CreateDiffPacket : ScriptableFlowBase {
		[EditorUtils.FilePath]
		public string ScriptPath;

		[FolderPath]
		public string OldDir;

		[FolderPath]
		public string NewDir;

		[EditorUtils.FilePath]
		public string OutputZipPath;

		public bool ReceiveArgsFromUpstream = true;

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "调用外部 PowerShell 差分脚本打差分包；基线自动滚动为最近一次构建";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"script={Trunc(ScriptPath, 40)}, out={Trunc(OutputZipPath, 40)}, fromUpstream={ReceiveArgsFromUpstream}";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			if (ReceiveArgsFromUpstream) {
				if (!input.Data.TryGetValue(FlowResultKeys.BuildPath, out var buildPath) || string.IsNullOrEmpty(buildPath)) {
					return FlowResult.Fail("上游未提供 'BuildPath'，本步骤需要先执行 BuildScript");
				}
				NewDir = buildPath;
			}

			if (string.IsNullOrEmpty(NewDir)) {
				return FlowResult.Fail("NewDir 为空：请设置 NewDir 或启用 ReceiveArgsFromUpstream");
			}

			if (string.IsNullOrEmpty(OldDir)) {
				// 没有基线：本次构建作为下次差分的基准，必须持久化，否则 OldDir 永远为空、差分永不激活
				OldDir = NewDir;
				Debug.Log("没有旧包，不执行打差分包操作，本次构建已记录为差分基线。");
				SaveBaseline();
				return input;
			}

			var cmd = $"{Quote(ScriptPath)} -OldPath {Quote(OldDir)} -NewPath {Quote(NewDir)} -OutputZipPath {Quote(OutputZipPath)}";
			var psArgs = $"-Command \"{cmd}\"";
			var process = System.Diagnostics.Process.Start("powershell.exe", psArgs);
			process.WaitForExit();
			if (process.ExitCode != 0) {
				return FlowResult.Fail($"差分脚本退出码：{process.ExitCode}");
			}

			OldDir = NewDir;
			SaveBaseline();
			Debug.Log($"[{Name}] 差分包已创建");
			return input;
		}

		private void SaveBaseline() {
			EditorUtility.SetDirty(this);
			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
		}

		/// <summary>路径加引号防止含空格时被 shell 拆参；NTFS 文件名不含双引号，无需转义。</summary>
		private static string Quote(string path) => $"\"{path}\"";
	}
}
