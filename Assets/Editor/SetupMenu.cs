using UnityEditor;
using UnityEngine;

namespace SpeechBubble.EditorTools
{
    public static class SetupMenu
    {
        [MenuItem("SpeechBubble/Create study object")]
        static void Create()
        {
            var go = new GameObject("StudyRig");
            go.AddComponent<StudyEnvironment>();
            go.AddComponent<SpeechReceiver>();
            go.AddComponent<DemoRig>();
            Undo.RegisterCreatedObjectUndo(go, "Create StudyRig");
            Selection.activeGameObject = go;
        }
    }
}
