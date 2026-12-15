#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using CarMatch.Core;
using UnityEditor;
using UnityEngine;

namespace CarMatch.Editor
{
    /// <summary>
    /// Editor tool (Tools -> Car Match -> Level Validator) that checks all JSON levels
    /// for layout overlaps, color multiples of 3, and solvability via BFS.
    /// </summary>
    public class LevelValidatorWindow : EditorWindow
    {
        private readonly List<string> _results = new List<string>();
        private Vector2 _scroll;

        [MenuItem("Tools/Car Match/Level Validator")]
        public static void ShowWindow()
        {
            var win = GetWindow<LevelValidatorWindow>("Level Validator");
            win.RunValidation();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            if (GUILayout.Button("Validate All JSON Levels (Resources/Levels)", GUILayout.Height(30)))
            {
                RunValidation();
            }

            EditorGUILayout.Space(6);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var line in _results)
            {
                EditorGUILayout.HelpBox(line, line.StartsWith("[OK]") ? MessageType.Info : MessageType.Error);
            }
            EditorGUILayout.EndScrollView();
        }

        private void RunValidation()
        {
            _results.Clear();
            string dir = Path.Combine(Application.dataPath, "Resources", "Levels");
            if (!Directory.Exists(dir))
            {
                _results.Add("[ERR] Folder not found: Assets/Resources/Levels");
                return;
            }

            var files = Directory.GetFiles(dir, "*.json");
            System.Array.Sort(files);

            foreach (var file in files)
            {
                string json = File.ReadAllText(file);
                var data = JsonUtility.FromJson<LevelData>(json);
                if (data == null)
                {
                    _results.Add($"[ERR] {Path.GetFileName(file)}: Failed to parse JSON.");
                    continue;
                }

                var report = LevelSolver.Solve(data);
                string tag = report.Solvable ? "[OK]" : "[ERR]";
                string seq = report.Solvable ? $"\nSolution IDs: {string.Join(" -> ", report.SolutionCarIds)}" : "";
                _results.Add($"{tag} {Path.GetFileName(file)} ({data.title}) | Cars: {report.TotalCars} | {report.Message}{seq}");
            }
        }
    }
}
#endif
