using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Editor.SOCT
{
    [Serializable]
    public class ScriptableObjectCreateRequest
    {
        public string assemblyQualifiedName;
        public string name;
        public int quantity = 1;

        public ScriptableObjectCreateRequest(Type type)
        {
            assemblyQualifiedName = type.AssemblyQualifiedName;
            name = type.Name;
        }

        public Type ResolveType() => Type.GetType(assemblyQualifiedName);
    }

    /// <summary>
    /// Batch-create ScriptableObject assets. Open via <c>Assets &gt; Create Scriptable Object</c>.
    /// </summary>
    public class SOCTWindow : EditorWindow
    {
        // ponytail: constants, not a config asset — a config ScriptableObject would write
        // itself into the consumer's project on first open just to hold values nobody tunes.
        private const float SplitterWidth = 4f;
        private const int MinColumnWidth = 120;
        private const float VerticalLayoutThreshold = 600f;
        private const string DefaultOutputFolder = "Assets";
        private const string DefaultAssembly = "Assembly-CSharp";
        private static readonly Vector2 WindowMinSize = new(400, 300);
        private static readonly Color DragBorderColor = Color.gray;

        [SerializeField] private List<string> includedAssemblies = new() { DefaultAssembly };
        [SerializeField] private List<ScriptableObjectCreateRequest> createRequests = new();
        [SerializeField] private string outputFolder = DefaultOutputFolder;

        private Vector2 assemblyScroll;
        private Vector2 typesScroll;
        private bool isResizing;
        private float splitRatio = 0.5f;
        private bool dragHovering;
        private GUIStyle dropLabelStyle;

        public static SOCTWindow OpenWindow(List<ScriptableObjectCreateRequest> requests = null,
            string outputFolder = null)
        {
            var window = GetWindow<SOCTWindow>();
            window.titleContent = new GUIContent("Scriptable Object Creation Tool");
            window.minSize = WindowMinSize;

            // Only overwrite state the caller actually supplied — otherwise reopening
            // the window would wipe whatever the user had queued up.
            if (requests is { Count: > 0 })
            {
                window.createRequests = requests;
                window.SyncAssembliesWithTypes();
            }

            if (!string.IsNullOrEmpty(outputFolder)) window.outputFolder = outputFolder;

            window.Show();
            return window;
        }

        private void OnEnable()
        {
            // Guard against state deserialized from an older window layout
            includedAssemblies ??= new List<string> { DefaultAssembly };
            createRequests ??= new List<ScriptableObjectCreateRequest>();
            if (string.IsNullOrEmpty(outputFolder)) outputFolder = DefaultOutputFolder;
        }

        private void OnGUI()
        {
            if (docked || position.width < VerticalLayoutThreshold) DrawVerticalLayout();
            else DrawHorizontalLayout();

            GUILayout.Space(6);
            DrawBottomBar();

            if (dragHovering) DrawDropOverlay();
            HandleDragAndDrop();
        }

        #region Input

        /// <summary>
        /// Folders set the output folder; ScriptableObjects and SO scripts add a create request.
        /// </summary>
        public void AddObjects(Object[] objects, bool replace)
        {
            if (replace) createRequests.Clear();

            foreach (var obj in objects)
            {
                if (SOCTHelper.IsFolder(obj, out var folder))
                {
                    outputFolder = folder;
                    continue;
                }

                var type = obj is ScriptableObject ? obj.GetType() : null;
                if (type == null && !SOCTHelper.IsCreatableScriptableObjectScript(obj, out type)) continue;
                AddType(type);
            }

            SyncAssembliesWithTypes();
            Repaint();
        }

        private void AddType(Type type)
        {
            if (type == null) return;
            if (createRequests.Any(cr => cr.assemblyQualifiedName == type.AssemblyQualifiedName)) return;
            createRequests.Add(new ScriptableObjectCreateRequest(type));
        }

        private void SyncAssembliesWithTypes()
        {
            foreach (var request in createRequests)
            {
                var assemblyName = request.ResolveType()?.Assembly.GetName().Name;
                if (assemblyName != null && !includedAssemblies.Contains(assemblyName))
                    includedAssemblies.Add(assemblyName);
            }
        }

        private void SyncTypesWithAssemblies()
        {
            for (var i = createRequests.Count - 1; i >= 0; i--)
            {
                var type = createRequests[i].ResolveType();
                if (type == null || !includedAssemblies.Contains(type.Assembly.GetName().Name))
                    createRequests.RemoveAt(i);
            }
        }

        #endregion

        #region Drag & Drop

        // ponytail: drag state comes straight from IMGUI drag events. The old version polled
        // DragAndDrop.objectReferences on EditorApplication.update and drove a 3-class state
        // machine, which could miss the DragPerform it was supposed to be waiting for.
        private void HandleDragAndDrop()
        {
            var e = Event.current;
            switch (e.type)
            {
                case EventType.DragUpdated:
                case EventType.DragPerform:
                    if (!HasDroppableObject(DragAndDrop.objectReferences))
                    {
                        SetDragHovering(false);
                        return;
                    }

                    // Copy, not Move — we create new assets, the source is untouched
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;

                    if (e.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        AddObjects(DragAndDrop.objectReferences, replace: false);
                        SetDragHovering(false);
                    }
                    else
                    {
                        SetDragHovering(true);
                    }

                    e.Use();
                    break;

                case EventType.DragExited:
                    SetDragHovering(false);
                    break;
            }
        }

        private void SetDragHovering(bool value)
        {
            if (dragHovering == value) return;
            dragHovering = value;
            Repaint();
        }

        private static bool HasDroppableObject(Object[] objects)
        {
            foreach (var obj in objects)
            {
                if (obj is ScriptableObject) return true;
                if (SOCTHelper.IsCreatableScriptableObjectScript(obj, out _)) return true;
                if (SOCTHelper.IsFolder(obj, out _)) return true;
            }

            return false;
        }

        private void DrawDropOverlay()
        {
            if (Event.current.type != EventType.Repaint) return;

            var overlay = new Rect(20, 20, position.width - 40, position.height - 40);

            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Box(overlay, GUIContent.none);

            GUI.color = DragBorderColor;
            GUI.DrawTexture(new Rect(overlay.x, overlay.y, overlay.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(overlay.x, overlay.yMax - 1, overlay.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(overlay.x, overlay.y, 1, overlay.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(overlay.xMax - 1, overlay.y, 1, overlay.height), Texture2D.whiteTexture);
            GUI.color = old;

            dropLabelStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
            };
            dropLabelStyle.normal.textColor = DragBorderColor;

            GUI.Label(overlay, "Drop here...", dropLabelStyle);
        }

        #endregion

        #region Layout

        private void DrawHorizontalLayout()
        {
            var totalWidth = position.width;
            var leftWidth = Mathf.Clamp(
                Mathf.RoundToInt((totalWidth - SplitterWidth) * splitRatio),
                MinColumnWidth,
                Mathf.Max(MinColumnWidth, (int)(totalWidth - SplitterWidth - MinColumnWidth))
            );
            var rightWidth = Mathf.Max(MinColumnWidth,
                Mathf.RoundToInt(totalWidth - SplitterWidth - leftWidth));

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox,
                           GUILayout.Width(leftWidth), GUILayout.ExpandHeight(true)))
                    DrawAssembliesColumn();

                DrawSplitter();

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox,
                           GUILayout.Width(rightWidth), GUILayout.ExpandHeight(true)))
                    DrawTypesColumn();
            }

            HandleSplitterEvents();
        }

        private void DrawVerticalLayout()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandHeight(true)))
                DrawAssembliesColumn();

            GUILayout.Space(6);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandHeight(true)))
                DrawTypesColumn();
        }

        private void DrawAssembliesColumn()
        {
            EditorGUILayout.LabelField("Included assemblies", EditorStyles.boldLabel);
            GUILayout.Space(4);

            var content = new GUIContent("Select assemblies...");
            var btnRect = GUILayoutUtility.GetRect(content, GUI.skin.button,
                GUILayout.Height(24), GUILayout.ExpandWidth(true));

            if (GUI.Button(btnRect, content))
            {
                var allAssemblies = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetName().Name)
                    .Distinct()
                    .OrderBy(n => n);

                new MultiSelectPopup("Assemblies", allAssemblies, includedAssemblies, selections =>
                {
                    includedAssemblies = selections;
                    SyncTypesWithAssemblies();
                    Repaint();
                }).Show(btnRect);
            }

            GUILayout.Space(6);

            if (includedAssemblies.Count == 0)
            {
                EditorGUILayout.HelpBox("No assemblies selected", MessageType.Warning);
                return;
            }

            assemblyScroll = EditorGUILayout.BeginScrollView(assemblyScroll, GUILayout.ExpandHeight(true));
            for (var i = 0; i < includedAssemblies.Count; i++)
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("✓ " + includedAssemblies[i], GUILayout.ExpandWidth(true));
                    if (GUILayout.Button("x", GUILayout.Width(24), GUILayout.Height(18)))
                    {
                        includedAssemblies.RemoveAt(i);
                        SyncTypesWithAssemblies();
                        GUIUtility.ExitGUI();
                    }
                }

            EditorGUILayout.EndScrollView();
        }

        private void DrawTypesColumn()
        {
            EditorGUILayout.LabelField("Create types", EditorStyles.boldLabel);
            GUILayout.Space(4);

            var content = new GUIContent("Select types...");
            var btnRect = GUILayoutUtility.GetRect(content, GUI.skin.button,
                GUILayout.Height(24), GUILayout.ExpandWidth(true));

            if (GUI.Button(btnRect, content))
            {
                var allTypes = AppDomain.CurrentDomain.GetAssemblies()
                    .Where(asm => includedAssemblies.Contains(asm.GetName().Name))
                    .SelectMany(SOCTHelper.SafeGetAllTypes)
                    .Where(SOCTHelper.IsCreatableScriptableObjectType)
                    .Select(t => t.AssemblyQualifiedName)
                    .OrderBy(n => n);

                var current = createRequests.Select(cr => cr.assemblyQualifiedName).ToList();
                new MultiSelectPopup("Types", allTypes, current, selections =>
                {
                    // Walk backwards so a removal doesn't shift the indices still to be checked;
                    // current[i] corresponds to createRequests[i].
                    for (var i = current.Count - 1; i >= 0; i--)
                        if (!selections.Contains(current[i]))
                            createRequests.RemoveAt(i);

                    foreach (var selection in selections)
                        if (!current.Contains(selection))
                            AddType(Type.GetType(selection));

                    Repaint();
                }, FormatTypeDisplay).Show(btnRect);
            }

            GUILayout.Space(6);

            if (createRequests.Count == 0)
            {
                EditorGUILayout.HelpBox("No types selected", MessageType.Info);
                return;
            }

            typesScroll = EditorGUILayout.BeginScrollView(typesScroll, GUILayout.ExpandHeight(true));
            for (var i = 0; i < createRequests.Count; i++)
            {
                var request = createRequests[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    var type = request.ResolveType();
                    EditorGUILayout.LabelField(type != null ? type.Name : request.assemblyQualifiedName,
                        GUILayout.MaxWidth(150));

                    request.name = EditorGUILayout.TextField(request.name, GUILayout.ExpandWidth(true));
                    request.quantity = Mathf.Max(1,
                        EditorGUILayout.IntField(request.quantity,
                            GUILayout.ExpandWidth(true), GUILayout.MaxWidth(30)));

                    if (GUILayout.Button("x", GUILayout.Width(22), GUILayout.Height(18)))
                    {
                        createRequests.RemoveAt(i);
                        GUIUtility.ExitGUI();
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private static string FormatTypeDisplay(string assemblyQualifiedName)
        {
            var type = Type.GetType(assemblyQualifiedName);
            return type != null
                ? $"{type.FullName} ({type.Assembly.GetName().Name})"
                : assemblyQualifiedName;
        }

        private void DrawSplitter()
        {
            var rect = GUILayoutUtility.GetRect(SplitterWidth, 20f, GUILayout.ExpandHeight(true));
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.ResizeHorizontal);

            if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
            {
                isResizing = true;
                Event.current.Use();
            }
        }

        private void HandleSplitterEvents()
        {
            if (!isResizing) return;
            switch (Event.current.type)
            {
                case EventType.MouseDrag:
                    splitRatio = Mathf.Clamp(Event.current.mousePosition.x / position.width, 0.2f, 0.8f);
                    Repaint();
                    break;
                case EventType.MouseUp:
                    isResizing = false;
                    Event.current.Use();
                    break;
            }
        }

        private void DrawBottomBar()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Space(4);

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Output Folder", GUILayout.Width(90));
                    outputFolder = EditorGUILayout.TextField(outputFolder, GUILayout.ExpandWidth(true));

                    if (GUILayout.Button("Select...", GUILayout.Width(80)))
                        PickOutputFolder();
                }

                GUILayout.Space(6);

                using (new EditorGUI.DisabledScope(createRequests.Count == 0))
                {
                    if (GUILayout.Button($"Create at \"{outputFolder}\"",
                            GUILayout.Height(34), GUILayout.ExpandWidth(true)))
                        SOCTHelper.CreateAssets(createRequests, outputFolder);
                }

                GUILayout.Space(2);
            }
        }

        private void PickOutputFolder()
        {
            var selected = EditorUtility.OpenFolderPanel("Select Output Folder", outputFolder, "");
            if (string.IsNullOrEmpty(selected)) return;

            var dataPath = Application.dataPath.Replace("\\", "/");
            selected = selected.Replace("\\", "/");
            if (!selected.StartsWith(dataPath))
            {
                EditorUtility.DisplayDialog("Invalid Folder",
                    "Please select a folder inside the project's Assets folder.", "OK");
                return;
            }

            outputFolder = "Assets" + selected.Substring(dataPath.Length);
            GUI.FocusControl(null);
        }

        #endregion
    }
}
