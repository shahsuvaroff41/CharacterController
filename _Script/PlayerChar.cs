using KinematicCharacterController;
using UnityEngine;

public struct CharacterInput
{
    public Quaternion Rotation;
    public Vector2 Move;
    public bool Jump;
    public bool JumpSustain;
    public CrouchInput Crouch;
}

public enum CrouchInput
{
    Toggle,
    None
}

public enum Stance
{
    Stand,
    Crouch
}

public class PlayerChar : MonoBehaviour, ICharacterController
{
    [SerializeField] private KinematicCharacterMotor motor;
    [SerializeField] private Transform camTarget;
    [SerializeField] private Transform root;
    [Space] [SerializeField] private float walkSpeed = 20f;
    [SerializeField] private float crouchSpeed = 10f;
    [Space] [SerializeField] private float airSpeed = 15f;
    [SerializeField] private float airAcceleration = 60f;
    [Space] [SerializeField] private float jumpSpeed = 30f;
    [SerializeField] private float beforeJumpTime = 0.2f;
    [SerializeField] private float gravityLow = 0.5f;
    [SerializeField] private float gravity = -90f;
    [Space] [SerializeField] private float standHeight = 2f;
    [SerializeField] private float crouchHeight = 1f;
    [SerializeField] private float pace = 15f;
    [SerializeField] private float walkResponse = 30f;
    [SerializeField] private float crouchResponse = 20f;
    [Range(0f, 1f)] [SerializeField] private float camHeightStand = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float camHeightCrouch = 0.7f;
    private Stance _stance;

    private Quaternion _requestedRotation;
    private Vector3 _requestedMovement;

    private bool _requestedJump;
    private bool _requestedSustainedJump;
    [SerializeField] private bool _requestedCrouch;
    private float _timeSinceUngrounded;
    private float _timeSinceJump;
    private bool _ungrpundedDueToJump;

    public void Initialize()
    {
        motor.CharacterController = this;
        _stance = Stance.Stand;
    }

    public void UpdateScale(float deltaTime)
    {
        var currentHeight = motor.Capsule.height;
        var normalizedHeight = currentHeight / standHeight;
        var cameraTargetHeight = currentHeight *
                                 (
                                     _stance is Stance.Stand
                                         ? camHeightStand
                                         : camHeightCrouch
                                 );
        var rootTargetScale = new Vector3(1f, normalizedHeight, 1f);
        camTarget.localPosition = Vector3.Lerp
        (
            camTarget.localPosition,
            new Vector3(0f, cameraTargetHeight, 0f),
            1f - Mathf.Exp(-pace * deltaTime)
        );

        root.localScale = Vector3.Lerp
        (
            root.localScale,
            rootTargetScale,
            1f - Mathf.Exp(-pace * deltaTime)
        );
    }

    public void UpdateInput(CharacterInput input)
    {
        _requestedRotation = input.Rotation;
        _requestedMovement = new Vector3(input.Move.x, 0, input.Move.y);

        // Normalizing - preventing unwanted increase of speed **diagonal**
        _requestedMovement = Vector3.ClampMagnitude(_requestedMovement, 1f);

        // Orient the input - it is relative to the direction the player is facing
        _requestedMovement = input.Rotation * _requestedMovement; //**************
        var wasrequestingJump = _requestedJump;
        _requestedJump = _requestedJump || input.Jump;
        if (_requestedJump && !wasrequestingJump)
            _timeSinceJump = 0f;
        _requestedSustainedJump = input.JumpSustain;
        _requestedCrouch = input.Crouch switch
        {
            CrouchInput.None => _requestedCrouch,
            // let standing - only if head will not touch the object above
            CrouchInput.Toggle => _requestedCrouch && HeadWillTouch() || !_requestedCrouch,
            // CrouchInput.Toggle => HeadWillTouch() ? _requestedCrouch : !_requestedCrouch,

            _ => _requestedCrouch
        };
    }


    public Transform GetCamTarget() => camTarget;


    private bool HeadWillTouch()
    {
        return Physics.SphereCast(root.position, 0.1f, Vector3.up, out _, 1.5f);
    }

    public void UpdateRotation(ref Quaternion currentRotation, float deltaTime)
    {
        /*     Update the character's rotation to face in the same direction as the
               requested rotation (camera rotation).
               We don't want the character to pitch up and down, so the direction the character
               looks should always be flattened.
               This is done by projecting a vector pointing in the same direction that
               the player is looking onto a flat ground plane.                                                   */

        var forward = Vector3.ProjectOnPlane
        (
            _requestedRotation * Vector3.forward,
            motor.CharacterUp
        );

        currentRotation = Quaternion.LookRotation(forward, motor.CharacterUp);
    }

