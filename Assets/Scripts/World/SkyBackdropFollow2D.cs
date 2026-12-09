using UnityEngine;

namespace StrandedAngler.World
{
    /// <summary>
    /// Keeps a tiled 2D stylized sky/mountain backdrop aligned behind the main camera
    /// with smooth horizontal parallax in both Edit Mode and Play Mode.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(120)]
    public class SkyBackdropFollow2D : MonoBehaviour
    {
        [SerializeField] private float parallaxStrength = 0.22f;
        [SerializeField] private float fixedY = 1.2f;
        [SerializeField] private float fixedZ = 5f;
        [SerializeField] private float tileWidth = 19.2f;

        private Transform _cam;

        private void OnEnable()
        {
            ResolveCamera();
            UpdatePosition();
        }

        private void LateUpdate()
        {
            ResolveCamera();
            UpdatePosition();
        }

        private void ResolveCamera()
        {
            if (_cam == null && Camera.main != null)
            {
                _cam = Camera.main.transform;
            }
        }

        public void Configure(float strength, float y, float z, float width)
        {
            parallaxStrength = strength;
            fixedY = y;
            fixedZ = z;
            tileWidth = Mathf.Max(1f, width);
            ResolveCamera();
            UpdatePosition();
        }

        private void UpdatePosition()
        {
            if (_cam == null) return;
            float camX = _cam.position.x;
            // Wrap horizontal parallax smoothly inside [-tileWidth/2, +tileWidth/2] so seamless tiles never end
            float rawOffset = -camX * parallaxStrength;
            float wrappedOffset = Mathf.Repeat(rawOffset + tileWidth * 0.5f, tileWidth) - tileWidth * 0.5f;
            transform.position = new Vector3(camX + wrappedOffset, fixedY, fixedZ);
        }
    }
}
