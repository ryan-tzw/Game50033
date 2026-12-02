using UnityEditor;
using UnityEngine;

namespace Game50033
{
    [CustomEditor(typeof(Boss3ArenaDoorway))]
    internal sealed class Boss3ArenaDoorwayEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var doorway = (Boss3ArenaDoorway)target;
            var panel = serializedObject.FindProperty("panel").objectReferenceValue as Transform;
            using (new EditorGUI.DisabledScope(!panel || EditorUtility.IsPersistent(doorway)))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Preview Open")) Preview(doorway, panel, true);
                if (GUILayout.Button("Preview Closed")) Preview(doorway, panel, false);
            }
        }

        private static void Preview(Boss3ArenaDoorway doorway, Transform panel, bool open)
        {
            if (!Application.isPlaying) Undo.RecordObjects(new Object[] { panel, panel.gameObject }, "Preview Doorway");
            if (open) doorway.Open();
            else doorway.Close();
            if (Application.isPlaying) return;
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel.gameObject);
        }
    }
}
