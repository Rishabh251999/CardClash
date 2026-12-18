using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CardClash
{
    /// <summary>
    /// UI confetti. Works on any Canvas (Overlay, Camera, World) - no ParticleSystem needed.
    /// Pieces are pooled Images that fall, spin and flutter, then fade out.
    ///
    /// Setup:
    ///   1) Create an empty full-screen RectTransform (stretch anchors) under your Game End Panel. Assign it to "Area".
    ///      Put it BEHIND the winner UI if you want text to stay on top (sibling order = draw order).
    ///   2) Create one Image as a child of Area: Raycast Target OFF, disabled. Assign it to "Piece Template".
    ///   3) Assign confetti_rect, confetti_strip, confetti_dot to "Sprites".
    ///   4) Call Play() when the game ends.
    /// </summary>
    public class ConfettiBurst : MonoBehaviour
    {
        public enum Mode { RainFromTop, BurstFromOrigin }

        [Header("References")]
        [SerializeField] private RectTransform _area;
        [SerializeField] private Image _pieceTemplate;
        [SerializeField] private RectTransform _origin;            // only for BurstFromOrigin (e.g. the winner avatar)

        [Header("Look")]
        [SerializeField] private Sprite[] _sprites;
        [SerializeField] private Color[] _colors =
        {
            new Color32(0xFF, 0x4F, 0xA3, 255), new Color32(0x22, 0xD3, 0xEE, 255), new Color32(0xA3, 0xE6, 0x35, 255),
            new Color32(0xFF, 0x9A, 0x3D, 255), new Color32(0xFF, 0xD3, 0x3D, 255), Color.white
        };
        [SerializeField] private Vector2 _pieceSize = new Vector2(16f, 28f);   // canvas units, randomly scaled 0.8-1.3

        [Header("Motion")]
        [SerializeField] private Mode _mode = Mode.RainFromTop;
        [SerializeField] private int _count = 120;
        [SerializeField] private float _gravity = 1400f;
        [SerializeField] private float _drag = 0.6f;
        [SerializeField] private Vector2 _lifetime = new Vector2(3.2f, 4.4f);
        [SerializeField] private float _spawnSpread = 1.2f;       // seconds over which pieces are released (rain only)

        public event Action Finished;

        private class Piece
        {
            public RectTransform Rt;
            public Image Img;
            public Vector2 Vel;
            public float AngVel, Flutter, Phase, Age, Life, Delay, Scale;
            public Color Color;
            public bool Active;
        }

        private readonly List<Piece> _pool = new();
        private int _alive;
        private bool _playing;

        public void Play()
        {
            Stop();
            if (_area == null || _pieceTemplate == null || _sprites == null || _sprites.Length == 0) return;

            EnsurePool(_count);
            var rect = _area.rect;

            for (int i = 0; i < _count; i++)
            {
                var p = _pool[i];
                p.Active = true;
                p.Age = 0f;
                p.Life = UnityEngine.Random.Range(_lifetime.x, _lifetime.y);
                p.Scale = UnityEngine.Random.Range(0.8f, 1.3f);
                p.AngVel = UnityEngine.Random.Range(-360f, 360f);
                p.Flutter = UnityEngine.Random.Range(4f, 9f);
                p.Phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                p.Color = _colors[UnityEngine.Random.Range(0, _colors.Length)];

                p.Img.sprite = _sprites[UnityEngine.Random.Range(0, _sprites.Length)];
                p.Img.color = new Color(p.Color.r, p.Color.g, p.Color.b, 0f);
                p.Rt.sizeDelta = _pieceSize;
                p.Rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));

                if (_mode == Mode.RainFromTop || _origin == null)
                {
                    p.Rt.anchoredPosition = new Vector2(
                        UnityEngine.Random.Range(rect.xMin, rect.xMax),
                        rect.yMax + UnityEngine.Random.Range(20f, 300f));
                    p.Vel = new Vector2(UnityEngine.Random.Range(-150f, 150f), UnityEngine.Random.Range(-600f, -250f));
                    p.Delay = UnityEngine.Random.Range(0f, _spawnSpread);
                }
                else
                {
                    // burst: everything leaves the origin at once, in a fan upwards
                    Vector2 local = (Vector2)_area.InverseTransformPoint(_origin.position);
                    p.Rt.anchoredPosition = local;
                    float angle = UnityEngine.Random.Range(35f, 145f) * Mathf.Deg2Rad;
                    float speed = UnityEngine.Random.Range(900f, 2000f);
                    p.Vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                    p.Delay = 0f;
                }
                p.Img.enabled = true;
            }

            _alive = _count;
            _playing = true;
        }

        public void Stop()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                _pool[i].Active = false;
                _pool[i].Img.enabled = false;
            }
            _alive = 0;
            _playing = false;
        }

        private void Update()
        {
            if (!_playing) return;

            float dt = Time.unscaledDeltaTime;
            float bottom = _area.rect.yMin - 100f;

            for (int i = 0; i < _count && i < _pool.Count; i++)
            {
                var p = _pool[i];
                if (!p.Active) continue;

                if (p.Delay > 0f) { p.Delay -= dt; continue; }

                p.Age += dt;
                p.Vel.y -= _gravity * dt;
                p.Vel *= 1f - _drag * dt;

                var pos = p.Rt.anchoredPosition + p.Vel * dt;
                p.Rt.anchoredPosition = pos;
                p.Rt.Rotate(0f, 0f, p.AngVel * dt);

                // flutter: squash the piece sideways so it looks like it turns in the air
                float sx = Mathf.Max(0.12f, Mathf.Abs(Mathf.Cos(p.Age * p.Flutter + p.Phase))) * p.Scale;
                p.Rt.localScale = new Vector3(sx, p.Scale, 1f);

                // fade in quickly, fade out during the last 0.5 s
                float a = Mathf.Clamp01(p.Age / 0.1f) * Mathf.Clamp01((p.Life - p.Age) / 0.5f);
                p.Img.color = new Color(p.Color.r, p.Color.g, p.Color.b, a);

                if (p.Age >= p.Life || pos.y < bottom)
                {
                    p.Active = false;
                    p.Img.enabled = false;
                    _alive--;
                }
            }

            if (_alive <= 0)
            {
                _playing = false;
                Finished?.Invoke();
            }
        }

        private void EnsurePool(int n)
        {
            while (_pool.Count < n)
            {
                var img = Instantiate(_pieceTemplate, _area);
                img.gameObject.SetActive(true);
                img.raycastTarget = false;
                img.enabled = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                _pool.Add(new Piece { Rt = rt, Img = img });
            }
        }
    }
}
