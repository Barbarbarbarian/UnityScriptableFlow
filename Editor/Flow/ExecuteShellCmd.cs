using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEngine;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "ShellCommand", menuName = "Scriptable Flow/Shell Command", order = 0)]
	public class ExecuteShellCmd : ScriptableFlowBase {
		[FilePath]
		public string Command;
		public string Arguments;
		public bool ReceiveArgsFromUpstream = false;
		public bool DryRun = true;
		public bool PauseOnFinished = false;

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "执行 PowerShell 命令/脚本（优先 pwsh，默认 DryRun 只打印）；可把上游 Data 转 PowerShell hashtable 传参";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"cmd={Trunc(Command, 50)}, dryRun={DryRun}, fromUpstream={ReceiveArgsFromUpstream}";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			string cmd;
			string arguments;
			if (ReceiveArgsFromUpstream) {
				arguments = ConvertDictionaryToPsFormat(input.Data);
			}
			else {
				arguments = Arguments;
			}

			cmd = string.IsNullOrEmpty(arguments) ? $"{Command}" : $"{Command} {arguments}";

			Debug.Log($"Command: {cmd}");
			if (!DryRun) {
				// Headless（Runner 驱动）忽略 PauseOnFinished：-NoExit 会让 WaitForExit() 永不返回
				bool pauseOnFinish = PauseOnFinished && !ScriptableFlowRunner.Headless;
				string psArgs = pauseOnFinish ? $"-Noexit -Command \"{cmd}\"" : $"-Command \"{cmd}\"";
				var process = StartPowerShell(psArgs);
				process.WaitForExit();
				if (process.ExitCode != 0) {
					return FlowResult.Fail($"进程退出码：{process.ExitCode}");
				}
			}

			Debug.Log($"[{Name}] 命令执行完成");
			return input;
		}

		/// <summary>优先 pwsh（PowerShell 7），未安装时回退 powershell.exe（Windows 内置）。</summary>
		private static System.Diagnostics.Process StartPowerShell(string psArgs) {
			try {
				return System.Diagnostics.Process.Start("pwsh.exe", psArgs);
			}
			catch (System.ComponentModel.Win32Exception) {
				// pwsh 不在 PATH（ERROR_FILE_NOT_FOUND）等启动失败时回退
				return System.Diagnostics.Process.Start("powershell.exe", psArgs);
			}
		}

		private string ConvertDictionaryToPsFormat(Dictionary<string, string> args) {
			StringBuilder sb = new StringBuilder();
			sb.Append("@{");
			foreach (var kvp in args) {
				if (string.IsNullOrEmpty(kvp.Value)) { continue; }
				sb.Append($" {kvp.Key} = '{kvp.Value}' ;");
			}
			sb.Append("}");
			return sb.ToString();
		}
	}
}
