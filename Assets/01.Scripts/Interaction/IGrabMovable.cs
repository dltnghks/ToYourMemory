using UnityEngine;

public enum GrabMoveMode
{
    Push,
    Pull
}

public interface IGrabMovable
{
    bool CanGrab(GameObject actor);
    Rigidbody GrabRigidbody { get; }
    void BeginGrab(GameObject actor, GrabMoveMode mode);
    void MoveGrabbed(Vector3 direction, float speed, GrabMoveMode mode);
    void EndGrab(GameObject actor);
}
