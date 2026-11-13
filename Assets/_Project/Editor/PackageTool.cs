using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace HR.Editor
{
    public static class PackageTool
    {
        public const string McpPackage = "com.coplaydev.unity-mcp";

        public const string McpSource =
            "https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#v10.3.0";

        const double TimeoutSeconds = 600.0;

        const string Tag = "[HR]";

        static AddAndRemoveRequest _request;
        static double _deadline;

        [MenuItem("Hypnotic Rings/Packages/Remove the MCP bridge")]
        public static void RemoveMcp() => Run(null, new[] { McpPackage });

        [MenuItem("Hypnotic Rings/Packages/Restore the MCP bridge")]
        public static void AddMcp() => Run(new[] { McpSource }, null);

        public static void CIRemoveMcp() => RemoveMcp();

        public static void CIAddMcp() => AddMcp();

        static void Run(string[] add, string[] remove)
        {
            _request = Client.AddAndRemove(add, remove);
            _deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (_request == null) return;

            if (!_request.IsCompleted)
            {
                if (EditorApplication.timeSinceStartup <= _deadline) return;

                EditorApplication.update -= Poll;
                Debug.LogError($"{Tag} package: the package manager did not answer in " +
                               $"{TimeoutSeconds:F0} s");
                EditorApplication.Exit(2);
                return;
            }

            EditorApplication.update -= Poll;

            if (_request.Status != StatusCode.Success)
            {
                Debug.LogError($"{Tag} package: {_request.Error?.message}");
                EditorApplication.Exit(1);
                return;
            }

            bool present = false;
            int resolved = 0;
            foreach (var package in _request.Result)
            {
                resolved++;
                if (package.name == McpPackage) present = true;
            }

            Debug.Log($"{Tag} package: {resolved} resolved, " +
                      $"{McpPackage} is {(present ? "installed" : "gone")}");
            EditorApplication.Exit(0);
        }
    }
}
