using UnityEngine;

namespace StrandedAngler.World
{
    /// <summary>
    /// Lightweight pooled 2D underwater swimmer driven by UnderwaterFishSpawner2D.
    /// Plays a 4-frame pixel-art tail-wag loop modulated by swim speed, cruises with
    /// gentle sinusoidal buoyancy, reacts curiously toward the floating bobber during
    /// WaitingForBite, and darts away smoothly on BiteAlert.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class AmbientSwimmingFish2D : MonoBehaviour
    {
        private static readonly Color DeepWaterTint = new Color(0.22f, 0.50f, 0.82f, 1f);

        private SpriteRenderer _sr;
        private Sprite[] _frames;
        private string _speciesId;

        private float _minX = 16.5f;
        private float _maxX = 43.5f;
        private float _baseY = -3.2f;
        private float _baseSpeed = 0.85f;
        private float _currentVelX = 0.85f;
        private float _direction = 1f;
        private float _bobAmp = 0.08f;
        private float _bobFreq = 1.6f;
        private float _phase;
        private float _turnPauseTimer;

        private float _animTimer;
        private int _frameIdx;

        // Curiosity & scatter state
        private bool _isCuriousTarget;
        private Vector2 _curiousPoint;
        private float _scatterTimer;
        private float _scatterDir = 1f;

        // Bubble timer
        private float _bubbleTimer;

        public string SpeciesId => _speciesId;
        public Vector3 SnoutWorldPosition =>
            transform.position + new Vector3((_sr != null && _sr.flipX ? -0.45f : 0.45f) * transform.localScale.x, 0.06f, 0f);

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        public void Configure(
            string speciesId,
            Sprite[] swimFrames,
            Vector2 xBounds,
            float depthY,
            float baseSpeed,
            float scale,
            float underwaterTint01,
            int sortingOrder)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();

            _speciesId = speciesId;
            _frames = swimFrames;
            _minX = xBounds.x;
            _maxX = xBounds.y;
            _baseY = depthY;
            _baseSpeed = Mathf.Max(0.28f, baseSpeed);
            _direction = Random.value > 0.5f ? 1f : -1f;
            _currentVelX = _direction * _baseSpeed;
            _phase = Random.Range(0f, Mathf.PI * 2f);
            _bobAmp = Random.Range(0.05f, 0.13f);
            _bobFreq = Random.Range(1.2f, 2.2f);
            _frameIdx = Random.Range(0, swimFrames != null && swimFrames.Length > 0 ? swimFrames.Length : 1);
            _animTimer = Random.Range(0f, 0.2f);
            _bubbleTimer = Random.Range(1.5f, 5.5f);
            _isCuriousTarget = false;
            _scatterTimer = 0f;

            transform.localScale = new Vector3(scale, scale, 1f);
            float startX = Random.Range(_minX + 0.8f, _maxX - 0.8f);
            transform.position = new Vector3(startX, _baseY, 0.5f);

            _sr.sortingOrder = sortingOrder;
            Color tinted = Color.Lerp(Color.white, DeepWaterTint, Mathf.Clamp01(underwaterTint01));
            tinted.a = Mathf.Lerp(0.95f, 0.74f, Mathf.Clamp01(underwaterTint01));
            _sr.color = tinted;

            if (_frames != null && _frames.Length > 0)
            {
                _sr.sprite = _frames[_frameIdx % _frames.Length];
            }
            // Sprites face RIGHT natively; flipX = true when swimming LEFT
            _sr.flipX = _direction < 0f;
        }

        public void SetCuriosityTarget(bool active, Vector2 targetWorld)
        {
            _isCuriousTarget = active;
            _curiousPoint = targetWorld;
        }

        public void TriggerStrikeScatter(float bobberX)
        {
            _isCuriousTarget = false;
            _scatterTimer = 0.75f;
            _scatterDir = transform.position.x < bobberX ? -1f : 1f;
            _direction = _scatterDir;
        }