    public void UpdateVelocity(ref Vector3 currentVelocity, float deltaTime)
    {
        if (motor.GroundingStatus.IsStableOnGround) // GroundCheck
        {
            _timeSinceUngrounded = 0f;
            _ungrpundedDueToJump = false;
            var groundedMovement = motor.GetDirectionTangentToSurface
            (
                direction: _requestedMovement,
                surfaceNormal: motor.GroundingStatus.GroundNormal
            ) * _requestedMovement.magnitude;
            var speed = _stance is Stance.Stand ? walkSpeed : crouchSpeed;
            var response = _stance is Stance.Stand ? walkResponse : crouchResponse;

            var targetVelocity = groundedMovement * speed;
            currentVelocity = Vector3.Slerp(
                currentVelocity,
                targetVelocity,
                1f - Mathf.Exp(-response * deltaTime)
            );
        }
        else
        {
            _timeSinceUngrounded += deltaTime;
            // Move********************************************************************
            if (_requestedMovement.sqrMagnitude > 0f)
            {
                // Requested movement projected onto movement plane. (magnitude preserved)
                var planarMovement = Vector3.ProjectOnPlane
                (
                    vector: _requestedMovement,
                    planeNormal: motor.CharacterUp
                ) * _requestedMovement.magnitude;

                // Current velocity on movement plane
                var currentPlanarVelocity = Vector3.ProjectOnPlane
                (
                    vector: currentVelocity,
                    planeNormal: motor.CharacterUp
                );

                // Calculate movement force
                var movementForce = planarMovement * (airAcceleration * deltaTime);

                // Add it to the current planar velocity for a target velocity
                var targetPlanarVelocity = currentPlanarVelocity + movementForce;

                // Limit target velocity to air speed
                targetPlanarVelocity = Vector3.ClampMagnitude(targetPlanarVelocity, airSpeed);

                // Steer towards current velocity
                currentVelocity += targetPlanarVelocity - currentPlanarVelocity;

                // TO DO - if needed Prevent air-climbing ********************************************
            }

            // Gravity************************************************************************
            var effectiveGravity = gravity;
            var verticalSpeed = Vector3.Dot(currentVelocity, motor.CharacterUp);
            if (_requestedSustainedJump && verticalSpeed > 0f)
            {
                effectiveGravity *= gravityLow;
            }

            currentVelocity += motor.CharacterUp * (effectiveGravity * deltaTime); // Apply Gravity 
        }

        if (!_requestedJump) return;
        var grounded = motor.GroundingStatus.IsStableOnGround;
        var canJumpBeforeHand =
            _timeSinceUngrounded < beforeJumpTime && !_ungrpundedDueToJump; //short amount of time 0.2 second
        _requestedJump = false;

        if (grounded || canJumpBeforeHand)
        {
            //print("JUMP");
            motor.ForceUnground(time: 0.1f);
            _ungrpundedDueToJump = true;
            // Set minimum vertical speed to the jump speed.
            var currentVerticalSpeed = Vector3.Dot(currentVelocity, motor.CharacterUp);
            var targetVerticalSpeed = Mathf.Max(currentVerticalSpeed, jumpSpeed);
            // Add the difference in current and target vertical speed to the character's velocity.
            currentVelocity += motor.CharacterUp * (targetVerticalSpeed - currentVerticalSpeed);
        }
        else
        {
            _timeSinceJump += deltaTime;
            var canJumpLater = _timeSinceJump < beforeJumpTime;
            _requestedJump = canJumpLater;
        }
    }

    public void BeforeCharacterUpdate(float deltaTime) //********************************
    {
        if (!_requestedCrouch || _stance != Stance.Stand) return;
        _stance = Stance.Crouch;
        motor.SetCapsuleDimensions(
            radius: motor.Capsule.radius,
            height: crouchHeight,
            yOffset: crouchHeight * 0.5f
        );
    }

    public void AfterCharacterUpdate(float deltaTime) //***********************************
    {
        if (_requestedCrouch || _stance == Stance.Stand) return;

        _stance = Stance.Stand;
        motor.SetCapsuleDimensions(
            radius: motor.Capsule.radius,
            height: standHeight,
            yOffset: standHeight * 0.5f
        );
    }

    public void PostGroundingUpdate(float deltaTime)
    {
    }

    public bool IsColliderValidForCollisions(Collider coll)
    {
        return true;
    }

    public void OnGroundHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint,
        ref HitStabilityReport hitStabilityReport)
    {
    }

    public void OnMovementHit(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint,
        ref HitStabilityReport hitStabilityReport)
    {
    }

    public void ProcessHitStabilityReport(Collider hitCollider, Vector3 hitNormal, Vector3 hitPoint,
        Vector3 atCharacterPosition,
        Quaternion atCharacterRotation, ref HitStabilityReport hitStabilityReport)
    {
    }

    public void OnDiscreteCollisionDetected(Collider hitCollider)
    {
    }
}