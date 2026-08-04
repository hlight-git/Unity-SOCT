using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hlight.Editor.SOCT
{
    public static class SOCTMenuItem
    {
        [MenuItem("Assets/Create Scriptable Object", priority = 0)]
        private static void Execute()
        {
            var selected = Selection.assetGUIDs
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<Object>)
                .Concat(Selection.objects)
                .Distinct()
                .ToArray();

            var folders = new List<string>();
            var requests = new List<ScriptableObjectCreateRequest>();

            foreach (var obj in selected)
            {
                // Collect folders separately — IsFolder writes to its out param even when it
                // returns false, so reusing one variable would leak a file path into it.
                if (SOCTHelper.IsFolder(obj, out var folder))
                {
                    folders.Add(folder);
                    continue;
                }

                var type = obj is ScriptableObject ? obj.GetType() : null;
                if (type == null && !SOCTHelper.IsCreatableScriptableObjectScript(obj, out type)) continue;
                if (requests.All(r => r.assemblyQualifiedName != type.AssemblyQualifiedName))
                    requests.Add(new ScriptableObjectCreateRequest(type));
            }

            var outputFolder = folders.Count == 1 ? folders[0] : null;

            // Exactly one folder plus at least one type is unambiguous — create straight away.
            if (outputFolder != null && requests.Count > 0)
            {
                SOCTHelper.CreateAssets(requests, outputFolder);
                return;
            }

            SOCTWindow.OpenWindow(requests, outputFolder);
        }
    }
}
