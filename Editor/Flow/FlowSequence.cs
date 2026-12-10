using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "FlowSequence", menuName = "Scriptable Flow/Process Sequence", order = 0)]
	public class FlowSequence : ScriptableFlowBase {
		[Space]
		public List<ScriptableFlowBase> Processes;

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
