using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using ScriptableFlow.EditorUtils;
using UnityEditor;
using UnityEngine;

namespace ScriptableFlow {
	/// <summary>
	/// Removes Unity-generated debug symbol folders from a build output.
	/// </summary>
	[CreateAssetMenu(fileName = "DeleteDebugSymbols", menuName = "Scriptable Flow/Delete Debug Symbols", order = 1)]
	public class DeleteDebugSymbols : ScriptableFlowBase {
		/// <summary>
		/// Matching rules for debug symbol folders. Patterns without / match folder names at any depth;
		/// patterns containing / match against the relative path under the build directory (gitignore-like).
		/// ⚠ Do NOT add il2cpp_data-style patterns: global-metadata.dat inside is required at runtime - deleting it breaks the player at startup.
		/// </summary>
		public List<DirectoryPattern> DebugSymbolPatterns = new List<DirectoryPattern> {
			new DirectoryPattern {
				Pattern = "*_BackUpThisFolder_ButDontShipItWithYourGame",
				Description = "Unity IL2CPP debug symbols backup folder"
			},
			new DirectoryPattern {
				Pattern = "*_BurstDebugInformation_DoNotShip",
				Description = "Burst debug symbols folder"
			},
			new DirectoryPattern {
				Pattern = "Symbols",
				Description = "Symbols folder (IL2CPP GameAssembly PDBs)"
			}
		};

		/// <summary>Verbose logging.</summary>
		public bool VerboseLogging = true;

		/// <summary>
		/// Confirm per folder before deleting. Off by default: modal dialogs stall unattended pipelines.
		/// </summary>
		public bool RequireConfirmation = false;

				/// <summary>类型级说明（Agent 经 Describe/ListFlows 读取）。</summary>
		public override string TypeHint => "Deletes debug symbol folders by gitignore-like patterns (IL2CPP backup, Burst, Symbols); never touches runtime-required files";

		/// <summary>本资产的实际配置值摘要。</summary>
		public override string ConfigSummary() => $"{DebugSymbolPatterns.Count} patterns (confirm={RequireConfirmation}, verbose={VerboseLogging})";

		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			if (!input.Data.TryGetValue(FlowResultKeys.BuildPath, out string buildPath) || string.IsNullOrEmpty(buildPath)) {
				return FlowResult.Fail("required upstream argument 'BuildPath' not found");
			}

			if (!Directory.Exists(buildPath)) {
				return FlowResult.Fail($"build path does not exist: {buildPath}");
			}

			try {
				int deletedCount = 0;
				List<string> deletedDirectories = new List<string>();

				// 扫描并删除匹配的调试符号文件夹
				foreach (var pattern in DebugSymbolPatterns) {
					if (VerboseLogging) {
						Debug.Log($"正在扫描匹配模式: {pattern.Pattern} ({pattern.Description})");
					}

					var matchingDirs = FindMatchingDirectories(buildPath, pattern.Pattern);

					foreach (var dir in matchingDirs) {
						try {
							if (VerboseLogging) {
								Debug.Log($"发现调试符号文件夹: {dir}");
							}

							// 可选的确认步骤（无人值守流水线中应保持关闭；Runner Headless 驱动时强制跳过）
							if (!ScriptableFlowRunner.Headless && RequireConfirmation && !EditorUtility.DisplayDialog(
								"Confirm Deletion",
								$"Delete debug symbol folder?\n\nPath: {dir}\nDescription: {pattern.Description}",
								"OK",
								"Cancel")) {
								continue;
							}

							Directory.Delete(dir, true);
							deletedDirectories.Add(dir);
							deletedCount++;

							if (VerboseLogging) {
								Debug.Log($"已删除调试符号文件夹: {dir}");
							}
						}
						catch (Exception ex) {
							Debug.LogError($"删除文件夹失败: {dir}\n错误: {ex.Message}");
						}
					}
				}

				// 返回执行结果
				input.Data[FlowResultKeys.DeletedCount] = deletedCount.ToString();

				if (deletedDirectories.Count > 0) {
					input.Data[FlowResultKeys.DeletedDirectories] = string.Join(";", deletedDirectories);
					Debug.Log($"调试符号清理完成。共删除 {deletedCount} 个文件夹:");
					foreach (var dir in deletedDirectories) {
						Debug.Log($"  - {dir}");
					}
				} else {
					Debug.Log($"未发现匹配的调试符号文件夹，无需清理。");
				}

				return input;
			}
			catch (Exception ex) {
				return FlowResult.Fail($"exception while cleaning debug symbols: {ex.Message}");
			}
		}

