using System.Collections.Generic;
using UnityEngine;

using System.Threading;
using System;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "FlowSequence", menuName = "Scriptable Flow/Process Sequence", order = 0)]
	public class FlowSequence : ScriptableFlowBase {
		[Space]
		public List<ScriptableFlowBase> Processes;
		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			foreach (var process in Processes) {
				input = process.Execute(input);
			}

			return input;
		}
	}
}