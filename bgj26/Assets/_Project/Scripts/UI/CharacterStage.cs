using System;
using System.Collections.Generic;
using BGJ26.Story;
using UnityEngine;

namespace BGJ26.UI
{
    /// <summary>
    /// Shows the shopkeeper/customer sprite for the active StoryNode and plays one of
    /// four fixed, non-looping reaction animations (titre/zipla/geri_cekil/solup_git).
    /// Not coroutine-based: a single active animation is driven by Update() counting
    /// _animT from 0 to 1, then snapping back via ResetTransform(). A new Apply() call
    /// always overwrites whatever animation is currently playing.
    /// Sprites are loaded once from Resources/Characters by name (StoryNode.sprite);
    /// if that folder is empty or _renderer is unassigned, Apply()/Update() simply no-op
    /// — this component is optional ("inert" per design) and ShopLoop calls it only
    /// through the null-conditional _stage?.Apply(...) pattern.
    /// </summary>
    public sealed class CharacterStage : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _renderer;
        private Dictionary<string, Sprite> _sprites;
        private Vector3 _basePos;
        private Color _baseColor;
        private string _activeAnim;
        private float _animT;

        private void Awake()
        {
            _sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (var s in Resources.LoadAll<Sprite>("Characters"))
                _sprites[s.name] = s;
            if (_renderer != null) { _basePos = _renderer.transform.localPosition; _baseColor = _renderer.color; }
        }

        public void Apply(StoryNode node)
        {
            if (_renderer == null || node == null) return;
            ResetTransform();
            if (!string.IsNullOrEmpty(node.sprite) && _sprites.TryGetValue(node.sprite, out var sp))
                _renderer.sprite = sp;
            if (!string.IsNullOrEmpty(node.anim)) { _activeAnim = node.anim; _animT = 0f; }
        }

        public void Hide() => ResetTransform();

        private void ResetTransform()
        {
            _activeAnim = null;
            if (_renderer == null) return;
            _renderer.transform.localPosition = _basePos;
            _renderer.color = _baseColor;
        }

        // --- Fixed animation constants ---
        // titre: small, fast position jitter (both axes), reads as a quick nervous shake.
        private const float TitreDuration = 0.3f;
        private const float TitreAmplitude = 0.05f;
        private const float TitreFrequency = 24f;

        // zipla: one-shot vertical hop, sine arc up and back down.
        private const float ZiplaDuration = 0.4f;
        private const float ZiplaAmplitude = 0.3f;

        // geri_cekil: backward (negative X) slide that eases out and holds until reset.
        private const float GeriCekilDuration = 0.35f;
        private const float GeriCekilAmplitude = 0.4f;

        // solup_git: alpha dips down and returns to base, a fading "wilt" look.
        private const float SolupGitDuration = 0.5f;
        private const float SolupGitDip = 0.7f;

        private void Update()
        {
            if (_renderer == null || _activeAnim == null) return;

            float duration = _activeAnim switch
            {
                "titre" => TitreDuration,
                "zipla" => ZiplaDuration,
                "geri_cekil" => GeriCekilDuration,
                "solup_git" => SolupGitDuration,
                _ => 0f,
            };

            if (duration <= 0f)
            {
                ResetTransform();
                return;
            }

            _animT += Time.deltaTime / duration;
            if (_animT >= 1f)
            {
                ResetTransform();
                return;
            }

            switch (_activeAnim)
            {
                case "titre":
                {
                    float shakeX = Mathf.Sin(_animT * TitreFrequency) * TitreAmplitude;
                    float shakeY = Mathf.Sin(_animT * TitreFrequency * 1.37f) * TitreAmplitude * 0.5f;
                    _renderer.transform.localPosition = _basePos + new Vector3(shakeX, shakeY, 0f);
                    break;
                }

                case "zipla":
                {
                    float hop = Mathf.Sin(_animT * Mathf.PI) * ZiplaAmplitude;
                    _renderer.transform.localPosition = _basePos + new Vector3(0f, hop, 0f);
                    break;
                }

                case "geri_cekil":
                {
                    float ease = Mathf.Sin(_animT * Mathf.PI * 0.5f);
                    _renderer.transform.localPosition = _basePos + new Vector3(-GeriCekilAmplitude * ease, 0f, 0f);
                    break;
                }

                case "solup_git":
                {
                    float dip = Mathf.Sin(_animT * Mathf.PI) * SolupGitDip;
                    var c = _baseColor;
                    c.a = Mathf.Clamp01(_baseColor.a - dip);
                    _renderer.color = c;
                    break;
                }
            }
        }
    }
}