		/// <summary>
		/// 查找匹配指定模式的目录。
		/// 模式不含 / 时匹配任意层级的目录名；含 / 时对 rootPath 下的相对路径整体匹配。
		/// </summary>
		/// <param name="rootPath">根路径</param>
		/// <param name="pattern">匹配模式（支持通配符）</param>
		/// <returns>匹配的目录路径列表</returns>
		private List<string> FindMatchingDirectories(string rootPath, string pattern) {
			var matchingDirs = new List<string>();

			try {
				// 将通配符模式转换为正则表达式
				string regexPattern = "^" + System.Text.RegularExpressions.Regex.Escape(pattern)
					.Replace(@"\*", ".*")
					.Replace(@"\?", ".") + "$";

				var regex = new System.Text.RegularExpressions.Regex(regexPattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);

				// 无分隔符的模式按目录名匹配；含分隔符的按相对路径匹配
				bool nameOnly = pattern.IndexOf('/') < 0 && pattern.IndexOf('\\') < 0;

				// 递归搜索所有目录
				var allDirectories = Directory.GetDirectories(rootPath, "*", SearchOption.AllDirectories);
				string root = rootPath.TrimEnd('\\', '/');

				foreach (var dir in allDirectories) {
					// 统一成 / 分隔的相对路径，与用户配置的模式风格一致
					string relative = dir.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
					string candidate = nameOnly ? Path.GetFileName(relative) : relative;
					if (regex.IsMatch(candidate)) {
						matchingDirs.Add(dir);
					}
				}
			}
			catch (Exception ex) {
				Debug.LogError($"搜索目录时发生错误: {ex.Message}");
			}

			return matchingDirs;
		}

		/// <summary>
		/// 目录匹配模式配置
		/// </summary>
		[System.Serializable]
		public class DirectoryPattern {
			/// <summary>
			/// 目录名或相对路径匹配模式（支持通配符 * 和 ?）
			/// </summary>
			[Tooltip("Folder name or relative path pattern (supports * and ?). Patterns containing / match against the relative path under the build directory.")]
			public string Pattern;

			/// <summary>
			/// 模式描述
			/// </summary>
			[Tooltip("What this pattern is for")]
			public string Description;
		}

		/// <summary>
		/// 添加新的调试符号模式
		/// </summary>
		[ContextMenu("Add Common Debug Symbol Patterns")]
		private void AddCommonPatterns() {
			var commonPatterns = new[] {
				new DirectoryPattern {
					Pattern = "*_BackUpThisFolder_ButDontShipItWithYourGame",
					Description = "Unity IL2CPP debug symbols backup folder"
				},
				new DirectoryPattern {
					Pattern = "*_BurstDebugInformation_DoNotShip",
					Description = "Burst debug symbols folder"
				},
				new DirectoryPattern {
					Pattern = "Logs",
					Description = "Logs folder"
				}
			};

			foreach (var pattern in commonPatterns) {
				if (!DebugSymbolPatterns.Any(p => p.Pattern == pattern.Pattern)) {
					DebugSymbolPatterns.Add(pattern);
				}
			}

			Debug.Log($"已添加常见调试符号模式，当前共有 {DebugSymbolPatterns.Count} 个模式");
		}

		/// <summary>
		/// 清空所有模式
		/// </summary>
		[ContextMenu("Clear All Patterns")]
		private void ClearPatterns() {
			DebugSymbolPatterns.Clear();
			Debug.Log("已清空所有模式");
		}
	}
}
