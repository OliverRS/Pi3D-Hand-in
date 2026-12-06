using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class ThirdPersonPlayerController : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Animator animator;
    [SerializeField] private float moveSpeed = 1.5f;
    [SerializeField] private float sprintSpeed = 3f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float gravity = -22f;
    [SerializeField] private float jumpHeight = 1.15f;

    private CharacterController characterController;
    private float verticalSpeed;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Vector2 input = ReadMovement(keyboard);
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        Vector3 forward = cameraTransform != null ? cameraTransform.forward : transform.forward;
        Vector3 right = cameraTransform != null ? cameraTransform.right : transform.right;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        right = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
        Vector3 movement = forward * input.y + right * input.x;
        if (movement.sqrMagnitude > 1f)
            movement.Normalize();

        if (characterController.isGrounded)
        {
            if (verticalSpeed < 0f)
                verticalSpeed = -2f;

            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        verticalSpeed += gravity * Time.deltaTime;

        if (movement.sqrMagnitude > 0.001f)
        {
            Quaternion facing = Quaternion.LookRotation(movement, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
        }

        float speed = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
            ? sprintSpeed
            : moveSpeed;
        characterController.Move((movement * speed + Vector3.up * verticalSpeed) * Time.deltaTime);

        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetFloat("MoveSpeed", movement.magnitude * speed / moveSpeed, 0.12f, Time.deltaTime);
    }

    private static Vector2 ReadMovement(Keyboard keyboard)
    {
        if (keyboard == null)
            return Vector2.zero;

        float x = 0f;
        float y = 0f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;
        return new Vector2(x, y);
    }
}
