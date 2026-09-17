using Glassfall.Gameplay.Droplet;
using UnityEngine;

namespace Glassfall.Presentation
{
    public class DropletVisual : MonoBehaviour
    {
        [SerializeField]
        private DropletController controller;

        [SerializeField]
        private Transform visualRoot;

        [Header("Deformation")]
        [SerializeField]
        private float maxStretch = 0.25f;

        [SerializeField]
        private float deformationResponse = 10f;

        [SerializeField]
        private float rotationResponse = 12f;

        private float _lastAngle;
        private Vector3 _baseVisualScale;

        private void Awake()
        {
            if (visualRoot != null)
                _baseVisualScale = visualRoot.localScale;
        }

        private void Update()
        {
            if (controller == null || visualRoot == null)
                return;

            Vector2 velocity = controller.CurrentVelocity;

            float maxSpeed =
                Mathf.Max(controller.MaxSpeed, 0.001f);

            float normalizedSpeed =
                Mathf.Clamp01(
                    velocity.magnitude / maxSpeed);

            UpdateScale(normalizedSpeed);
            UpdateRotation(velocity);
        }

        private void UpdateScale(float normalizedSpeed)
        {
            float stretch =
                1f + normalizedSpeed * maxStretch;

            float squash =
                1f / stretch;

            Vector3 targetScale =
                Vector3.Scale(
                    _baseVisualScale,
                    new Vector3(
                        controller.MassScale * stretch,
                        controller.MassScale * squash,
                        1f));

            float t =
                1f -
                Mathf.Exp(
                    -deformationResponse *
                    Time.deltaTime);

            visualRoot.localScale =
                Vector3.Lerp(
                    visualRoot.localScale,
                    targetScale,
                    t);
        }

        private void UpdateRotation(Vector2 velocity)
        {
            if (velocity.sqrMagnitude > 0.001f)
            {
                _lastAngle =
                    Mathf.Atan2(
                        velocity.y,
                        velocity.x)
                    * Mathf.Rad2Deg;
            }

            Quaternion targetRotation =
                Quaternion.Euler(
                    0f,
                    0f,
                    _lastAngle);

            float t =
                1f -
                Mathf.Exp(
                    -rotationResponse *
                    Time.deltaTime);

            visualRoot.localRotation =
                Quaternion.Lerp(
                    visualRoot.localRotation,
                    targetRotation,
                    t);
        }
    }
}
