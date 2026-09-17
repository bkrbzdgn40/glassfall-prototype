using UnityEngine;

namespace Glassfall.Gameplay.Droplet
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public class CollisionMotor2D : MonoBehaviour
    {
        [SerializeField]
        private LayerMask collisionMask;

        [SerializeField]
        private float skinWidth = 0.02f;

        [SerializeField]
        private int maxIterations = 3;

        private Rigidbody2D _body;
        private CircleCollider2D _circle;

        public int LastCollisionCount { get; private set; }
        public Vector2 LastCollisionNormal { get; private set; }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _circle = GetComponent<CircleCollider2D>();
        }

        public MoveResult Move(
            Vector2 velocity,
            float deltaTime)
        {
            Vector2 position = _body.position;

            Vector2 remainingMovement =
                velocity * deltaTime;

            Vector2 resolvedVelocity =
                velocity;

            LastCollisionCount = 0;
            LastCollisionNormal = Vector2.zero;

            float radius = GetWorldRadius();

            for (int iteration = 0;
                 iteration < maxIterations;
                 iteration++)
            {
                float distance =
                    remainingMovement.magnitude;

                if (distance <= 0.00001f)
                    break;

                Vector2 direction =
                    remainingMovement / distance;

                Vector2 castCenter =
                    GetCircleCenter(position);

                RaycastHit2D hit =
                    Physics2D.CircleCast(
                        castCenter,
                        radius,
                        direction,
                        distance + skinWidth,
                        collisionMask);

                if (hit.collider == null)
                {
                    position += remainingMovement;
                    remainingMovement = Vector2.zero;
                    break;
                }

                LastCollisionCount++;
                LastCollisionNormal = hit.normal;

                // Duvarın biraz önünde dur.
                float safeDistance =
                    Mathf.Max(
                        hit.distance - skinWidth,
                        0f);

                position +=
                    direction * safeDistance;

                // Bu tick içerisinde geriye kalan hareket.
                float remainingDistance =
                    Mathf.Max(
                        distance - safeDistance,
                        0f);

                Vector2 leftoverMovement =
                    direction * remainingDistance;

                // Duvarın içine doğru olan hareketi kaldır.
                float intoWall =
                    Vector2.Dot(
                        leftoverMovement,
                        hit.normal);

                if (intoWall < 0f)
                {
                    leftoverMovement -=
                        hit.normal * intoWall;
                }

                // Velocity için de aynı işlemi yap.
                float velocityIntoWall =
                    Vector2.Dot(
                        resolvedVelocity,
                        hit.normal);

                if (velocityIntoWall < 0f)
                {
                    resolvedVelocity -=
                        hit.normal * velocityIntoWall;
                }

                // Geriye sadece duvar boyunca hareket kalır.
                remainingMovement =
                    leftoverMovement;
            }

            _body.MovePosition(position);

            return new MoveResult
            {
                Position = position,
                Velocity = resolvedVelocity
            };
        }

        private float GetWorldRadius()
        {
            Vector3 scale =
                transform.lossyScale;

            float maxScale =
                Mathf.Max(
                    Mathf.Abs(scale.x),
                    Mathf.Abs(scale.y));

            return _circle.radius * maxScale;
        }

        private Vector2 GetCircleCenter(
            Vector2 bodyPosition)
        {
            Vector3 scale =
                transform.lossyScale;

            Vector2 scaledOffset =
                new Vector2(
                    _circle.offset.x * scale.x,
                    _circle.offset.y * scale.y);

            float angle =
                _body.rotation * Mathf.Deg2Rad;

            float cos =
                Mathf.Cos(angle);

            float sin =
                Mathf.Sin(angle);

            Vector2 rotatedOffset =
                new Vector2(
                    scaledOffset.x * cos -
                    scaledOffset.y * sin,

                    scaledOffset.x * sin +
                    scaledOffset.y * cos);

            return bodyPosition + rotatedOffset;
        }
    }

    public struct MoveResult
    {
        public Vector2 Position;
        public Vector2 Velocity;
    }
}