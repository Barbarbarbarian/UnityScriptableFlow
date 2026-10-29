using System;
using System.IO;
using UnityEngine;
using System.Threading;
using ScriptableFlow.EditorUtils;

namespace ScriptableFlow {
	using ScriptableFlow.EditorUtils;
	[CreateAssetMenu(fileName = "CleanUpFolder", menuName = "Scriptable Flow/Clean Up Folder")]
	public class CleanUpDir : ScriptableFlowBase{
		[FolderPath]
		public string Directory;
		public string Extension = "*";
		public bool Recursive = false;
		protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
			try {
				DeleteFilesInDir(Directory, Extension, Recursive);
				return input;
			}
			catch (Exception e) {
				Debug.LogError(e.ToString());
				throw;
			}
		}
		
		public static void DeleteFilesInDir(string dir, string extension = "*", bool recursive = false) {
			var dirInfo = new DirectoryInfo(dir);
			if (!dirInfo.Exists)
				throw new DirectoryNotFoundException($"Directory not found: {dir}");

			string searchPattern = FileUtils.NormalizeExtension(extension);
			var searchOptions = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
			FileInfo[] filesToDelete = string.IsNullOrEmpty(extension) || extension == "*"
				? dirInfo.GetFiles("*", searchOptions)
				: dirInfo.GetFiles(searchPattern, searchOptions);

			foreach (var fileInfo in filesToDelete) {
				FileUtils.DeleteWithMeta(fileInfo.FullName);
			}
		}
	}
}
