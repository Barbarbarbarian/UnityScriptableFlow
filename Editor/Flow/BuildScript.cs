using System;
using System.IO;
using System.Text;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ScriptableFlow {
	[CreateAssetMenu(fileName = "BuildScript", menuName = "Scriptable Flow/Custom Build Script", order = 0)]
	public class BuildScript : ScriptableFlowBase {
		[FolderPath] public string BuildResultPath;

		[ContextMenu("Open Build Folder")]
		public void OnOpenFolderClicked() {
			OpenBuildFolder();
		}

		public string[] Scenes;

		public bool IsDevelopmentBuild = true;
		public bool WaitForDebugger = false;
		public BuildTarget TargetPlatform = BuildTarget.StandaloneWindows64;
		public string AdditionalInfo = "";
		[SerializeField] private string _overrideProductName;

		public int BuildNum = 0;
		public bool AppendBuildNumber = true;

		/// <summary>BuildInfo.txt 的内容，用 JsonUtility 序列化以避免外部 JSON 库依赖。</summary>
		[Serializable]
		private class BuildInfo {
			public string Info;
			public int BuildNumber;
			public string BuildDate;
		}

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "调用 BuildPipeline 打包；产物目录自动命名，BuildNum 自增，写 BuildInfo.txt，BuildPath 传给下游";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"platform={TargetPlatform}, scenes={Scenes?.Length ?? 0} 个, devBuild={IsDevelopmentBuild}, out={Trunc(BuildResultPath, 60)}";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress,
			CancellationToken ct) {
			Debug.Log("Building In Process...");
			BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions();
			buildPlayerOptions.scenes = Scenes;
			buildPlayerOptions.target = TargetPlatform;
			buildPlayerOptions.options = BuildOptions.None;

			if (IsDevelopmentBuild) {
				buildPlayerOptions.options |= BuildOptions.Development;
				buildPlayerOptions.options |= BuildOptions.AllowDebugging;
			}

			if (WaitForDebugger) {
				// 等待调试器附加：player 启动后挂起等待连接（需配合 Development/AllowDebugging）
				buildPlayerOptions.options |= BuildOptions.Development;
				buildPlayerOptions.options |= BuildOptions.AllowDebugging;
				buildPlayerOptions.options |= BuildOptions.WaitForPlayerConnection;
			}

			string buildType = IsDevelopmentBuild ? "Debug" : "Release";
			string additionalInfo = string.IsNullOrEmpty(AdditionalInfo) ? "" : $"_{AdditionalInfo}";
			string originalProductName = PlayerSettings.productName;
			string effectiveProductName = originalProductName;
			string folderName = null;
			string finalBuildPath = null;
			BuildReport report = null;
			try {
				if (!string.IsNullOrEmpty(_overrideProductName)) {
					PlayerSettings.productName = _overrideProductName;
				}
				effectiveProductName = PlayerSettings.productName;

				string executableName;
				if (TargetPlatform == BuildTarget.StandaloneWindows64 || TargetPlatform == BuildTarget.StandaloneWindows) {
					executableName = $"{effectiveProductName}.exe";
				}
				else if (TargetPlatform is BuildTarget.Android) {
					executableName = $"{effectiveProductName}.apk";
				}
				else {
					executableName = effectiveProductName;
				}

				folderName = AppendBuildNumber
					? $"{effectiveProductName}{additionalInfo}_{buildType}_{TargetPlatform.ToString()}_Build{BuildNum}"
					: $"{effectiveProductName}{additionalInfo}_{buildType}_{TargetPlatform.ToString()}";
				finalBuildPath = Path.Combine(
					BuildResultPath,
					folderName,
					executableName
				);
				buildPlayerOptions.locationPathName = finalBuildPath;

				report = BuildPipeline.BuildPlayer(buildPlayerOptions);
			}
			finally {
				// 成功、失败、异常一律恢复，避免 _overrideProductName 泄漏进 PlayerSettings
				PlayerSettings.productName = originalProductName;
			}

			BuildSummary summary = report.summary;

			// Cancelled / Unknown 与 Failed 同样视为失败：否则下游拿不到 BuildPath 才报错
			if (summary.result != BuildResult.Succeeded) {
				Debug.LogError($"Build failed: {summary.result}");
				return FlowResult.Fail($"Build failed: {summary.result}");
			}

			var buildPath = Path.GetDirectoryName(finalBuildPath);
			input.Data[FlowResultKeys.BuildPath] = buildPath;
			input.Data[FlowResultKeys.DoNotShipDir] = Path.Combine(buildPath,
				$"{effectiveProductName}_BurstDebugInformation_DoNotShip");
			input.Data[FlowResultKeys.BuildType] = buildType;
			input.Data[FlowResultKeys.Platform] = TargetPlatform.ToString();
			input.Data[FlowResultKeys.AdditionalInfo] = AdditionalInfo;
			input.Data[FlowResultKeys.BuildNum] = BuildNum.ToString();

			var reportFilePath = Path.Combine(
					BuildResultPath,
					folderName,
					"BuildInfo.txt"
				);

			var reportContent = JsonUtility.ToJson(new BuildInfo {
				Info = additionalInfo,
				BuildNumber = BuildNum,
				BuildDate = DateTime.Now.ToString("yyyy-MM-dd_HH-mm")
			});
			Directory.CreateDirectory(Path.GetDirectoryName(reportFilePath));
			File.WriteAllText(reportFilePath, reportContent);
			BuildNum++;
			Debug.Log("Build succeeded: " + summary.totalSize + " bytes");

			StringBuilder resReport = new StringBuilder(1024);
			foreach (var info in input.Data) {
				resReport.AppendLine($"{info.Key} : {info.Value}");
			}

			Debug.Log(resReport.ToString());

			EditorUtility.SetDirty(this);
			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
			return input;
		}

		private void OpenBuildFolder() {
			if (Directory.Exists(BuildResultPath)) {
				System.Diagnostics.Process.Start(BuildResultPath);
			}
			else {
				Debug.LogError(string.Format("{0} Directory does not exist!", BuildResultPath));
			}
		}
	}
}
