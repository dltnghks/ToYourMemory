using UnityEngine;

[DisallowMultipleComponent]
public sealed class MovementDustVfx : MonoBehaviour
{
    [SerializeField] private ParticleSystem dustSystem;

    public bool IsEmitting => dustSystem != null && dustSystem.isEmitting;

    private void Awake()
    {
        StopAndClear();
    }

    private void OnDisable()
    {
        StopAndClear();
    }

    public void Configure(ParticleSystem nextDustSystem)
    {
        StopAndClear();
        dustSystem = nextDustSystem;
        StopAndClear();
    }

    public void SetMoving(bool isMoving)
    {
        if (dustSystem == null)
        {
            return;
        }

        if (isMoving && isActiveAndEnabled)
        {
            if (!dustSystem.isEmitting)
            {
                dustSystem.Play(true);
            }
        }
        else if (dustSystem.isEmitting)
        {
            dustSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    public void StopAndClear()
    {
        if (dustSystem != null)
        {
            dustSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
