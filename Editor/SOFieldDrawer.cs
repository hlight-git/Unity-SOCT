using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Editor.SOCT
{
    /// <summary>
    /// Adds inline create / embed / delete buttons to every ScriptableObject field in the Inspector.
    /// </summary>
    [CustomPropertyDrawer(typeof(ScriptableObject), true)]
    public class SOFieldDrawer : PropertyDrawer
    {
        private static MethodInfo _getActiveFolderPathMethod;

        // Lazy-initialized icons — EditorGUIUtility must not be called at class init time
        private static GUIContent _fileButtonContent;
        private static GUIContent _embedButtonContent;
        private static GUIContent _deleteButtonContent;

        private static GUIContent FileButtonContent =>
            _fileButtonContent ??= new GUIContent(EditorGUIUtility.IconContent("d_CreateAddNew").image, "Create as file");
        private static GUIContent EmbedButtonContent =>
            _embedButtonContent ??= new GUIContent(EditorGUIUtility.IconContent("d_Linked").image, "Embed in asset");
        private static GUIContent DeleteButtonContent =>
            _deleteButtonContent ??= new GUIContent(EditorGUIUtility.IconContent("d_TreeEditor.Trash").image, "Delete asset");

        private const float BtnW = 20f;
        private const float BtnGap = 2f;
        private const float BtnMargin = 4f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (fieldInfo == null)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            var type = ResolveElementType(fieldInfo.FieldType);
            var so = property.objectReferenceValue as ScriptableObject;

            // Field has value — show [field][🗑] only for sub-assets;
            // standalone assets are deleted from the Project window.
            if (so != null)
            {
                DrawAssignedField(position, property, label, so);
                return;
            }

            DrawEmptyField(position, property, label, type);
        }

        /// <summary>Unwraps T[] and List&lt;T&gt; so element drawers see the element type.</summary>
        private static Type ResolveElementType(Type fieldType)
        {
            if (fieldType.HasElementType) return fieldType.GetElementType();
            if (fieldType.IsGenericType) return fieldType.GetGenericArguments()[0];
            return fieldType;
        }

        private static void DrawAssignedField(Rect position, SerializedProperty property, GUIContent label,
            ScriptableObject so)
        {
            var isSubAsset = AssetDatabase.IsSubAsset(so);
            var reservedW = isSubAsset ? BtnW + BtnMargin : 0f;
            var fieldRect = new Rect(position.x, position.y, position.width - reservedW, position.height);

            EditorGUI.PropertyField(fieldRect, property, label);
            if (!isSubAsset) return;

            var deleteBtnRect = new Rect(position.xMax - BtnW, position.y, BtnW, position.height);
            using (new EditorGUI.DisabledScope(property.serializedObject.targetObjects.Length > 1))
            {
                if (GUI.Button(deleteBtnRect, DeleteButtonContent, EditorStyles.iconButton))
                    DeleteAsset(so, property.serializedObject.targetObject, property.propertyPath);
            }
        }

        private static void DrawEmptyField(Rect position, SerializedProperty property, GUIContent label, Type type)
        {
            var subtypes = SOCTHelper.GetConcreteSubtypes(type);
            var isDirectlyCreatable = SOCTHelper.IsCreatableScriptableObjectType(type);

            if (subtypes.Count == 0 && !isDirectlyCreatable)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            var hostObject = property.serializedObject.targetObject;
            var showEmbed = AssetDatabase.Contains(hostObject);

            var reservedWidth = BtnW + BtnMargin;
            if (showEmbed) reservedWidth += BtnW + BtnGap;

            var fieldRect = new Rect(position.x, position.y, position.width - reservedWidth, position.height);
            EditorGUI.PropertyField(fieldRect, property, label);

            var fileBtnRect = new Rect(position.xMax - reservedWidth + BtnMargin, position.y, BtnW, position.height);
            var embedBtnRect = new Rect(fileBtnRect.xMax + BtnGap, position.y, BtnW, position.height);

            // Capture a stable path — the SerializedProperty is invalid after this IMGUI frame.
            var propertyPath = property.propertyPath;

            // Disabled for multi-target editing — it would only assign to the first target
            using (new EditorGUI.DisabledScope(property.serializedObject.targetObjects.Length > 1))
            {
                if (GUI.Button(fileBtnRect, FileButtonContent, EditorStyles.iconButton))
                    PickTypeThen(type, subtypes, isDirectlyCreatable, fileBtnRect,
                        selected => CreateAsFile(selected, hostObject, propertyPath));

                if (showEmbed && GUI.Button(embedBtnRect, EmbedButtonContent, EditorStyles.iconButton))
                    PickTypeThen(type, subtypes, isDirectlyCreatable, embedBtnRect,
                        selected => EmbedInAsset(selected, hostObject, propertyPath));
            }
        }

        /// <summary>
        /// Runs <paramref name="onPicked"/> with the concrete type to create — directly when there is
        /// only one candidate, otherwise via a searchable dropdown anchored at <paramref name="buttonRect"/>.
        /// </summary>
        private static void PickTypeThen(Type type, List<Type> subtypes, bool isDirectlyCreatable,
            Rect buttonRect, Action<Type> onPicked)
        {
            List<Type> options;
            if (subtypes.Count == 0) options = new List<Type> { type };
            else if (isDirectlyCreatable) options = new List<Type> { type }.Concat(subtypes).ToList();
            else options = subtypes;

            if (options.Count == 1)
            {
                onPicked(options[0]);
                return;
            }

            // Shown straight from OnGUI so the GUI context is valid for positioning
            new SOTypeDropdown(options, onPicked).Show(buttonRect);
        }

        private static void DeleteAsset(ScriptableObject so, Object targetObject, string propertyPath)
        {
            var isSubAsset = AssetDatabase.IsSubAsset(so);
            var label = isSubAsset ? $"'{so.name}' (embedded)" : $"'{so.name}' ({AssetDatabase.GetAssetPath(so)})";

            var confirmed = EditorUtility.DisplayDialog(
                "Delete ScriptableObject",
                $"Delete {label}?\n\nThis cannot be undone.",
                "Delete", "Cancel"
            );
            if (!confirmed) return;

            // Capture before delayCall — 'so' is invalid after the destroy
            var assetPath = isSubAsset ? null : AssetDatabase.GetAssetPath(so);
            var soRef = so;

            // Defer to avoid invalidating Odin's SerializedObject mid-frame
            EditorApplication.delayCall += () =>
            {
                if (isSubAsset)
                {
                    AssetDatabase.RemoveObjectFromAsset(soRef);
                    Object.DestroyImmediate(soRef, true);
                }
                else
                {
                    AssetDatabase.DeleteAsset(assetPath);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                SetProperty(targetObject, propertyPath, null);
            };
        }

        private static void CreateAsFile(Type type, Object targetObject, string propertyPath)
        {
            var folderPath = GetCurrentProjectFolder();
            var uniquePath = AssetDatabase.GenerateUniqueAssetPath($"{folderPath}/{type.Name}.asset");

            var confirmed = EditorUtility.DisplayDialog(
                "Create ScriptableObject",
                $"Create {type.Name} at:\n{folderPath}\n\nFile name:\n{Path.GetFileName(uniquePath)}",
                "Create", "Cancel"
            );
            if (!confirmed) return;

            // Defer asset creation to after the current IMGUI frame. AssetDatabase.SaveAssets/Refresh
            // inside OnGUI invalidates Odin's internal SerializedObject, causing a
            // NullReferenceException on the next repaint. delayCall runs once GUI events are done.
            EditorApplication.delayCall += () =>
            {
                var asset = ScriptableObject.CreateInstance(type);
                AssetDatabase.CreateAsset(asset, uniquePath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorGUIUtility.PingObject(asset);
                SetProperty(targetObject, propertyPath, asset);
            };
        }

        // The host asset is always the SerializedObject's target — embedding puts the new
        // sub-asset inside the very object whose field we are filling in.
        private static void EmbedInAsset(Type type, Object hostObject, string propertyPath)
        {
            if (hostObject == null) return;

            // Deferred for the same reason as CreateAsFile
            EditorApplication.delayCall += () =>
            {
                var so = ScriptableObject.CreateInstance(type);
                so.name = type.Name;
                AssetDatabase.AddObjectToAsset(so, hostObject);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorGUIUtility.PingObject(so);
                SetProperty(hostObject, propertyPath, so);
                Debug.Log($"[SOCT] Embedded {type.Name} into '{hostObject.name}'", so);
            };
        }

        private static void SetProperty(Object targetObject, string propertyPath, ScriptableObject asset)
        {
            if (targetObject == null) return;

            // Rebuild from the target — the original SerializedProperty is invalid by now
            var serializedObject = new SerializedObject(targetObject);
            serializedObject.Update();

            var property = serializedObject.FindProperty(propertyPath);
            if (property == null)
            {
                Debug.LogError($"[SOCT] Property '{propertyPath}' not found on {targetObject.name}");
                return;
            }

            property.objectReferenceValue = asset;
            serializedObject.ApplyModifiedProperties();
        }

        private static string GetCurrentProjectFolder()
        {
            var activeFolder = GetActiveProjectWindowFolder();
            if (!string.IsNullOrEmpty(activeFolder) && AssetDatabase.IsValidFolder(activeFolder))
                return activeFolder;

            var selected = Selection.activeObject;
            if (selected != null)
            {
                var selectedPath = AssetDatabase.GetAssetPath(selected);
                if (!string.IsNullOrEmpty(selectedPath))
                {
                    if (AssetDatabase.IsValidFolder(selectedPath)) return selectedPath;

                    var dir = Path.GetDirectoryName(selectedPath)?.Replace("\\", "/");
                    if (!string.IsNullOrEmpty(dir) && AssetDatabase.IsValidFolder(dir)) return dir;
                }
            }

            return "Assets";
        }

        private static string GetActiveProjectWindowFolder()
        {
            _getActiveFolderPathMethod ??= typeof(ProjectWindowUtil).GetMethod(
                "GetActiveFolderPath",
                BindingFlags.Static | BindingFlags.NonPublic
            );
            return _getActiveFolderPathMethod?.Invoke(null, null) as string;
        }
    }

    internal class SOTypeDropdownItem : AdvancedDropdownItem
    {
        public Type Type { get; }

        // FullName so types sharing a Name across namespaces stay distinguishable
        public SOTypeDropdownItem(Type type) : base(type.FullName ?? type.Name) => Type = type;
    }

    /// <summary>
    /// Searchable dropdown for picking a concrete ScriptableObject type.
    /// Call Show() directly from OnGUI so the GUI context is valid for positioning.
    /// </summary>
    internal class SOTypeDropdown : AdvancedDropdown
    {
        private readonly List<Type> _types;
        private readonly Action<Type> _onSelected;

        public SOTypeDropdown(List<Type> types, Action<Type> onSelected)
            : base(new AdvancedDropdownState())
        {
            _types = types;
            _onSelected = onSelected;
            minimumSize = new Vector2(220, 300);
        }

        protected override AdvancedDropdownItem BuildRoot()
        {
            var root = new AdvancedDropdownItem("Select Type");
            foreach (var type in _types)
                root.AddChild(new SOTypeDropdownItem(type));
            return root;
        }

        protected override void ItemSelected(AdvancedDropdownItem item)
        {
            if (item is SOTypeDropdownItem typed)
                _onSelected?.Invoke(typed.Type);
        }
    }
}
