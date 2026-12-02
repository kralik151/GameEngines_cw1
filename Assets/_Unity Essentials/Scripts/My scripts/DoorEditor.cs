using UnityEngine;
using UnityEditor;

[CustomEditor(typeof(OpenDoor))]
public class OpenDoorInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        OpenDoor door = (OpenDoor)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Debug info from the inspector:", EditorStyles.boldLabel);

        // Door collider info
        Collider doorCollider = door.GetComponent<Collider>();
        if (doorCollider != null)
        {
            EditorGUILayout.LabelField("Door Collider:", doorCollider.GetType().Name);
            EditorGUILayout.LabelField("Door Enabled:", doorCollider.enabled.ToString());
            EditorGUILayout.LabelField("Door Is Trigger:", doorCollider.isTrigger.ToString());
        }
        else
        {
            EditorGUILayout.HelpBox("No Collider found on Door!", MessageType.Warning);
        }

        // Wall collider info
        if (door.wall != null)
        {
            Collider wallCollider = door.wall.GetComponent<Collider>();
            if (wallCollider != null)
            {
                EditorGUILayout.LabelField("Wall Collider:", wallCollider.GetType().Name);
                EditorGUILayout.LabelField("Wall Enabled:", wallCollider.enabled.ToString());
                EditorGUILayout.LabelField("Wall Is Trigger:", wallCollider.isTrigger.ToString());
            }
            else
            {
                EditorGUILayout.HelpBox("No Collider found on Wall!", MessageType.Warning);
            }

            if (GUILayout.Button("Select Wall"))
            {
                Selection.activeGameObject = door.wall;
            }
        }
        else
        {
            EditorGUILayout.HelpBox("No Wall assigned!", MessageType.Info);
        }

        // Door rotation info
        EditorGUILayout.LabelField("Door Rotation:", door.transform.rotation.eulerAngles.ToString());

        if (GUILayout.Button("Select Door"))
        {
            Selection.activeGameObject = door.gameObject;
        }
    }
}
