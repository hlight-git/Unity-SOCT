using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hlight.Editor.SOCT
{
    /// <summary>
    /// Searchable checkbox list. Call <see cref="Show"/> from OnGUI with the rect of the
    /// button that opened it so the popup anchors under that button.
    /// </summary>
    public class MultiSelectPopup : PopupWindowContent
    {
        private readonly List<string> allOptions;
        private readonly Func<string, string> formatter;
        private readonly Action<List<string>> onApply;
        private readonly List<string> selected;
        private readonly string title;

        private Vector2 scroll;
        private string search = "";

        public MultiSelectPopup(
            string title,
            IEnumerable<string> options,
            List<string> currentSelected,
            Action<List<string>> onApply,
            Func<string, string> formatter = null)
        {
            this.title = title;
            // Materialize once — callers pass LINQ queries that would otherwise re-scan
            // every loaded assembly on each repaint.
            allOptions = options?.ToList() ?? new List<string>();
            selected = new List<string>(currentSelected ?? Enumerable.Empty<string>());
            this.onApply = onApply;
            this.formatter = formatter ?? (s => s);
        }

        public override Vector2 GetWindowSize() => new(420, 320);

        public override void OnGUI(Rect rect)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            GUILayout.Space(4);

            search = EditorGUILayout.TextField(search);

            GUILayout.Space(6);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));

            var display = string.IsNullOrEmpty(search)
                ? allOptions
                : allOptions.Where(o => formatter(o).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

            foreach (var opt in display)
            {
                var isSelected = selected.Contains(opt);
                var next = EditorGUILayout.ToggleLeft(formatter(opt), isSelected);
                if (next == isSelected) continue;
                if (next) selected.Add(opt);
                else selected.Remove(opt);
            }

            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Apply", GUILayout.Height(28)))
            {
                onApply?.Invoke(selected.OrderBy(s => s).ToList());
                editorWindow.Close();
            }
        }

        public void Show(Rect activatorRect) => PopupWindow.Show(activatorRect, this);
    }
}
