using UnityEngine;

public class CamSpring : MonoBehaviour
{
    private Vector3 _springPosition;
    private Vector3 _springVelocity;
    [Min(0.01f)] [SerializeField] private float halfLife = 0.075f;
    [SerializeField] private float frequency = 18f;
    [SerializeField] private float angularDisplacement = 2f;

    public void Initialize()
    {
        _springPosition = transform.position;
        _springVelocity = Vector3.zero;
    }

    public void UpdateSpring(float deltaTime, Vector3 up)
    {
        Spring(ref _springPosition, ref _springVelocity, transform.position, halfLife, frequency, deltaTime);
        var localSpringPositon = _springPosition - transform.position;
        var springHeight = Vector3.Dot(localSpringPositon, up);
        transform.localEulerAngles = new Vector3(-springHeight * angularDisplacement, 0f, 0f);
    }

    // https://allenchou.net/2015/04/game-math-more-on-numeric-springing/
    private static void Spring(ref Vector3 current, ref Vector3 velocity, Vector3 target, float halfLife,
        float frequency, float timeStep)
    {
        var dampingRatio = -Mathf.Log(0.5f) / (frequency * halfLife);
        var f = 1.0f + 2.0f * timeStep * dampingRatio * frequency;
        var oo = frequency * frequency;
        var hoo = timeStep * oo;
        var hhoo = timeStep * hoo;
        var detInv = 1.0f / (f + hhoo);
        var detX = f * current + timeStep * velocity + hhoo * target;
        var detV = velocity + hoo * (target - current);
        current = detX * detInv;
        velocity = detV * detInv;
    }
}