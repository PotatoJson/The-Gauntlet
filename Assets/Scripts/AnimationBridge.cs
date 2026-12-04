using UnityEngine;

public class AnimationBridge : MonoBehaviour
{
    private Animator _animator;
    private PlayerMovement _movement;
    private CharacterController _controller;
    private PlayerManager _stateManager;

    void Start()
    {
        _animator = GetComponentInChildren<Animator>();
        _movement = GetComponent<PlayerMovement>();
        _controller = GetComponent<CharacterController>();
        _stateManager = GetComponent<PlayerManager>();
    }

    void Update()
    {
        float moveX = 0f;
        float moveZ = 0f;

        // A disabled controller keeps reporting its last velocity, which would leave the player jogging on the spot,
        // and so does a disabled PlayerMovement (a cutscene has the player): neither is moving him, so he's standing.
        // PlayerMovement's Velocity covers the whole frame, stair snapping included; the controller's own velocity
        // only covers its last Move, which on stairs is just the step down.
        Vector3 velocity = _controller.enabled && _movement.enabled ? _movement.Velocity : Vector3.zero;

        if (_movement.isTargetLocked || _movement.Aiming || _movement.Guarding || _movement.Casting) // strafing: facing one way, moving any way
        {
            Vector3 localVelocity = transform.InverseTransformDirection(velocity);
            moveX = localVelocity.x / _movement.walkSpeed;
            moveZ = localVelocity.z / _movement.walkSpeed;
        }
        else
        {
            Vector3 horizontalVelocity = new Vector3(velocity.x, 0, velocity.z);

            moveZ = horizontalVelocity.magnitude / _movement.walkSpeed;
            
            moveX = 0f; 
        }

        _animator.SetFloat("MoveX", moveX, 0.1f, PlayerClock.deltaTime);
        _animator.SetFloat("MoveZ", moveZ, 0.1f, PlayerClock.deltaTime);
        
        float currentSpeed = velocity.magnitude;
        _animator.SetFloat("Speed", currentSpeed, 0.1f, PlayerClock.deltaTime);
        _animator.SetBool("IsGrounded", _controller.isGrounded);

        bool isFalling = !_controller.isGrounded && velocity.y < -2f && !_movement.IsRolling;
        _animator.SetBool("IsFalling", isFalling);

        
    }

    public void PlayAttack(string moveName){
        _animator.CrossFadeInFixedTime(moveName, 0.15f);
    }
    
    /// <param name="backward">A roll with no direction held goes backward: the forward roll played in reverse.</param>
    public void PlayRoll(bool backward = false) {
        _animator.CrossFadeInFixedTime(backward ? "RollBackward" : "Roll", 0.1f);
    }

    /// <summary>A quick step, from the direction it goes in his own terms (z forward, x right).</summary>
    public void PlayStep(Vector3 local)
    {
        string state = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? (local.x > 0f ? "Step_Right" : "Step_Left")
            : local.z < 0f ? "Step_Back" : "Step_Forward";
        _animator.CrossFadeInFixedTime(state, 0.04f, 0, 0f);
    }

    public void PlayBlock(float animPoint){
        _animator.Play("Standing Block", 1, animPoint);
    }

    public void StopBlock(){
        _animator.Play("EmptyState", 1, 0f);
    }

    public void BackToLocomotion(){
        _animator.CrossFadeInFixedTime("Locomotion", 0.25f); 
    }

    public void HitStopAnim(){
        _animator.speed = 0;
    }

    public void ResumeAnim(){
        _animator.speed = 1;
    }

    public void TriggerJump()
    {
        _animator.SetTrigger("Jump");
    }
}