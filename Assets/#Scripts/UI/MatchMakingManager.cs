using DG.Tweening;
using Mirror;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardClash
{
    public class MatchMakingManager : MonoBehaviour
    {
        #region Constants

        private const int RequiredPlayers = 4;

        private const float PopDuration = 0.3f;
        private const float PopStartScale = 1.6f;
        private const float RotationSpeed = 60f;

        private const string matchFoundText = "match found!";
        private const string findingMatchText = "Finding Match";

        private const float CanvasFadeDuration = 0.5f;

        #endregion

        #region Scripts References

        [Header("Scripts References")]
        [SerializeField] private UIManager _uiManager;
        [SerializeField] private MatchMakingPlayerGUI _playerGUI;

        #endregion

        #region UI References

        [Header("UI References")]
        [Space(5f)]
        [SerializeField] private Button _cancelButton;
        [Space(2.5f)]
        [SerializeField] private TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshProUGUI _timerText;
        [Space(2.5f)]
        [SerializeField] private CanvasGroup _findingMatch;
        [SerializeField] private CanvasGroup _matchFound;

        #endregion

        #region GameObject References

        [Header("GameObject References")]
        [Space(5f)]
        [SerializeField] private GameObject _playerList;

        #endregion

        #region Transform References

        [Header("Transform References")]

        [Space(5f)]
        [SerializeField] private Transform _ring;

        #endregion

        #region Runtime State

        private bool _isCountingDown;
        private bool _isSearching;

        private int _lastDisplayedSecond = -1;

        private float _popElapsed;

        private NetworkTimer _countdownTimer;

        private Coroutine _findingMatchFadeRoutine;
        private Coroutine _matchFoundFadeRoutine;

        private readonly List<MatchMakingPlayerGUI> _slots = new();

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            ApplyCanvasGroupImmediate(_findingMatch, true);
            ApplyCanvasGroupImmediate(_matchFound, false);
        }

        private void Start()
        {
            _cancelButton.AddListenerSafe(OnCancelButtonClicked);
        }

        private void OnDestroy()
        {
            _cancelButton.RemoveListenerSafe(OnCancelButtonClicked);
        }

        [ClientCallback]
        private void Update()
        {
            if (_isSearching)
                _ring.Rotate(0f, 0f, -RotationSpeed * Time.deltaTime);

            if (!_isCountingDown)
                return;

            var remaining = Mathf.Max(0f, _countdownTimer.RemainingTime);
            var displaySecond = Mathf.CeilToInt(remaining);

            if (displaySecond != _lastDisplayedSecond)
            {
                _lastDisplayedSecond = displaySecond;
                _timerText.SetText("{0}", displaySecond);
                _popElapsed = 0f;
            }

            if (_popElapsed < PopDuration)
            {
                _popElapsed += Time.deltaTime;

                var t = Mathf.Clamp01(_popElapsed / PopDuration);
                var scale = Mathf.Lerp(PopStartScale, 1f, 1f - (1f - t) * (1f - t));

                _timerText.rectTransform.localScale = Vector3.one * scale;
            }

            if (_countdownTimer.HasExpired)
                _isCountingDown = false;
        }

        private void OnCancelButtonClicked()
        {
            NetworkClient.Send(new ServerRoomMessage
            {
                serverRoomOperation = ServerRoomOperation.QuickMatchCancel
            });
        }

        private void ApplyCanvasGroupImmediate(CanvasGroup canvasGroup, bool isVisible)
        {
            canvasGroup.alpha = isVisible ? 1f : 0f;
            canvasGroup.interactable = isVisible;
            canvasGroup.blocksRaycasts = isVisible;
        }

        private void FadeCanvasGroupTo(CanvasGroup canvasGroup, bool isVisible, ref Coroutine routine)
        {
            if (routine != null)
                StopCoroutine(routine);

            routine = StartCoroutine(FadeCanvasGroupRoutine(canvasGroup, isVisible));
        }

        private IEnumerator FadeCanvasGroupRoutine(CanvasGroup canvasGroup, bool isVisible)
        {
            var startAlpha = canvasGroup.alpha;
            var targetAlpha = isVisible ? 1f : 0f;

            if (isVisible)
                canvasGroup.blocksRaycasts = true;
            else
                canvasGroup.interactable = false;

            var elapsed = 0f;

            while (elapsed < CanvasFadeDuration)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / CanvasFadeDuration));

                yield return null;
            }

            canvasGroup.alpha = targetAlpha;
            canvasGroup.interactable = isVisible;
            canvasGroup.blocksRaycasts = isVisible;
        }

        #endregion

        #region Client Methods

        [ClientCallback]
        internal void StartCountdown(double startTime, float duration)
        {
            _countdownTimer = new(startTime, duration);
            _isCountingDown = true;
            _lastDisplayedSecond = -1;
            _popElapsed = 0f;
        }

        [ClientCallback]
        internal void SetText()
        {
            _titleText.SetText(findingMatchText);
            FadeCanvasGroupTo(_findingMatch, true, ref _findingMatchFadeRoutine);
            FadeCanvasGroupTo(_matchFound, false, ref _matchFoundFadeRoutine);

            _isSearching = true;
        }


        [ClientCallback]
        public void RefreshMatchmakingPlayers(PlayerRoomInfo[] playerInfo)
        {
            if(playerInfo is not { Length: > 0 })
            {
                Debug.LogWarning("No player info received for matchmaking players.");
            }

            _titleText.SetText(matchFoundText);
            _isSearching = false;

            FadeCanvasGroupTo(_findingMatch, false, ref _findingMatchFadeRoutine);
            FadeCanvasGroupTo(_matchFound, true, ref _matchFoundFadeRoutine);

            while (_slots.Count < RequiredPlayers)
                _slots.Add(Instantiate(_playerGUI, _playerList.transform, false));

            for (var i = 0; i < _slots.Count; i++)
                if (i < playerInfo.Length)
                    _slots[i].SetPlayerInfo(playerInfo[i]);
        }

        #endregion
    }
}