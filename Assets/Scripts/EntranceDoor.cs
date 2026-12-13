using System.Collections;
using UnityEngine;

/// <summary>Подъездная дверь. Заказ принимает только дверь, указанная в задании.</summary>
[RequireComponent(typeof(BoxCollider))]
public class EntranceDoor : LevelInteractable
{
    [SerializeField] private string address = "1-я Красноармейская ул., д. 1";
    private const float OpeningDuration = 0.4f;

    [SerializeField] private Transform hinge = null;

    public string Address => address;
    public Vector3 MarkerPosition => transform.position + Vector3.up * 2.45f;
    public override string InteractionLabel => "Доставить заказ";

    // Дверной коллайдер может быть встроен в физический коллайдер фасада.
    // Близости к двери достаточно: такая стена не должна запрещать доставку.
    protected override bool RequiresLineOfSight => false;

    public override void Interact(RobotController robot)
    {
        GameManager game = GameManager.Instance;
        if (game == null || game.State != GameState.Playing)
            return;

        if (game.DeliveryDoor != this)
        {
            GameManager.Notify($"Это другой подъезд. Нужный адрес: {game.DeliveryAddress}", NoticeKind.Warning);
            return;
        }

        if (hinge != null)
        {
            StartCoroutine(OpenDoor());
            game.CompleteDelivery(OpeningDuration);
        }
        else
        {
            game.CompleteDelivery();
        }
    }

    private IEnumerator OpenDoor()
    {
        // Петля находится у левого края полотна. Дверь открывается наружу от фасада.
        Quaternion closed = hinge.localRotation;
        Quaternion open = closed * Quaternion.Euler(0f, -95f, 0f);
        for (float time = 0f; time < OpeningDuration; time += Time.deltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, time / OpeningDuration);
            hinge.localRotation = Quaternion.Slerp(closed, open, progress);
            yield return null;
        }

        hinge.localRotation = open;
    }
}
