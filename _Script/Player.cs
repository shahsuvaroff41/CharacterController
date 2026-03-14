using UnityEngine;

public class Player : MonoBehaviour
{
    [SerializeField] private PlayerChar playerChar;
    [SerializeField] private PlayerCam playerCam;
   [Space] [SerializeField] private CamSpring camSpring;
    private InputActPlayer _inputActPlayer;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        _inputActPlayer = new InputActPlayer();
        _inputActPlayer.Enable();

        playerChar.Initialize();
        playerCam.Initialize(playerChar.GetCamTarget());
        camSpring.Initialize();
    }

    private void OnDestroy()
    {
        _inputActPlayer.Dispose();
    }

    private void Update()
    {
        var deltaTime = Time.deltaTime;
        var input = _inputActPlayer.Player;

        // Get camera input and update its rotation
        var cameraInput = new CameraInput { Look = input.Look.ReadValue<Vector2>() };
        playerCam.UpdateRotation(cameraInput);
        // Get char input and update it
        var characterInput = new CharacterInput
        {
            Rotation = playerCam.transform.rotation,
            Move = input.Move.ReadValue<Vector2>(),
            Jump = input.Jump.WasPressedThisFrame(),
            JumpSustain = input.Jump.IsPressed(),
            Crouch = input.Crouch.WasPerformedThisFrame() ? CrouchInput.Toggle : CrouchInput.None
        };
        playerChar.UpdateInput(characterInput);
        playerChar.UpdateScale(deltaTime);
    }

    private void LateUpdate()
    {
        var deltaTime = Time.deltaTime;
        var camTarget = playerChar.GetCamTarget();
        playerCam.UpdatePosition(camTarget);
        camSpring.UpdateSpring(deltaTime, camTarget.up);
    }
}