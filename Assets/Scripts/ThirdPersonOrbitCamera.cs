using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ThirdPersonOrbitCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float followHeight = 1.45f;
    [SerializeField] private float distance = 4.5f;
    [SerializeField] private float minimumDistance = 2.2f;
    [SerializeField] private float maximumDistance = 7f;
    [SerializeField] private float pitch = 12f;
    [SerializeField] private float minimumPitch = 5f;
    [SerializeField] private float maximumPitch = 65f;
    [SerializeField] private float mouseSensitivity = 0.13f;
    [SerializeField] private LayerMask obstructionMask = Physics.DefaultRaycastLayers;

    private float yaw;
    private bool cursorLocked;

    public Transform Target
    {
        get { return target; }
        set
        {
            target = value;
            if (target != null)
                yaw = target.eulerAngles.y;
        }
    }

    private void Start()
    {
        if (target == null)
        {
            ThirdPersonPlayerController player = FindAnyObjectByType<ThirdPersonPlayerController>();
            if (player != null)
                Target = player.transform;
        }

        if (target != null)
            yaw = target.eulerAngles.y;
        SetCursorLocked(true);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            SetCursorLocked(!cursorLocked);
        else if (!cursorLocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
            SetCursorLocked(true);

        if (mouse == null)
            return;

        if (cursorLocked)
        {
            Vector2 look = mouse.delta.ReadValue();
            yaw += look.x * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - look.y * mouseSensitivity, minimumPitch, maximumPitch);
        }

        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f)
            distance = Mathf.Clamp(distance - scroll * 0.01f, minimumDistance, maximumDistance);
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 focus = target.position + Vector3.up * followHeight;
        Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 backward = -(orbit * Vector3.forward);
        float safeDistance = distance;

        RaycastHit[] hits = Physics.SphereCastAll(focus, 0.2f, backward, distance, obstructionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTransform = hits[i].transform;
            if (hitTransform == target || hitTransform.IsChildOf(target) || hitTransform.root == target.root)
                continue;

            safeDistance = Mathf.Min(safeDistance, hits[i].distance - 0.12f);
        }

        transform.position = focus + backward * Mathf.Max(0.3f, safeDistance);
        transform.rotation = Quaternion.LookRotation(focus - transform.position, Vector3.up);
    }

    private void SetCursorLocked(bool locked)
    {
        cursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
