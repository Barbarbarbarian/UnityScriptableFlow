using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using UnityEngine;
using UnityEditor;
using System.Threading;
using ScriptableFlow.EditorUtils;

namespace ScriptableFlow {
	/// <summary>
	/// 删除 Unity 打包后产生的调试符号文件夹工具
	/// </summary>
	[CreateAssetMenu(fileName = "DeleteDebugSymbols", menuName = "Scriptable Flow/Delete Debug Symbols", order = 1)]
	public class DeleteDebugSymbols : ScriptableFlowBase {
		/// <summary>
		/// 调试符号文件夹匹配规则
		/// </summary>
		public List<DirectoryPattern> DebugSymbolPatterns = new List<DirectoryPattern> {
			new DirectoryPattern {
				Pattern = "*_BackUpThisFolder_ButDontShipItWithYourGame",
				Description = "Unity IL2CPP 调试符号备份文件夹"
			},
			new DirectoryPattern {
				Pattern = "*_Data/il2cpp_data",
				Description = "IL2CPP 调试数据文件夹"
			},
			new DirectoryPattern {
				Pattern = "Symbols",
				Description = "符号文件夹"
			}
		};

		/// <summary>
		/// 是否启用详细日志输出
		/// </summary>
		public bool VerboseLogging = true;

		/// <summary>
		/// 是否在删除前进行确认
		/// </summary>
		public bool RequireConfirmation = true;

			protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
				if (!input.Data.ContainsKey("BuildPath")) {
					return FlowResult.Fail("构建路径参数 'BuildPath' 未找到");
				}

				string buildPath = input.Data["BuildPath"];
				if (!Directory.Exists(buildPath)) {
					return FlowResult.Fail($"构建路径不存在: {buildPath}");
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

							// 可选的确认步骤（在实际构建流程中通常不需要）
							if (RequireConfirmation && !EditorUtility.DisplayDialog(
								"确认删除",
								$"确定要删除调试符号文件夹吗？\n\n路径: {dir}\n描述: {pattern.Description}",
								"确定",
								"取消")) {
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
				input.Data["deletedCount"] = deletedCount.ToString();

				if (deletedDirectories.Count > 0) {
					input.Data["deletedDirectories"] = string.Join(";", deletedDirectories);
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
				return CreateFailureResult($"清理调试符号时发生异常: {ex.Message}");
			}
		}

		/// <summary>
		/// 查找匹配指定模式的目录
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

				// 递归搜索所有目录
				var allDirectories = Directory.GetDirectories(rootPath, "*", SearchOption.AllDirectories);

				foreach (var dir in allDirectories) {
					string dirName = Path.GetFileName(dir);
					if (regex.IsMatch(dirName)) {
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
		/// 创建失败结果
		/// </summary>
		private FlowResult CreateFailureResult(string errorMessage) {
			return FlowResult.Fail(errorMessage);
		}

		/// <summary>
		/// 目录匹配模式配置
		/// </summary>
		[System.Serializable]
		public class DirectoryPattern {
			/// <summary>
			/// 目录名匹配模式（支持通配符 * 和 ?）
			/// </summary>
			[Tooltip("目录名匹配模式，支持通配符 * 和 ?")]
			public string Pattern;

			/// <summary>
			/// 模式描述
			/// </summary>
			[Tooltip("此模式的用途描述")]
			public string Description;
		}

		/// <summary>
		/// 添加新的调试符号模式
		/// </summary>
		[ContextMenu("添加常见调试符号模式")]
		private void AddCommonPatterns() {
			var commonPatterns = new[] {
				new DirectoryPattern {
					Pattern = "*_BackUpThisFolder_ButDontShipItWithYourGame",
					Description = "Unity IL2CPP 调试符号备份文件夹"
				},
				new DirectoryPattern {
					Pattern = "*_Data/il2cpp_data/Metadata",
					Description = "IL2CPP 元数据文件夹"
				},
				new DirectoryPattern {
					Pattern = "*_Data/Resources",
					Description = "Unity 资源文件夹（调试版本）"
				},
				new DirectoryPattern {
					Pattern = "Logs",
					Description = "日志文件夹"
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
		[ContextMenu("清空所有模式")]
		private void ClearPatterns() {
			DebugSymbolPatterns.Clear();
			Debug.Log("已清空所有调试符号模式");
		}
	}
}