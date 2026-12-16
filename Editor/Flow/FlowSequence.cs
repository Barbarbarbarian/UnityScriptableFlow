using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "FlowSequence", menuName = "Scriptable Flow/Process Sequence", order = 0)]
	public class FlowSequence : ScriptableFlowBase {
		[Space]
		public List<ScriptableFlowBase> Processes;

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "序列容器：按顺序执行子流程，某步失败后续自动跳过";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"{Processes?.Count ?? 0} 个子流程";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			if (Processes == null) return input;
			foreach (var process in Processes) {
				if (process == null) continue;
				ct.ThrowIfCancellationRequested();
				input = process.Execute(input);
			}

			return input;
		}
	}
}
