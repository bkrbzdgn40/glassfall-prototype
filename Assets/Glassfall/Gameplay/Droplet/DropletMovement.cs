using UnityEngine;

namespace Glassfall.Gameplay.Droplet
{
    public class DropletMovement
    {
        private readonly float _acceleration;
        private readonly float _maxSpeed;
        private readonly float _activeDrag;
        private readonly float _coastDrag;
        private readonly float _accelerationModifier;
        private readonly float _speedModifier;
        private readonly float _responseModifier;

        public float MaxSpeed => _maxSpeed * _speedModifier;

        public DropletMovement(
            float acceleration,
            float maxSpeed,
            float activeDrag,
            float coastDrag,
            float accelerationModifier = 1f,
            float speedModifier = 1f,
            float responseModifier = 1f)
        {
            _acceleration = acceleration;
            _maxSpeed = maxSpeed;
            _activeDrag = activeDrag;
            _coastDrag = coastDrag;
            _accelerationModifier = Mathf.Max(0f, accelerationModifier);
            _speedModifier = Mathf.Max(0f, speedModifier);
            _responseModifier = Mathf.Max(0f, responseModifier);
        }

        public Vector2 Step(
            Vector2 currentVelocity,
            Vector2 inputDirection,
            float deltaTime)
        {
            if (inputDirection.sqrMagnitude > 1f)
                inputDirection.Normalize();

            bool hasInput = inputDirection.sqrMagnitude > 0.0001f;

            if (hasInput)
            {
                currentVelocity +=
                    inputDirection *
                    (_acceleration *
                     _accelerationModifier *
                     _responseModifier) *
                    deltaTime;
            }

            float drag = hasInput
                ? _activeDrag
                : _coastDrag;

            float dragFactor =
                Mathf.Exp(-drag * deltaTime);

            currentVelocity *= dragFactor;

            if (currentVelocity.sqrMagnitude >
                MaxSpeed * MaxSpeed)
            {
                currentVelocity =
                    currentVelocity.normalized * MaxSpeed;
            }

            return currentVelocity;
        }
    }
}
