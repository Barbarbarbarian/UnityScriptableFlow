using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;
using System.Threading;
using ScriptableFlow.EditorUtils;

namespace ScriptableFlow {
	using ScriptableFlow.EditorUtils;

	[CreateAssetMenu(fileName = "BuildScript", menuName = "Scriptable Flow/Custom Build Script", order = 0)]
	public class BuildScript : ScriptableFlowBase {
		[FolderPath] public string BuildResultPath;

		[ContextMenu("Open Build Folder")]
		public void OnOpenFolderClicked() {
			OpenBuildFolder();
		}

		[FilePath] public string[] Scenes;

		public bool IsDevelopmentBuild = true;
		public bool WaitForDebugger = false;
		public BuildTarget TargetPlatform = BuildTarget.StandaloneWindows64;
		public string AdditionalInfo = "";
		[SerializeField] private string _overrideProductName;

		public int BuildNum = 0;
		public bool AppendBuildNumber = true;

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
				buildPlayerOptions.options |= BuildOptions.ConnectToHost;
			}

			string buildType = IsDevelopmentBuild ? "Debug" : "Release";
			string additionalInfo = string.IsNullOrEmpty(AdditionalInfo) ? "" : $"_{AdditionalInfo}";
			string originalProductName = PlayerSettings.productName;
			if (!string.IsNullOrEmpty(_overrideProductName)) {
				PlayerSettings.productName = _overrideProductName;
			}

			string executableName;
			if (TargetPlatform == BuildTarget.StandaloneWindows64 || TargetPlatform == BuildTarget.StandaloneWindows) {
				executableName = $"{PlayerSettings.productName}.exe";
			}
			else if (TargetPlatform is BuildTarget.Android) {
				executableName = $"{PlayerSettings.productName}.apk";
			}
			else {
				executableName = PlayerSettings.productName;
			}

			var folderName = AppendBuildNumber
				? $"{PlayerSettings.productName}{additionalInfo}_{buildType}_{TargetPlatform.ToString()}_Build{BuildNum}"
				: $"{PlayerSettings.productName}{additionalInfo}_{buildType}_{TargetPlatform.ToString()}";
			var finalBuildPath = Path.Combine(
				BuildResultPath,
				folderName,
				executableName
			);
			buildPlayerOptions.locationPathName = finalBuildPath;

			BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
			BuildSummary summary = report.summary;

			if (summary.result == BuildResult.Succeeded) {
				var buildPath = Path.GetDirectoryName(finalBuildPath);
				input.Data["BuildPath"] = buildPath;
				input.Data["DoNotShipDir"] = Path.Combine(buildPath,
					$"{PlayerSettings.productName}_BurstDebugInformation_DoNotShip");
				input.Data["Type"] = IsDevelopmentBuild ? "Debug" : "Release";
				input.Data["Platform"] = TargetPlatform.ToString();
				input.Data["AdditionalInfo"] = AdditionalInfo;
				input.Data["BuildNum"] = BuildNum.ToString();

				var reportFilePath = Path.Combine(
						BuildResultPath,
						folderName,
						"BuildInfo.txt"
					);

				var reportContent = JsonConvert.SerializeObject(new {
						Info = additionalInfo,
						BuildNumber = BuildNum,
						BuildDate = DateTime.Now.ToString("yyyy-MM-dd_hh-mm")
					});
					System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(reportFilePath));
					File.WriteAllText(reportFilePath, reportContent);
				BuildNum++;
				Debug.Log("Build succeeded: " + summary.totalSize + " bytes");
			}

			if (summary.result == BuildResult.Failed) {
				Debug.Log("Build failed");
				return FlowResult.Fail("Build failed");
			}

			// Restore Previous:
			PlayerSettings.productName = originalProductName;

			StringBuilder resReport = new StringBuilder(1024);
			foreach (var info in input.Data) {
				resReport.Append($"{info.Key} : {info.Value}");
			}

			Debug.Log(resReport.ToString());

			EditorUtility.SetDirty(this);
			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
			return input;
		}

		private void OpenBuildFolder() {
			if (Directory.Exists(BuildResultPath)) {
				// ProcessStartInfo startInfo = new ProcessStartInfo
				// {
				// 	Arguments = BuildResultPath,
				// 	FileName = "explorer.exe"
				// };

				Process.Start(BuildResultPath);
			}
			else {
				Debug.LogError(string.Format("{0} Directory does not exist!", BuildResultPath));
			}
		}
	}
}