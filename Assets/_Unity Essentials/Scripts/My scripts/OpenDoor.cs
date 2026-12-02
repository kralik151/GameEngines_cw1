using UnityEngine;

public class OpenDoor : MonoBehaviour
{
    public float degreeOfRotation = -85f;
    public GameObject wall;

    private void OnTriggerEnter(Collider other)
    {
        Collider doorCollider = GetComponent<Collider>();
        if (doorCollider != null)
            doorCollider.isTrigger = true;

        if (wall != null)
        {
            Collider wallCollider = wall.GetComponent<Collider>();
            if (wallCollider != null)
                wallCollider.enabled = false;
        }

        transform.Rotate(0, degreeOfRotation, 0);
    }
}
