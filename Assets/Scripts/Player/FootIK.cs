using UnityEngine;

/// <summary>
/// Puts the knight's feet on the ground under them, and lowers his hips to match, so on a slope, a step or a lump of
/// terrain he stands on it instead of hovering where his capsule stops. On flat ground it changes nothing. Needs IK Pass
/// on the animator's base layer; sits on the model, beside its Animator.
/// </summary>
[RequireComponent(typeof(Animator))]
public class FootIK : MonoBehaviour
{
    [Tooltip("What counts as ground under a foot.")]
    [SerializeField] private LayerMask ground = ~0;
    [Tooltip("Furthest a foot is pulled up or down to meet the ground, in metres.")]
    [SerializeField] private float reach = 0.5f;
    [Tooltip("How quickly the hips follow the ground (and the feet let go in the air).")]
    [SerializeField] private float follow = 10f;

    private static readonly int Grounded = Animator.StringToHash("IsGrounded");
    private Animator _animator;
    private float _hips, _weight;

    private void Awake() => _animator = GetComponent<Animator>();

    private void OnAnimatorIK(int layer)
    {
        if (layer != 0) return;
        bool onGround = _animator.GetBool(Grounded);
        _weight = Mathf.MoveTowards(_weight, onGround ? 1f : 0f, follow * Time.deltaTime);

        float floor = transform.position.y; // the model stands its feet here
        bool left = Probe(AvatarIKGoal.LeftFoot, floor, out float leftOff, out Quaternion leftTurn);
        bool right = Probe(AvatarIKGoal.RightFoot, floor, out float rightOff, out Quaternion rightTurn);

        // The hips drop to the lower foot's ground (never rise: the capsule already keeps him off the higher one).
        float drop = Mathf.Min(left ? leftOff : 0f, right ? rightOff : 0f, 0f) * _weight;
        _hips = Mathf.Lerp(_hips, drop, follow * Time.deltaTime);
        _animator.bodyPosition += Vector3.up * _hips;

        Place(AvatarIKGoal.LeftFoot, left, leftOff, leftTurn);
        Place(AvatarIKGoal.RightFoot, right, rightOff, rightTurn);
    }

    // How far the ground under a foot is from where the animation thinks the floor is, and how to tilt the foot to it.
    private bool Probe(AvatarIKGoal foot, float floor, out float offset, out Quaternion turn)
    {
        Vector3 at = _animator.GetIKPosition(foot);
        offset = 0f;
        turn = Quaternion.identity;
        if (!Physics.Raycast(at + Vector3.up * reach, Vector3.down, out RaycastHit hit, reach * 2f + 0.3f, ground,
                QueryTriggerInteraction.Ignore))
            return false;
        offset = Mathf.Clamp(hit.point.y - floor, -reach, reach);
        turn = Quaternion.FromToRotation(Vector3.up, hit.normal);
        return true;
    }

    private void Place(AvatarIKGoal foot, bool found, float offset, Quaternion turn)
    {
        float w = found ? _weight : 0f;
        _animator.SetIKPositionWeight(foot, w);
        _animator.SetIKRotationWeight(foot, w);
        if (w <= 0f) return;
        // The step keeps its own lift; only the ground under it moves.
        _animator.SetIKPosition(foot, _animator.GetIKPosition(foot) + Vector3.up * offset);
        _animator.SetIKRotation(foot, turn * _animator.GetIKRotation(foot));
    }
}
