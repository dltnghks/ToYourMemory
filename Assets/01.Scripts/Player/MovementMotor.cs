using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Collision-constrained kinematic movement shared by characters and held props.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class MovementMotor : MonoBehaviour
{
    private const int MaxIterations = 5;
    [SerializeField, Min(0f)] private float maxStepHeight = 0.06f;
    [SerializeField, Range(0f, 85f)] private float slopeLimit = 45f;
    [SerializeField, Min(0.0001f)] private float skinWidth = 0.002f;
    [SerializeField, Min(0.001f)] private float groundSnapDistance = 0.015f;
    [SerializeField] private LayerMask groundLayers = 1;
    [SerializeField] private LayerMask collisionLayers = ~0;
    private readonly RaycastHit[] hits = new RaycastHit[96];
    private readonly Collider[] overlaps = new Collider[96];
    private Shape[] shapes = new Shape[0];
    private Rigidbody body;
    private CharacterController sourceCharacter;
    private CapsuleCollider characterCapsule;
    private bool savedKinematic;
    private bool savedGravity;
    private RigidbodyInterpolation savedInterpolation;
    private Vector3 verticalMotion;
    private Vector3 slideVelocity;
    private Vector3 groundNormal = Vector3.up;
    private Vector3 lastPhysicsPosition;
    private bool steppedLastTick;

    private struct Shape
    {
        public Collider collider;
        public Vector3 center;
        public Vector3 localPosition;
        public Quaternion rotation;
        public Vector3 extents;
        public Vector3 axis;
        public float radius;
        public float halfSegment;
        public int kind;
    }

    private struct Plan
    {
        public Vector3 position;
        public Vector3 normal;
        public bool grounded;
        public bool stepped;
        public bool ceiling;
    }

    public bool Controlled { get; private set; }
    public bool Suspended { get; private set; }
    public MovementMotor Partner { get; private set; }
    public Rigidbody Body => body;
    public Vector3 Position => body != null ? body.position : transform.position;
    public Quaternion Rotation => body != null ? body.rotation : transform.rotation;
    public Vector3 Velocity { get; private set; }
    public bool Grounded { get; private set; }
    public bool IsSliding { get; private set; }
    public bool IsJumping { get; private set; }
    public Vector3 SlideVelocity => slideVelocity;
    public float VerticalVelocity => verticalMotion.y;
    public float Gravity { get; set; } = -9.81f;
    public float TerminalVelocity { get; set; } = 53f;
    public float SlideGravityMultiplier { get; set; } = 1f;
    public float MaxSlideSpeed { get; set; } = 2f;
    public float FootSupportRadius { get; set; }
    public float MaxControlledSpeed { get; set; } = float.PositiveInfinity;
    public float MaxStepHeight { get => maxStepHeight; set => maxStepHeight = Mathf.Max(0f, value); }
    public float SlopeLimit { get => slopeLimit; set => slopeLimit = Mathf.Clamp(value, 0f, 85f); }
    public float SkinWidth { get => skinWidth; set => skinWidth = Mathf.Max(0.0001f, value); }
    public LayerMask GroundLayers { get => groundLayers; set => groundLayers = value; }
    public Vector3 CapsuleCenter => sourceCharacter != null ? sourceCharacter.center : characterCapsule != null ? characterCapsule.center : Vector3.zero;
    public float CapsuleRadius => sourceCharacter != null ? sourceCharacter.radius : characterCapsule != null ? characterCapsule.radius : 0f;
    public float CapsuleHeight => sourceCharacter != null ? sourceCharacter.height : characterCapsule != null ? characterCapsule.height : 0f;
    public Bounds Bounds => GetBounds(Position);
    private PhysicsScene World => gameObject.scene.GetPhysicsScene();

    private void Awake()
    {
        InitializeBody();
    }

    public void InitializeCharacter(CharacterController source)
    {
        sourceCharacter = source;
        source.enabled = false;
        characterCapsule = GetComponent<CapsuleCollider>();
        if (characterCapsule == null)
        {
            characterCapsule = gameObject.AddComponent<CapsuleCollider>();
        }
        characterCapsule.center = source.center;
        characterCapsule.radius = source.radius;
        characterCapsule.height = source.height;
        characterCapsule.direction = 1;
        characterCapsule.isTrigger = false;
        characterCapsule.enabled = true;
        SlopeLimit = source.slopeLimit;
        SkinWidth = Mathf.Clamp(source.skinWidth, 0.001f, 0.01f);
        InitializeBody();
        BeginControl();
    }

    public void InitializeBody()
    {
        body = GetComponent<Rigidbody>();
        List<Shape> cache = new List<Shape>();
        foreach (Collider collider in GetComponentsInChildren<Collider>(true))
        {
            if (!collider.enabled || collider.isTrigger || collider is CharacterController ||
                collider.attachedRigidbody != body)
            {
                continue;
            }
            Shape shape = new Shape { collider = collider,
                localPosition = transform.InverseTransformPoint(collider.transform.position),
                rotation = Quaternion.Inverse(transform.rotation) * collider.transform.rotation };
            Vector3 scale = collider.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            if (collider is BoxCollider box)
            {
                shape.kind = 0;
                shape.center = transform.InverseTransformPoint(box.transform.TransformPoint(box.center));
                shape.extents = Vector3.Scale(box.size * 0.5f, scale);
            }
            else if (collider is CapsuleCollider capsule)
            {
                shape.kind = 1;
                shape.center = transform.InverseTransformPoint(capsule.transform.TransformPoint(capsule.center));
                shape.axis = capsule.direction == 0 ? Vector3.right : capsule.direction == 1 ? Vector3.up : Vector3.forward;
                float heightScale = scale[capsule.direction];
                float radiusScale = Mathf.Max(scale[(capsule.direction + 1) % 3], scale[(capsule.direction + 2) % 3]);
                shape.radius = capsule.radius * radiusScale;
                shape.halfSegment = Mathf.Max(0f, capsule.height * heightScale * 0.5f - shape.radius);
            }
            else if (collider is SphereCollider sphere)
            {
                shape.kind = 2;
                shape.center = transform.InverseTransformPoint(sphere.transform.TransformPoint(sphere.center));
                shape.radius = sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
            }
            else if (collider is MeshCollider mesh && mesh.convex && mesh.sharedMesh != null)
            {
                shape.kind = 0;
                shape.center = transform.InverseTransformPoint(mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center));
                shape.extents = Vector3.Scale(mesh.sharedMesh.bounds.extents, scale);
            }
            else
            {
                continue;
            }
            cache.Add(shape);
        }
        shapes = cache.ToArray();
    }

    public void BeginControl()
    {
        if (Controlled)
        {
            return;
        }
        InitializeBody();
        savedKinematic = body.isKinematic;
        savedGravity = body.useGravity;
        savedInterpolation = body.interpolation;
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        Controlled = true;
        Suspended = false;
        ResetMotion();
        RefreshGround();
    }

    public void EndControl()
    {
        ClearPartner();
        if (!Controlled || body == null)
        {
            return;
        }
        float fallingSpeed = Grounded ? 0f : Mathf.Min(0f, verticalMotion.y);
        Controlled = false;
        body.isKinematic = savedKinematic;
        body.useGravity = savedGravity;
        body.interpolation = savedInterpolation;
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.up * fallingSpeed;
            body.angularVelocity = Vector3.zero;
        }
        ResetMotion();
    }

    public void SetPartner(MovementMotor other)
    {
        if (Partner == other)
        {
            return;
        }
        ClearPartner();
        if (other != null && other != this)
        {
            other.ClearPartner();
            Partner = other;
            other.Partner = this;
        }
    }

    public void ClearPartner()
    {
        MovementMotor previous = Partner;
        Partner = null;
        if (previous != null && previous.Partner == this)
        {
            previous.Partner = null;
        }
    }

    public void SetSuspended(bool suspended)
    {
        Suspended = suspended;
        if (suspended)
        {
            ResetMotion();
        }
    }

    public void ResetMotion()
    {
        verticalMotion = Vector3.zero;
        slideVelocity = Vector3.zero;
        Velocity = Vector3.zero;
        IsSliding = false;
        IsJumping = false;
        steppedLastTick = false;
        lastPhysicsPosition = Position;
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        if (body == null)
        {
            InitializeBody();
        }
        body.position = position;
        body.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
        ResetMotion();
        RefreshGround();
    }

    public void SetRotation(Quaternion rotation)
    {
        body.rotation = rotation;
    }

    public void Launch(float speed)
    {
        verticalMotion = Vector3.up * speed;
        slideVelocity = Vector3.zero;
        IsSliding = false;
        Grounded = false;
        IsJumping = true;
        steppedLastTick = false;
    }

    public void RefreshGround()
    {
        Grounded = verticalMotion.y <= 0f && FindSupport(Position, groundSnapDistance + SkinWidth,
            out _, out groundNormal);
    }

    public void Step(Vector3 horizontalVelocity, float deltaTime)
    {
        if (!Controlled || Suspended || deltaTime <= 0f || shapes.Length == 0)
        {
            return;
        }
        horizontalVelocity.y = 0f;
        float maximumSpeed = MaxControlledSpeed;
        MovementMotor other = Partner;
        if (other != null && other.Controlled && !other.Suspended)
        {
            maximumSpeed = Mathf.Min(maximumSpeed, other.MaxControlledSpeed);
        }
        else
        {
            other = null;
        }
        horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, Mathf.Max(0f, maximumSpeed));
        Prepare(deltaTime);
        other?.Prepare(deltaTime);
        if (other != null && !Grounded && !other.Grounded)
        {
            Vector3 sharedSlide = IsSliding ? slideVelocity : other.slideVelocity;
            horizontalVelocity += Vector3.ProjectOnPlane(sharedSlide, Vector3.up);
        }
        Vector3 start = Position;
        Vector3 otherStart = other != null ? other.Position : Vector3.zero;
        Plan plan = Solve(start, horizontalVelocity, deltaTime, other == null);
        Plan otherPlan = other != null ? other.Solve(otherStart, horizontalVelocity, deltaTime, false) : default;
        if (other != null && horizontalVelocity.sqrMagnitude > 0.000001f)
        {
            Vector3 direction = horizontalVelocity.normalized;
            float distance = horizontalVelocity.magnitude * deltaTime;
            for (int i = 0; i < 3; i++)
            {
                float allowed = Mathf.Clamp01(Mathf.Min(Vector3.Dot(plan.position - start, direction),
                    Vector3.Dot(otherPlan.position - otherStart, direction)) / distance);
                if (allowed >= 0.999f)
                {
                    break;
                }
                horizontalVelocity *= allowed;
                distance = Mathf.Max(0.000001f, horizontalVelocity.magnitude * deltaTime);
                plan = Solve(start, horizontalVelocity, deltaTime, false);
                otherPlan = other.Solve(otherStart, horizontalVelocity, deltaTime, false);
            }
        }
        Commit(plan);
        if (other != null)
        {
            other.Commit(otherPlan);
        }
    }

    private void Prepare(float deltaTime)
    {
        if (sourceCharacter != null)
        {
            sourceCharacter.enabled = false;
        }
        Velocity = (Position - lastPhysicsPosition) / deltaTime;
        lastPhysicsPosition = Position;
        RefreshGround();
        if (Grounded)
        {
            IsJumping = false;
            IsSliding = false;
            slideVelocity = Vector3.zero;
            verticalMotion = Vector3.up * -2f;
        }
        else if (verticalMotion.y <= 0f && Sweep(Position + Vector3.up * 0.02f, Vector3.down, 0.04f,
            out RaycastHit surface) && surface.normal.y > 0.01f && surface.normal.y < 0.999f)
        {
            if (!IsSliding)
            {
                slideVelocity = Vector3.zero;
            }
            IsSliding = true;
            slideVelocity = Vector3.ProjectOnPlane(slideVelocity + Vector3.up * Gravity * SlideGravityMultiplier * deltaTime,
                surface.normal);
            slideVelocity = Vector3.ClampMagnitude(slideVelocity, MaxSlideSpeed);
            verticalMotion = Vector3.zero;
        }
        else
        {
            if (IsSliding)
            {
                verticalMotion.y = Mathf.Min(verticalMotion.y, slideVelocity.y);
            }
            IsSliding = false;
            slideVelocity = Vector3.zero;
        }
        if (!IsSliding)
        {
            verticalMotion.y = Mathf.Max(verticalMotion.y + Gravity * deltaTime, -Mathf.Abs(TerminalVelocity));
        }
    }

    private Plan Solve(Vector3 start, Vector3 velocity, float deltaTime, bool slideAlongWalls)
    {
        Vector3 position = Depenetrate(start);
        Vector3 horizontal = velocity * deltaTime;
        bool stepped = false;
        if (horizontal.sqrMagnitude > 0.00000001f && verticalMotion.y <= 0f && (Grounded || steppedLastTick) &&
            Sweep(position, horizontal.normalized, horizontal.magnitude + SkinWidth, out RaycastHit obstruction))
        {
            stepped = TryStep(position, horizontal, obstruction, out Vector3 steppedPosition);
            if (stepped)
            {
                position = steppedPosition;
            }
        }
        if (!stepped)
        {
            if (Grounded && groundNormal.y > 0.01f)
            {
                horizontal.y = -(groundNormal.x * horizontal.x + groundNormal.z * horizontal.z) / groundNormal.y;
            }
            position = SweepMove(position, horizontal, slideAlongWalls, out _);
        }
        Vector3 gravityMove = (IsSliding ? slideVelocity : verticalMotion) * deltaTime;
        if (!slideAlongWalls)
        {
            // Held bodies share all horizontal motion, including sliding. Each body's
            // gravity still resolves its own height without separating the pair.
            gravityMove.x = 0f;
            gravityMove.z = 0f;
        }
        // Ground adhesion must not push a rounded capsule backward at a step edge.
        position = SweepMove(position, gravityMove, !Grounded && slideAlongWalls, out bool ceiling);
        float supportHeight = 0f;
        Vector3 normal = Vector3.up;
        bool grounded = verticalMotion.y <= 0f && FindSupport(position, groundSnapDistance + SkinWidth,
            out supportHeight, out normal);
        if (grounded)
        {
            float adjustment = supportHeight + SkinWidth - GetBounds(position).min.y;
            if (Mathf.Abs(adjustment) <= groundSnapDistance + SkinWidth * 2f &&
                (adjustment <= 0f || !Sweep(position, Vector3.up, adjustment, out _)))
            {
                position.y += adjustment;
            }
        }
        return new Plan { position = position, grounded = grounded || stepped, normal = grounded ? normal : Vector3.up,
            stepped = stepped, ceiling = ceiling };
    }

    private bool TryStep(Vector3 position, Vector3 horizontal, RaycastHit obstruction, out Vector3 result)
    {
        result = position;
        if (maxStepHeight <= 0f)
        {
            return false;
        }
        Vector3 direction = horizontal.normalized;
        float bottom = GetBounds(position).min.y;
        Vector3 origin = obstruction.point + direction * (SkinWidth + 0.01f);
        origin.y = bottom + maxStepHeight + 0.02f;
        if (!RaySupport(origin, maxStepHeight + 0.03f, out RaycastHit top))
        {
            return false;
        }
        float rise = top.point.y + SkinWidth - bottom;
        if (rise <= SkinWidth || rise > maxStepHeight + SkinWidth ||
            Sweep(position, Vector3.up, rise, out _))
        {
            return false;
        }
        Vector3 raised = position + Vector3.up * rise;
        if (!IsClear(raised) || Sweep(raised, direction, horizontal.magnitude, out _))
        {
            return false;
        }
        Vector3 candidate = raised + horizontal;
        if (!Sweep(candidate + Vector3.up * SkinWidth, Vector3.down, rise + groundSnapDistance,
            out RaycastHit landing) || (landing.normal.y < Mathf.Cos(slopeLimit * Mathf.Deg2Rad) &&
            landing.collider != top.collider))
        {
            return false;
        }
        candidate.y += SkinWidth - Mathf.Max(0f, landing.distance - SkinWidth);
        if (!IsClear(candidate))
        {
            return false;
        }
        result = candidate;
        return true;
    }

    private Vector3 SweepMove(Vector3 position, Vector3 displacement, bool slide, out bool ceiling)
    {
        ceiling = false;
        for (int iteration = 0; iteration < MaxIterations && displacement.sqrMagnitude > 0.000000001f; iteration++)
        {
            float length = displacement.magnitude;
            if (!Sweep(position, displacement / length, length + SkinWidth, out RaycastHit hit))
            {
                position += displacement;
                break;
            }
            float travel = Mathf.Clamp(hit.distance - SkinWidth, 0f, length);
            position += displacement / length * travel;
            if (hit.normal.y < -0.5f && displacement.y > 0f)
            {
                ceiling = true;
            }
            if (!slide)
            {
                break;
            }
            Vector3 remainder = displacement * (1f - travel / length);
            Vector3 projected = Vector3.ProjectOnPlane(remainder, hit.normal);
            if (hit.normal.y < Mathf.Cos(slopeLimit * Mathf.Deg2Rad) && projected.y > remainder.y)
            {
                projected.y = Mathf.Min(0f, remainder.y);
            }
            if ((projected - displacement).sqrMagnitude < 0.000000001f)
            {
                break;
            }
            displacement = projected;
        }
        return position;
    }

    private void Commit(Plan plan)
    {
        body.MovePosition(plan.position);
        Grounded = plan.grounded;
        groundNormal = plan.normal;
        steppedLastTick = plan.stepped;
        if (plan.ceiling && verticalMotion.y > 0f)
        {
            verticalMotion.y = 0f;
        }
        if (Grounded)
        {
            verticalMotion.y = -2f;
            IsJumping = false;
            IsSliding = false;
            slideVelocity = Vector3.zero;
        }
    }

    private bool Ignore(Collider collider)
    {
        return collider == null || !collider.enabled || collider.isTrigger || collider.transform.IsChildOf(transform) ||
            (collisionLayers.value & (1 << collider.gameObject.layer)) == 0 ||
            Physics.GetIgnoreLayerCollision(gameObject.layer, collider.gameObject.layer) ||
            (Partner != null && collider.transform.IsChildOf(Partner.transform));
    }

    private Vector3 Center(Shape shape, Vector3 position)
    {
        return position + Rotation * Vector3.Scale(shape.center, transform.lossyScale);
    }

    private bool Sweep(Vector3 position, Vector3 direction, float distance, out RaycastHit best)
    {
        best = default;
        float closest = float.PositiveInfinity;
        foreach (Shape shape in shapes)
        {
            if (!shape.collider.enabled || !shape.collider.gameObject.activeInHierarchy)
            {
                continue;
            }
            Vector3 center = Center(shape, position);
            Quaternion rotation = Rotation * shape.rotation;
            // Boxes need a skin inset for coplanar floor casts. Curved shapes retain
            // their profile to avoid corner penetration that separates a held pair.
            float tolerance = shape.kind == 0 ? SkinWidth : Mathf.Min(SkinWidth * 0.1f, 0.0005f);
            int count;
            if (shape.kind == 0)
            {
                Vector3 extents = Vector3.Max(shape.extents - Vector3.one * tolerance, Vector3.one * 0.0001f);
                count = World.BoxCast(center, extents, direction, hits, rotation, distance,
                    collisionLayers, QueryTriggerInteraction.Ignore);
            }
            else if (shape.kind == 1)
            {
                Vector3 axis = rotation * shape.axis * shape.halfSegment;
                count = World.CapsuleCast(center - axis, center + axis, Mathf.Max(0.0001f, shape.radius - tolerance),
                    direction, hits, distance, collisionLayers, QueryTriggerInteraction.Ignore);
            }
            else
            {
                count = World.SphereCast(center, Mathf.Max(0.0001f, shape.radius - tolerance), direction, hits,
                    distance, collisionLayers, QueryTriggerInteraction.Ignore);
            }
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (!Ignore(hit.collider) && Vector3.Dot(hit.normal, direction) < -0.0001f && hit.distance < closest)
                {
                    closest = hit.distance;
                    best = hit;
                }
            }
        }
        return closest < float.PositiveInfinity;
    }

    private Bounds ShapeBounds(Shape shape, Vector3 position)
    {
        Vector3 extents;
        Quaternion rotation = Rotation * shape.rotation;
        if (shape.kind == 0)
        {
            Vector3 x = rotation * Vector3.right * shape.extents.x;
            Vector3 y = rotation * Vector3.up * shape.extents.y;
            Vector3 z = rotation * Vector3.forward * shape.extents.z;
            extents = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
        }
        else
        {
            Vector3 axis = rotation * shape.axis * shape.halfSegment;
            extents = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)) + Vector3.one * shape.radius;
        }
        return new Bounds(Center(shape, position), extents * 2f);
    }

    private Bounds GetBounds(Vector3 position)
    {
        Bounds bounds = new Bounds(position, Vector3.zero);
        bool initialized = false;
        for (int i = 0; i < shapes.Length; i++)
        {
            if (!IsActive(shapes[i]))
            {
                continue;
            }
            Bounds next = ShapeBounds(shapes[i], position);
            if (!initialized)
            {
                bounds = next;
                initialized = true;
            }
            else
            {
                bounds.Encapsulate(next);
            }
        }
        return bounds;
    }

    private bool FindSupport(Vector3 position, float tolerance, out float height, out Vector3 normal)
    {
        Bounds bounds = GetBounds(position);
        height = float.NegativeInfinity;
        normal = Vector3.up;
        float lift = Mathf.Max(0.03f, SkinWidth * 2f);
        if (characterCapsule != null)
        {
            float radius = FootSupportRadius > 0f ? FootSupportRadius : bounds.extents.x * 0.55f;
            for (int sample = 0; sample < 17; sample++)
            {
                float angle = (sample - 1) % 8 * Mathf.PI * 0.25f;
                float ringRadius = sample == 0 ? 0f : radius * (sample <= 8 ? 0.5f : 1f);
                Vector3 point = bounds.center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ringRadius;
                point.y = bounds.min.y + lift;
                SampleSupport(point, lift + tolerance, ref height, ref normal);
            }
        }
        else
        {
            foreach (Shape shape in shapes)
            {
                if (!IsActive(shape))
                {
                    continue;
                }
                Bounds foot = ShapeBounds(shape, position);
                if (foot.min.y > bounds.min.y + SkinWidth * 2f + 0.002f)
                {
                    continue;
                }
                for (int x = -1; x <= 1; x++)
                {
                    for (int z = -1; z <= 1; z++)
                    {
                        Quaternion rotation = Rotation * shape.rotation;
                        Vector3 point;
                        if (shape.kind == 0)
                        {
                            Vector3 down = Quaternion.Inverse(rotation) * Vector3.down;
                            int axis = Mathf.Abs(down.x) > Mathf.Abs(down.y) ? 0 : 1;
                            if (Mathf.Abs(down.z) > Mathf.Abs(down[axis]))
                            {
                                axis = 2;
                            }
                            int across = (axis + 1) % 3;
                            int along = (axis + 2) % 3;
                            Vector3 localFoot = Vector3.zero;
                            localFoot[axis] = Mathf.Sign(down[axis]) * shape.extents[axis];
                            localFoot[across] = x * Mathf.Max(0f, shape.extents[across] - SkinWidth);
                            localFoot[along] = z * Mathf.Max(0f, shape.extents[along] - SkinWidth);
                            point = Center(shape, position) + rotation * localFoot;
                        }
                        else
                        {
                            if (x != 0 || z != 0)
                            {
                                continue;
                            }
                            Vector3 axis = rotation * shape.axis * shape.halfSegment;
                            point = Center(shape, position) + (axis.y > 0f ? -axis : axis) - Vector3.up * shape.radius;
                        }
                        if (point.y > bounds.min.y + SkinWidth * 2f + 0.002f)
                        {
                            continue;
                        }
                        point.y = bounds.min.y + lift;
                        SampleSupport(point, lift + tolerance, ref height, ref normal);
                    }
                }
            }
        }
        if (characterCapsule != null &&
            Sweep(position + Vector3.up * SkinWidth, Vector3.down, tolerance + SkinWidth, out RaycastHit edge))
        {
            // A capsule can rest on the edge of a flat stair tread. Verify the actual face;
            // a rounded-body contact against a slope must still slide without foot support.
            float radius = CapsuleRadius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
            Vector3 inward = -Vector3.ProjectOnPlane(edge.normal, Vector3.up).normalized * (SkinWidth + 0.005f);
            if (edge.point.y <= bounds.min.y + radius &&
                RaySupport(edge.point + inward + Vector3.up * 0.02f, 0.04f, out RaycastHit face) && face.normal.y > 0.999f)
            {
                float edgeHeight = bounds.min.y + SkinWidth - edge.distance;
                if (edgeHeight > height)
                {
                    height = edgeHeight;
                    normal = face.normal;
                }
            }
        }
        return height > float.NegativeInfinity;
    }

    private void SampleSupport(Vector3 origin, float distance, ref float height, ref Vector3 normal)
    {
        if (RaySupport(origin, distance, out RaycastHit hit) && hit.point.y > height)
        {
            height = hit.point.y;
            normal = hit.normal;
        }
    }

    private bool RaySupport(Vector3 origin, float distance, out RaycastHit best)
    {
        best = default;
        float closest = float.PositiveInfinity;
        int count = World.Raycast(origin, Vector3.down, hits, distance, groundLayers, QueryTriggerInteraction.Ignore);
        float minimumY = Mathf.Cos(slopeLimit * Mathf.Deg2Rad);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (!Ignore(hit.collider) && hit.normal.y >= minimumY && hit.distance < closest)
            {
                closest = hit.distance;
                best = hit;
            }
        }
        return closest < float.PositiveInfinity;
    }

    private Vector3 Depenetrate(Vector3 position)
    {
        for (int iteration = 0; iteration < MaxIterations; iteration++)
        {
            bool changed = false;
            Bounds bounds = GetBounds(position);
            int count = World.OverlapBox(bounds.center, bounds.extents + Vector3.one * SkinWidth, overlaps,
                Quaternion.identity, collisionLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = overlaps[i];
                if (Ignore(other))
                {
                    continue;
                }
                foreach (Shape shape in shapes)
                {
                    if (!IsActive(shape))
                    {
                        continue;
                    }
                    Vector3 colliderPosition = position + Rotation * Vector3.Scale(shape.localPosition, transform.lossyScale);
                    if (Physics.ComputePenetration(shape.collider, colliderPosition, Rotation * shape.rotation,
                        other, other.transform.position, other.transform.rotation, out Vector3 direction, out float distance) &&
                        distance > 0.0001f)
                    {
                        position += direction * (distance + SkinWidth);
                        changed = true;
                    }
                }
            }
            if (!changed)
            {
                break;
            }
        }
        return position;
    }

    private bool IsClear(Vector3 position)
    {
        return (Depenetrate(position) - position).sqrMagnitude < SkinWidth * SkinWidth;
    }

    private static bool IsActive(Shape shape)
    {
        return shape.collider != null && shape.collider.enabled && shape.collider.gameObject.activeInHierarchy;
    }

    private void OnDisable()
    {
        EndControl();
    }

    private void OnEnable()
    {
        if (sourceCharacter != null)
        {
            bool wasSuspended = Suspended;
            BeginControl();
            Suspended = wasSuspended;
        }
    }
}
