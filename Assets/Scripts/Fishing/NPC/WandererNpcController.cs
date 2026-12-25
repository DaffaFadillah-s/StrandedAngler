using UnityEngine;
using StrandedAngler.Player;
using StrandedAngler.UI;
using StrandedAngler.Visuals;

namespace StrandedAngler.NPC
{
    /// <summary>
    /// Mysterious Wanderer behaviour: smooth Idle, faces the player when near,
    /// and switches to a Talking state while the dialogue/shop panel is open.
    /// Optional talkFrames can be filled later with a dedicated talking sprite sheet;
    /// until then the idle clip plays faster with a breathing pulse and brighter lantern aura.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(PixelSpriteAnimator))]
    public class WandererNpcController : MonoBehaviour
    {
        public enum NpcState
        {
            Idle,
            Talking
        }

        [Header("Animation Clips")]
        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Sprite[] talkFrames;
        [SerializeField] private float idleFps = 6f;
        [SerializeField] private float talkFps = 10f;

        [Header("Behaviour")]
        [SerializeField] private float faceDistance = 10f;
        [SerializeField] private bool artFacesLeft = true;

        [Header("Idle Hover / Talk Pulse")]
        [SerializeField] private float hoverAmplitude = 0.04f;
        [SerializeField] private float hoverSpeed = 1.1f;
        [SerializeField] private float talkPulseAmplitude = 0.035f;
        [SerializeField] private float talkPulseSpeed = 7f;

        [Header("Lantern Aura")]
        [SerializeField] private Color auraIdleColor = new Color(0.29f, 0.89f, 0.60f, 0.16f);
        [SerializeField] private Color auraTalkColor = new Color(0.29f, 0.89f, 0.60f, 0.38f);
        [SerializeField] private float auraScale = 3.2f;
        [SerializeField] private Vector3 auraLocalOffset = new Vector3(0f, 1.9f, 0f);

        private SpriteRenderer _sr;
        private PixelSpriteAnimator _anim;
        private SpriteRenderer _aura;
        private GameHUDController _hud;
        private Transform _player;
        private NpcState _state = NpcState.Idle;
        private Vector3 _baseLocalPos;
        private Vector3 _homeLocalPos;
        private float _talkBlend;
        private bool _storyTalkingOverride;
        private bool _storyHidden;

        public NpcState State => _state;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _anim = GetComponent<PixelSpriteAnimator>();
            _baseLocalPos = transform.localPosition;
            _homeLocalPos = _baseLocalPos;

            var auraObj = new GameObject("Lantern_Aura");
            auraObj.transform.SetParent(transform, false);
            auraObj.transform.localPosition = auraLocalOffset;
            auraObj.transform.localScale = Vector3.one * auraScale;
            _aura = auraObj.AddComponent<SpriteRenderer>();
            _aura.sprite = SoftGlowSprite.Get();
            _aura.color = auraIdleColor;
            _aura.sortingOrder = _sr.sortingOrder - 1;
        }

        private void Start()
        {
            _hud = FindAnyObjectByType<GameHUDController>();
            PlayerController2D pc = FindAnyObjectByType<PlayerController2D>();
            if (pc != null) _player = pc.transform;
            ApplyState(NpcState.Idle, true);
        }

        public void SetTalking(bool talking)
        {
            ApplyState(talking ? NpcState.Talking : NpcState.Idle, false);
        }

        public void SetStoryVisibility(bool visible)
        {
            _storyHidden = !visible;
            if (_sr != null) _sr.enabled = visible;
            if (_aura != null) _aura.enabled = visible;
        }

        public void SetStoryOverridePosition(Vector3 localPos, bool faceLeft = true)
        {
            _baseLocalPos = localPos;
            transform.localPosition = localPos;
            if (_sr != null) _sr.flipX = artFacesLeft ? !faceLeft : faceLeft;
        }

        public void RestoreHomePosition()
        {
            _storyTalkingOverride = false;
            _baseLocalPos = _homeLocalPos;
            transform.localPosition = _homeLocalPos;
            SetStoryVisibility(true);
            SetTalking(false);
        }

        public void SetStoryTalkingOverride(bool talking)
        {
            _storyTalkingOverride = talking;
            SetTalking(talking);
        }

        private void Update()
        {
            if (_storyHidden) return;

            bool shouldTalk = _storyTalkingOverride || (_hud != null && _hud.IsWandererPanelOpen);
            if (shouldTalk != (_state == NpcState.Talking)) SetTalking(shouldTalk);

            UpdateFacing();
            UpdateMotion();
        }

        private void UpdateFacing()
        {
            if (_player == null) return;
            float dx = _player.position.x - transform.position.x;
            if (Mathf.Abs(dx) > faceDistance || Mathf.Abs(dx) < 0.05f) return;

            bool playerOnRight = dx > 0f;
            _sr.flipX = artFacesLeft ? playerOnRight : !playerOnRight;
        }

        private void UpdateMotion()
        {
            float target = _state == NpcState.Talking ? 1f : 0f;
            _talkBlend = Mathf.MoveTowards(_talkBlend, target, Time.deltaTime * 4f);

            float t = Time.time;
            float hover = Mathf.Sin(t * hoverSpeed * Mathf.PI * 2f) * hoverAmplitude * (1f - _talkBlend);
            transform.localPosition = _baseLocalPos + new Vector3(0f, hover, 0f);

            float pulse = 1f + Mathf.Sin(t * talkPulseSpeed) * talkPulseAmplitude * _talkBlend;
            transform.localScale = new Vector3(1f, pulse, 1f);

            if (_aura != null)
            {
                Color c = Color.Lerp(auraIdleColor, auraTalkColor, _talkBlend);
                c.a *= 0.85f + 0.15f * Mathf.Sin(t * Mathf.Lerp(2f, 6f, _talkBlend));
                _aura.color = c;
            }
        }

        private void ApplyState(NpcState next, bool force)
        {
            if (!force && next == _state) return;
            _state = next;

            if (_anim == null) return;
            if (next == NpcState.Talking)
            {
                Sprite[] clip = talkFrames != null && talkFrames.Length > 0 ? talkFrames : idleFrames;
                _anim.Play(clip, talkFps, true);
                _anim.SetSpeed(talkFps);
            }
            else
            {
                _anim.Play(idleFrames, idleFps, true);
                _anim.SetSpeed(idleFps);
            }
        }
    }
}
