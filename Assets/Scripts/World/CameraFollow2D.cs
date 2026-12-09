using UnityEngine;
using StrandedAngler.Player;

namespace StrandedAngler.World
{
    /// <summary>
    /// Smooth side-scrolling camera that follows the player and never leaves the map bounds.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float smoothTime = 0.18f;
        [SerializeField] private float minX = -30f;
        [SerializeField] private float maxX = 30f;
        [SerializeField] private float fixedY = 1.2f;

        private float _velocityX;

        private void Start()
        {
            if (target == null)
            {
                PlayerController2D player = FindAnyObjectByType<PlayerController2D>();
                if (player != null) target = player.transform;
            }

            if (target != null)
            {
                Vector3 p = transform.position;
                p.x = Mathf.Clamp(target.position.x, minX, maxX);
                p.y = fixedY;
                transform.position = p;
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 p = transform.position;
            float targetX = Mathf.Clamp(target.position.x, minX, maxX);
            p.x = Mathf.SmoothDamp(p.x, targetX, ref _velocityX, smoothTime);
            p.y = fixedY;
            transform.position = p;
        }
    }
}
