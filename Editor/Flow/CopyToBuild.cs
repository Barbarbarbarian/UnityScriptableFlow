using System;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEngine;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "CopyToBuildDir", menuName = "Scriptable Flow/Copy To Build Dir", order = 0)]
	public class CopyToBuild : ScriptableFlowBase {
		[FolderPath]
		public string SourceDir;

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "把 SourceDir 复制进上游构建出来的目录（依赖上游 BuildPath）";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"{Trunc(SourceDir, 40)} -> <上游 BuildPath>";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			if (!input.Data.TryGetValue(FlowResultKeys.BuildPath, out var buildPath) || string.IsNullOrEmpty(buildPath)) {
				return FlowResult.Fail("No Build Path in Args");
			}

			try {
				CopyFiles.CopyDirectory(SourceDir, buildPath);
			}
			catch (Exception e) {
				return FlowResult.Fail(e.ToString());
			}
			Debug.Log($"[{Name}] 已复制到构建目录");
			return input;
		}
	}
}
