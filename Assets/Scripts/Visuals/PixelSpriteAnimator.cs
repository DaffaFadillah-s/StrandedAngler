using UnityEngine;

namespace StrandedAngler.Visuals
{
    /// <summary>
    /// Lightweight frame-by-frame pixel sprite player for sliced sprite sheets.
    /// Zero Unity Animator overhead; guarantees exact integer pixel timing for 7-14 FPS pixel art.
    /// Supports both looping locomotion clips and one-shot action clips (Cast, Jump, Upgrade Heal).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class PixelSpriteAnimator : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float framesPerSecond = 8f;
        [SerializeField] private bool loop = true;
        [SerializeField] private bool playOnStart = true;
        [SerializeField] private int startFrameOffset;

        private SpriteRenderer _sr;
        private int _index;
        private float _timer;
        private bool _playing;

        public bool IsPlaying => _playing;
        public Sprite[] CurrentClip => frames;
        public int CurrentFrameIndex => _index;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        private void Start()
        {
            if (playOnStart && frames != null && frames.Length > 0)
            {
                Play(frames, framesPerSecond, loop, true);
            }
        }

        public void Play(Sprite[] clipFrames, float fps = 8f, bool shouldLoop = true, bool forceRestart = false)
        {
            if (clipFrames == null || clipFrames.Length == 0) return;
            if (!forceRestart && frames == clipFrames && _playing && loop == shouldLoop) return;

            frames = clipFrames;
            framesPerSecond = Mathf.Max(1f, fps);
            loop = shouldLoop;
            _index = forceRestart ? 0 : (Mathf.Max(0, startFrameOffset) % clipFrames.Length);
            _timer = 0f;
            _playing = true;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _sr.sprite = frames[_index];
        }

        /// <summary>Displays a specific frame immediately (useful for mapping Jump arc phases).</summary>
        public void SetManualFrame(Sprite[] clipFrames, int frameIndex)
        {
            if (clipFrames == null || clipFrames.Length == 0) return;
            frames = clipFrames;
            _playing = false;
            _index = Mathf.Clamp(frameIndex, 0, clipFrames.Length - 1);
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _sr.sprite = clipFrames[_index];
        }

        /// <summary>Swaps the underlying frame sheet while preserving the current sway/frame index (used for weather tree swaps).</summary>
        public void SwapClipPreservePhase(Sprite[] clipFrames)
        {
            if (clipFrames == null || clipFrames.Length == 0) return;
            frames = clipFrames;
            int idx = Mathf.Max(0, _playing ? _index : startFrameOffset) % clipFrames.Length;
            _index = idx;
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            if (_sr != null) _sr.sprite = clipFrames[idx];
        }

        /// <summary>Changes playback speed without restarting the current clip.</summary>
        public void SetSpeed(float fps)
        {
            framesPerSecond = Mathf.Max(1f, fps);
        }

        private void Update()
        {
            if (!_playing || frames == null || frames.Length == 0 || _sr == null) return;

            _timer += Time.deltaTime;
            float interval = 1f / Mathf.Max(1f, framesPerSecond);
            while (_timer >= interval)
            {
                _timer -= interval;
                _index++;
                if (_index >= frames.Length)
                {
                    if (loop) _index = 0;
                    else
                    {
                        _index = frames.Length - 1;
                        _playing = false;
                        break;
                    }
                }
                _sr.sprite = frames[_index];
            }
        }
    }
}
