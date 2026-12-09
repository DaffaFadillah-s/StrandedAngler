using UnityEngine;

namespace StrandedAngler.World
{
    /// <summary>
    /// Horizontal parallax. Factor 0 = moves with the world, 0.6 = far background (barely moves on screen),
    /// negative = foreground that slides slightly faster than the world.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class ParallaxLayer : MonoBehaviour
    {
        [SerializeField] private float factor = 0.5f;

        private Transform _cam;
        private float _baseX;

        private void Awake()
        {
            _baseX = transform.position.x;
            if (Camera.main != null) _cam = Camera.main.transform;
        }

        private void LateUpdate()
        {
            if (_cam == null) return;
            Vector3 p = transform.position;
            p.x = _baseX + _cam.position.x * factor;
            transform.position = p;
        }
    }
}
