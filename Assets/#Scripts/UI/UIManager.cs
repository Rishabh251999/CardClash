using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CardClash
{
    public class UIManager : MonoBehaviour
    {
        #region Script References

        [Header("Script References")]
        [SerializeField] private SettingsSO _settings;

        #endregion

        #region UI References

        [Header("UI References")]
        [Space(5f)]
        [SerializeField] private List<PanelEntry> _panels;
        [SerializeField] private float _fadeDuration = 0.25f;
        [SerializeField] private float _fadeInDelay = 0.1f;

        [Header("Scale Transition")]
        [Tooltip("Starting/ending scale for a panel when it is hidden (1 = no scale effect).")]
        [SerializeField, Range(0.5f, 1f)] private float _hiddenScale = 0.95f;

        #endregion

        #region Runtime State

        [SerializeField] private float _screenChangeDelay = 0.3f;

        public ScreenType ScreenType { get; private set; }
        public ScreenType PreviousScreenType { get; private set; }

        public event Action<ScreenType> OnStateChanged;
        public event Action<ScreenType> OnScreenOpened;

        private readonly Dictionary<CanvasGroup, Coroutine> _activeFades = new();

        #endregion

        #region Unity Lifecycle

        private void Start()
        {
            if (Application.isBatchMode)
                return;

            _settings.Load();

            var hasSavedUserName = !string.IsNullOrWhiteSpace(_settings.UserName);

            if (hasSavedUserName)
            {
                SetState(ScreenType.Loading);
            }

            else
            {
                SetState(ScreenType.Login);
            }
        }

        #endregion

        public void SetState(ScreenType state)
        {
            if (ScreenType != state)
                PreviousScreenType = ScreenType;

            ScreenType = state;

            StartCoroutine(ChangeStateRoutine(state));      
        }

        private IEnumerator ChangeStateRoutine(ScreenType state)
        {
            if (_screenChangeDelay > 0f)
                yield return new WaitForSeconds(_screenChangeDelay);

            foreach (var entry in _panels)
            {
                if (entry.CanvasGroup == null)
                    continue;

                var visible = entry.ScreenType == state;
                StopExistingFade(entry.CanvasGroup);

                _activeFades[entry.CanvasGroup] = visible
                    ? StartCoroutine(FadeInDelayed(entry.CanvasGroup, entry.ScreenType))
                    : StartCoroutine(FadeCanvasGroup(entry.CanvasGroup, false));
            }

            OnStateChanged?.Invoke(state);
        }

        private void StopExistingFade(CanvasGroup group)
        {
            if (_activeFades.TryGetValue(group, out var running) && running != null)
                StopCoroutine(running);
        }

        private IEnumerator FadeInDelayed(CanvasGroup group, ScreenType screenType)
        {
            yield return FadeCanvasGroup(group, true);

            OnScreenOpened?.Invoke(screenType);
        }

        private IEnumerator FadeCanvasGroup(CanvasGroup group, bool visible)
        {
            yield return new WaitForSeconds(_fadeInDelay);

            var startAlpha = group.alpha;
            var targetAlpha = visible ? 1f : 0f;

            var startScale = group.transform.localScale;
            var targetScale = visible ? Vector3.one : Vector3.one * _hiddenScale;

            if (visible)
                group.blocksRaycasts = true;
            else
                group.interactable = false;

            float elapsed = 0f;
            while (elapsed < _fadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _fadeDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                group.alpha = Mathf.Lerp(startAlpha, targetAlpha, smoothT);
                group.transform.localScale = Vector3.Lerp(startScale, targetScale, smoothT);

                yield return null;
            }

            group.alpha = targetAlpha;
            group.transform.localScale = targetScale;
            group.interactable = visible;
            group.blocksRaycasts = visible;

            _activeFades[group] = null;
        }
    }
}