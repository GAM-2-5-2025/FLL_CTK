using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Assign your Input Actions asset here")]
    [SerializeField] private InputActionAsset actions;

    [Header("Names must match your Input Actions")]
    [SerializeField] private string actionMapName = "Player";
    [SerializeField] private string moveActionName = "Move";
    [SerializeField] private string interactActionName = "Interact";

    public float moveSpeed = 5f;

    public Rigidbody2D rb;
    public Animator animator;

    public event Action InteractPressed;

    private InputAction moveAction;
    private InputAction interactAction;

    private Vector2 movement, inputDir;

    private void Awake()
    {
        var map = actions.FindActionMap(actionMapName, true);
        moveAction = map.FindAction(moveActionName, true);
        interactAction = map.FindAction(interactActionName, true);
    }

    private void OnEnable()
    {
        // Enable cijeli map (ili barem akcije)
        var map = moveAction.actionMap;
        map.Enable();

        interactAction.performed += OnInteractPerformed;
    }

    private void OnDisable()
    {
        interactAction.performed -= OnInteractPerformed;

        var map = moveAction.actionMap;
        map.Disable();
    }

    private void OnInteractPerformed(InputAction.CallbackContext ctx)
    {
        InteractPressed?.Invoke();
    }

    void Update()
    {
        if (!Application.isPlaying) return;

        inputDir = moveAction.ReadValue<Vector2>();
        movement = inputDir;

        if (animator != null)
        {
            animator.SetFloat("Horizontal", inputDir.x);
            animator.SetFloat("Vertical", inputDir.y);
            animator.SetFloat("Speed", movement.sqrMagnitude);
        }
    }

    private void FixedUpdate()
    {
        if (rb != null)
            rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
    }
}
