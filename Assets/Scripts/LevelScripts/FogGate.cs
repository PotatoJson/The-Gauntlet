using UnityEngine;

/// <summary>
/// A wall of fog the knight walks through to be carried somewhere else: the maze's way in (to a random start inside) and
/// way out (from wherever the maze put it, to the far side of the exit gate). The maze decides where it leads; a fog with
/// no maze (the one before the boss) just carries the knight to its destination.
/// </summary>
[RequireComponent(typeof(Collider))]
public class FogGate : MonoBehaviour
{
    [SerializeField] private WalledMaze maze;
    [Tooltip("The way out of the maze, not the way in.")]
    [SerializeField] private bool exit;
    [Tooltip("Where a fog with no maze sends the knight (he faces its forward).")]
    [SerializeField] private Transform destination;

    private bool _passing;

    public void Bind(WalledMaze owner, bool isExit)
    {
        maze = owner;
        exit = isExit;
    }

    private void Awake() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        if (maze != null) maze.PassFog(exit);
        else if (destination != null && !_passing) Pass(other.GetComponentInParent<PlayerHealth>());
    }

    private void Pass(PlayerHealth player)
    {
        if (player == null) return;
        _passing = true;
        PortalTwist.Play(() =>
        {
            player.TeleportTo(WalledMaze.Standing(destination.position), destination.eulerAngles.y);
            _passing = false;
        }, WalledMaze.FogGlow);
    }
}
