
using UnityEngine;
using TMPro;

public class FinishZone : MonoBehaviour
{
    [SerializeField] private TMP_Text finishText;

    private bool finished = false;

    private void OnTriggerEnter(Collider other)
    {
        if (finished)
            return;

        RobotController robot =
            other.GetComponentInParent<RobotController>();

        if (robot == null)
            return;

        finished = true;

        finishText.gameObject.SetActive(true);

        Debug.Log("Вы доставили заказ!");
    }
}
