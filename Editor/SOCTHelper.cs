using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Editor.SOCT
{
    public static class SOCTHelper
    {
        // Statics are wiped on domain reload, so the cache invalidates itself after a recompile.
        private static readonly Dictionary<Type, List<Type>> SubtypeCache = new();

        public static bool IsFolder(Object obj, out string path)
        {
            path = AssetDatabase.GetAssetPath(obj).Replace("\\", "/");
            return AssetDatabase.IsValidFolder(path);
        }

        public static bool IsCreatableScriptableObjectType(Type type)
        {
            return type != null &&
                   typeof(ScriptableObject).IsAssignableFrom(type) &&
                   !type.IsAbstract &&
                   !type.IsGenericType;
        }

        public static bool IsCreatableScriptableObjectScript(Object obj, out Type type)
        {
            type = obj is MonoScript ms ? ms.GetClass() : null;
            return IsCreatableScriptableObjectType(type);
        }

        public static IEnumerable<Type> SafeGetAllTypes(this Assembly asm)
        {
            try
            {
                return asm.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.Where(t => t != null);
            }
            catch
            {
                return Enumerable.Empty<Type>();
            }
        }

        /// <summary>
        /// All concrete, non-generic ScriptableObject types assignable to <paramref name="baseType"/>,
        /// excluding <paramref name="baseType"/> itself. Cached until the next assembly reload.
        /// </summary>
        public static List<Type> GetConcreteSubtypes(Type baseType)
        {
            if (baseType == null) return new List<Type>();
            if (SubtypeCache.TryGetValue(baseType, out var cached)) return cached;

            var result = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(SafeGetAllTypes)
                .Where(t => t != baseType
                            && baseType.IsAssignableFrom(t)
                            && IsCreatableScriptableObjectType(t))
                .OrderBy(t => t.FullName)
                .ToList();

            SubtypeCache[baseType] = result;
            return result;
        }

        public static void CreateAssets(IList<ScriptableObjectCreateRequest> requests, string outputFolder)
        {
            // AssetDatabase wants forward slashes and no trailing separator — "Assets/" is not a valid folder.
            outputFolder = outputFolder?.Replace("\\", "/").TrimEnd('/');

            if (string.IsNullOrEmpty(outputFolder) || !AssetDatabase.IsValidFolder(outputFolder))
            {
                EditorUtility.DisplayDialog("Invalid Folder",
                    $"'{outputFolder}' is not a folder in this project.\n\nPick a folder under Assets/.", "OK");
                return;
            }

            var created = new List<Object>();

            try
            {
                AssetDatabase.StartAssetEditing();

                foreach (var request in requests)
                {
                    var type = request.ResolveType();
                    if (type == null)
                    {
                        Debug.LogWarning($"[SOCT] Type not found: {request.assemblyQualifiedName} — skipped.");
                        continue;
                    }

                    var baseName = string.IsNullOrWhiteSpace(request.name) ? type.Name : request.name.Trim();

                    for (var i = 0; i < Mathf.Max(1, request.quantity); i++)
                    {
                        var so = ScriptableObject.CreateInstance(type);
                        var path = AssetDatabase.GenerateUniqueAssetPath($"{outputFolder}/{baseName}.asset");
                        AssetDatabase.CreateAsset(so, path);
                        created.Add(so);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            if (created.Count == 0) return;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[SOCT] Created {created.Count} asset(s) in {outputFolder}", created[0]);
            Selection.objects = created.ToArray();
            EditorGUIUtility.PingObject(created[0]);
        }
    }
}
