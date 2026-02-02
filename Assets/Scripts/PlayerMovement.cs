using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Assign your Input Actions asset here")]
    [SerializeField] private InputActionAsset actions;

    [Header("Names must match your Input Actions")]
    [SerializeField] private string actionMapName = "Player";
    [SerializeField] private string moveActionName = "Move";

    public float moveSpeed = 5f;

    public Rigidbody2D rb;
    public Animator animator;
    private InputAction moveAction;

    Vector2 movement, inputDir;

    private void Awake()
    {
        moveAction = actions.FindActionMap(actionMapName, true).FindAction(moveActionName, true);
    }

    void Update()
    {
        if (!Application.isPlaying) return;

        inputDir = moveAction.ReadValue<Vector2>();
        movement = inputDir;

        animator.SetFloat("Horizontal", inputDir.x);
        animator.SetFloat("Vertical", inputDir.y);
        animator.SetFloat("Speed", movement.sqrMagnitude);
    }

    private void FixedUpdate()
    {
        rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
    }
}
