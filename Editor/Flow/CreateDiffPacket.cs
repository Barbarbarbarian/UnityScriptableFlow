using System.Collections.Generic;

using UnityEditor;
using UnityEngine;
using System.Threading;
using System;
using ScriptableFlow.EditorUtils;

namespace ScriptableFlow {
	using ScriptableFlow.EditorUtils;
	[CreateAssetMenu(fileName = "CreateDiffPackage", menuName = "Scriptable Flow/Create Diff Package", order = 0)]
	public class CreateDiffPacket : ScriptableFlowBase {
		[EditorUtils.FilePath]
		public string ScriptPath;
		
		[FolderPath]
		public string OldDir;
		
		[FolderPath]
		public string NewDir;
		
		[FilePath]
		public string OutputZipPath;
		
		public bool ReceiveArgsFromUpstream = true;

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			if (ReceiveArgsFromUpstream) {
				NewDir = input.Data["BuildPath"];
			}
			
			if (string.IsNullOrEmpty(OldDir)) {
				OldDir = NewDir;
				Debug.Log($"没有旧包，不执行打差分包操作。");
				return input;
			}
			var cmd = $"{ScriptPath} -OldPath {OldDir} -NewPath {NewDir} -OutputZipPath {OutputZipPath}";
			var psArgs = $"-Command \"{cmd}\"";
			var process = System.Diagnostics.Process.Start("powershell.exe",psArgs);
			process.WaitForExit();
			if (process.ExitCode != 0) {
				return FlowResult.Fail(process.ExitCode.ToString());
			} else {
				OldDir = NewDir;
				EditorUtility.SetDirty(this);
				AssetDatabase.SaveAssets();
				AssetDatabase.Refresh();
			}
			Debug.Log($"[{Name}] 差分包已创建");
			return input;
		}
	}
}