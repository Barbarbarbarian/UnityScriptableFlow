using System.Collections.Generic;
using System.Text;

using UnityEngine;
using System.Threading;
using System;
using ScriptableFlow.EditorUtils;

namespace ScriptableFlow {
	using ScriptableFlow.EditorUtils;
	[CreateAssetMenu(fileName = "ShellCommand", menuName = "Scriptable Flow/Shell Command", order = 0)]
	public class ExecuteShellCmd : ScriptableFlowBase {
		[FilePath]
		public string Command;
		public string Arguments;
		public bool ReceiveArgsFromUpstream = false;
		public bool DryRun = true;
		public bool PauseOnFinished = false;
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
					string psArgs = PauseOnFinished ? $"-Noexit -Command \"{cmd}\"" : $"-Command \"{cmd}\"";
					var process = System.Diagnostics.Process.Start("pwsh.exe",psArgs);
					process.WaitForExit();
					if (process.ExitCode != 0) {
						return FlowResult.Fail($"进程退出码：{process.ExitCode}");
					}
			}

			Debug.Log($"[{Name}] 命令执行完成");
			return input;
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