using UnityEngine;

public class InlandInteractable : MonoBehaviour
{
    public float showRadius = 3.0f;
    public KeyCode interactKey = KeyCode.E;

    [Tooltip("Child object (sprite/canvas) that shows the exclamation mark.")]
    public GameObject exclamationMarker;

    private Transform _player;

    public void Init(Transform player)
    {
        _player = player;
        if (exclamationMarker != null) exclamationMarker.SetActive(false);
    }

    private void Update()
    {
        if (_player == null) return;

        float d = Vector2.Distance(
            new Vector2(transform.position.x, transform.position.y),
            new Vector2(_player.position.x, _player.position.y)
        );

        bool inRange = d <= showRadius;

        if (exclamationMarker != null && exclamationMarker.activeSelf != inRange)
            exclamationMarker.SetActive(inRange);

        if (inRange && Input.GetKeyDown(interactKey))
        {
            Debug.Log($"Interacted at {transform.position}");
            // TODO: što se dogodi kad interaktiraš
        }
    }
}
