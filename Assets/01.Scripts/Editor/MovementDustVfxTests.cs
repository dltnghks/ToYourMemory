using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class MovementDustVfxTests
{
    private GameObject objectRoot;
    private GameObject actorRoot;
    private float previousTimeScale;

    [SetUp]
    public void SetUp()
    {
        previousTimeScale = Time.timeScale;
        Time.timeScale = 1f;
        objectRoot = new GameObject("MovementDustTestObject");
        actorRoot = new GameObject("MovementDustTestActor");
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(objectRoot);
        Object.DestroyImmediate(actorRoot);
        Time.timeScale = previousTimeScale;
    }

    [Test]
    public void StopMoving_StopsEmissionButKeepsExistingParticles()
    {
        MovementDustVfx effect = AddDust(objectRoot, out ParticleSystem system);
        effect.SetMoving(true);
        system.Emit(2);

        effect.SetMoving(false);

        Assert.IsFalse(system.isEmitting);
        Assert.Greater(system.particleCount, 0);
    }

    [Test]
    public void StopAndClear_RemovesParticlesAndRepeatedStartReusesEmitter()
    {
        MovementDustVfx effect = AddDust(objectRoot, out ParticleSystem system);
        effect.SetMoving(true);
        system.Emit(2);
        effect.SetMoving(true);
        Assert.AreEqual(1, objectRoot.GetComponentsInChildren<ParticleSystem>().Length);

        effect.StopAndClear();
        Assert.IsFalse(system.isEmitting);
        Assert.AreEqual(0, system.particleCount);
        effect.SetMoving(true);
        Assert.IsTrue(system.isEmitting);
    }

    [Test]
    public void MoveRequestWithoutDisplacement_DoesNotEmitAtObjectOrActor()
    {
        AddDust(objectRoot, out ParticleSystem objectSystem);
        AddDust(actorRoot, out ParticleSystem actorSystem);
        Rigidbody body = objectRoot.AddComponent<Rigidbody>();
        body.useGravity = false;
        MovableObject movable = objectRoot.AddComponent<MovableObject>();
        Invoke(movable, "Awake");
        movable.BeginForwardInteraction(actorRoot, default);
        movable.MoveDuringForwardInteraction(Vector3.right, 1f, default);

        Invoke(movable, "FixedUpdate");

        Assert.IsFalse(objectSystem.isEmitting);
        Assert.IsFalse(actorSystem.isEmitting);
    }

    [Test]
    public void ActualMovement_EmitsAtBothAnchorsAndReleaseStopsBoth()
    {
        AddDust(objectRoot, out ParticleSystem objectSystem);
        AddDust(actorRoot, out ParticleSystem actorSystem);
        Rigidbody body = objectRoot.AddComponent<Rigidbody>();
        body.useGravity = false;
        MovableObject movable = objectRoot.AddComponent<MovableObject>();
        Invoke(movable, "Awake");
        movable.BeginForwardInteraction(actorRoot, default);
        body.position += Vector3.right * 0.1f;
        movable.MoveDuringForwardInteraction(Vector3.right, 1f, default);

        Invoke(movable, "FixedUpdate");

        Assert.IsTrue(objectSystem.isEmitting);
        Assert.IsTrue(actorSystem.isEmitting);
        movable.EndForwardInteraction(actorRoot);
        Assert.IsFalse(objectSystem.isEmitting);
        Assert.IsFalse(actorSystem.isEmitting);
    }

    private static MovementDustVfx AddDust(GameObject root, out ParticleSystem system)
    {
        GameObject emitter = new GameObject("Dust");
        emitter.transform.SetParent(root.transform, false);
        system = emitter.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 3f;
        MovementDustVfx effect = root.AddComponent<MovementDustVfx>();
        effect.Configure(system);
        return effect;
    }

    private static void Invoke(MovableObject target, string method)
    {
        typeof(MovableObject).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
