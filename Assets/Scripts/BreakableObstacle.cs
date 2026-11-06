
using UnityEngine;

public class BreakableObstacle : MonoBehaviour
{
    private void OnCollisionEnter(Collision collision)
    {
        RobotController robot =
            collision.collider.GetComponentInParent<RobotController>();

        if (robot == null)
            return;

        if (!robot.CanBreakObstacles)
            return;

        Debug.Log("Препятствие разрушено!");

        Destroy(gameObject);
    }
}
