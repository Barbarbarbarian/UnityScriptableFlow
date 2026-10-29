using System;
using System.Collections.Generic;

using UnityEngine;
using System.Threading;
using ScriptableFlow.EditorUtils;

namespace ScriptableFlow {
	using ScriptableFlow.EditorUtils;
	[CreateAssetMenu(fileName = "CopyToBuildDir", menuName = "Scriptable Flow/Copy To Build Dir", order = 0)]
	public class CopyToBuild : ScriptableFlowBase {
		[FolderPath]
		public string SourceDir;
		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			if (!input.Data.ContainsKey("BuildPath")) {
				return FlowResult.Fail("No Build Path in Args");
				return input;
			}

			try {
				CopyFiles.CopyDirectory(SourceDir, input.Data["BuildPath"]);
			}
			
			catch (Exception e) {
				return FlowResult.Fail(e.ToString());
			}
			Debug.Log($"[{Name}] 已复制到构建目录");
			return input;
		}
	}
}