        public bool StepFish(float dt, float waterCeilingY, out Vector3 spawnBubbleAt)
        {
            spawnBubbleAt = Vector3.zero;
            bool emitBubble = false;

            if (_frames == null || _frames.Length == 0) return false;

            Vector3 pos = transform.position;
            float targetY = _baseY + Mathf.Sin(Time.time * _bobFreq + _phase) * _bobAmp;
            float desiredVelX;

            if (_scatterTimer > 0f)
            {
                _scatterTimer -= dt;
                desiredVelX = _scatterDir * (_baseSpeed * 2.85f);
                targetY = Mathf.Min(targetY, _baseY - 0.18f);
            }
            else if (_isCuriousTarget)
            {
                float dx = _curiousPoint.x - pos.x;
                if (Mathf.Abs(dx) > 0.55f)
                {
                    _direction = Mathf.Sign(dx);
                    desiredVelX = _direction * (_baseSpeed * 1.25f);
                }
                else
                {
                    // Gentle hover-nibble oscillation beneath the bobber
                    desiredVelX = Mathf.Sin(Time.time * 2.4f + _phase) * (_baseSpeed * 0.35f);
                    _direction = dx >= 0f ? 1f : -1f;
                }
                targetY = Mathf.Min(waterCeilingY - 0.34f, _curiousPoint.y + Mathf.Sin(Time.time * 2.8f + _phase) * 0.08f);
            }
            else
            {
                if (_turnPauseTimer > 0f)
                {
                    _turnPauseTimer -= dt;
                    desiredVelX = _direction * (_baseSpeed * 0.25f);
                }
                else
                {
                    float speedWave = 1f + Mathf.Sin(Time.time * 1.3f + _phase) * 0.22f;
                    desiredVelX = _direction * (_baseSpeed * speedWave);

                    if (pos.x >= _maxX && _direction > 0f)
                    {
                        _direction = -1f;
                        _turnPauseTimer = Random.Range(0.20f, 0.55f);
                    }
                    else if (pos.x <= _minX && _direction < 0f)
                    {
                        _direction = 1f;
                        _turnPauseTimer = Random.Range(0.20f, 0.55f);
                    }
                }
            }

            _currentVelX = Mathf.MoveTowards(_currentVelX, desiredVelX, dt * (_scatterTimer > 0f ? 9.5f : 2.8f));
            pos.x = Mathf.Clamp(pos.x + _currentVelX * dt, _minX - 0.6f, _maxX + 0.6f);
            pos.y = Mathf.Min(waterCeilingY - 0.28f, Mathf.Lerp(pos.y, targetY, dt * 2.6f));
            transform.position = pos;

            // Update facing cleanly without rapid flicker near zero speed
            if (Mathf.Abs(_currentVelX) > 0.08f)
            {
                _sr.flipX = _currentVelX < 0f;
            }
            else if (_isCuriousTarget)
            {
                _sr.flipX = _direction < 0f;
            }

            // Slight pitch tilt when diving/rising toward bobber
            float dyDelta = targetY - pos.y;
            float tilt = Mathf.Clamp(dyDelta * 26f, -11f, 11f) * (_sr.flipX ? -1f : 1f);
            transform.localRotation = Quaternion.Euler(0f, 0f, tilt);

            // Modulate 4-frame tail-wag FPS by current swimming speed
            float speedFactor = Mathf.Clamp(Mathf.Abs(_currentVelX) / Mathf.Max(0.25f, _baseSpeed), 0.65f, 2.2f);
            float fps = 6.2f * speedFactor;
            _animTimer += dt;
            float interval = 1f / fps;
            if (_animTimer >= interval)
            {
                _animTimer -= interval;
                _frameIdx = (_frameIdx + 1) % _frames.Length;
                _sr.sprite = _frames[_frameIdx];
            }

            // Occasional tiny underwater air bubble
            _bubbleTimer -= dt;
            if (_bubbleTimer <= 0f)
            {
                _bubbleTimer = Random.Range(2.6f, 6.8f);
                spawnBubbleAt = SnoutWorldPosition;
                emitBubble = true;
            }

            return emitBubble;
        }
    }
}
