using Mirror;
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

        private const string matchFoundText = "match found!";
        private const string findingMatchText = "Finding Match";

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

        #endregion

        #region GameObject References

        [Header("GameObject References")]
        [Space(5f)]
        [SerializeField] private GameObject _playerList;
        [SerializeField] private GameObject _matchFindingGameObject;
        [SerializeField] private GameObject _matchMakingRingGameObject;

        #endregion

        #region Runtime References

        [SerializeField] private float _matchFindingRotationSpeed = 180f;

        #endregion

        #region Runtime State

        private bool _isCountingDown;

        private int _lastDisplayedSecond = -1;

        private float _popElapsed;

        private NetworkTimer _countdownTimer;

        private readonly List<MatchMakingPlayerGUI> _slots = new();

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if(_matchMakingRingGameObject.activeSelf)
                _matchMakingRingGameObject.SetActive(true);

            if(_matchFindingGameObject.activeSelf)
                _matchFindingGameObject.SetActive(true);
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
            if (!_isCountingDown)
            {
                // Rotate while searching for a match.
                if (_matchMakingRingGameObject.activeSelf)
                {
                    _matchMakingRingGameObject.transform.Rotate(Vector3.forward,
                        -_matchFindingRotationSpeed * Time.deltaTime);
                }

                return;
            }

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
        internal void SetText() => _titleText.SetText(findingMatchText);


        [ClientCallback]
        public void RefreshMatchmakingPlayers(PlayerRoomInfo[] playerInfo)
        {
            if(playerInfo is not { Length: > 0 })
            {
                Debug.LogWarning("No player info received for matchmaking players.");
            }

            _titleText.SetText(matchFoundText);
            _matchFindingGameObject.SetActive(false);
            _matchMakingRingGameObject.SetActive(false);

            while (_slots.Count < RequiredPlayers)
                _slots.Add(Instantiate(_playerGUI, _playerList.transform, false));

            for (var i = 0; i < _slots.Count; i++)
                if (i < playerInfo.Length)
                    _slots[i].SetPlayerInfo(playerInfo[i]);
        }

        #endregion
    }
}