using DG.Tweening;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

namespace CardClash
{
    public class MainScreenManager : MonoBehaviour
    {
        #region Scripts References

        [SerializeField] private UIManager _uiManager;

        #endregion

        #region UI References

        [Header("UI References")]
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _joinRoomButton;
        [SerializeField] private Button _createRoomButton;
        [SerializeField] private Button _quickMatchButton;

        #endregion

        #region Runtime State

        private ScreenType _previousState;

        #endregion

        #region Unity Lifecycle

        private void Start()
        {
            if (_uiManager is { })
                _uiManager.OnStateChanged += OnStateChanged;

            _settingsButton.AddListenerSafe(OnSettingsButtonClick);
            _joinRoomButton.AddListenerSafe(OnJoinRoomButtonClick);
            _createRoomButton.AddListenerSafe(OnCreateRoomButtonClick);
            _quickMatchButton.AddListenerSafe(OnQuickMatchButtonClick);
        }

        private void OnDestroy()
        {
            if (_uiManager is { })
                _uiManager.OnStateChanged -= OnStateChanged;

            _settingsButton.RemoveListenerSafe(OnSettingsButtonClick);
            _joinRoomButton.RemoveListenerSafe(OnJoinRoomButtonClick);
            _createRoomButton.RemoveListenerSafe(OnCreateRoomButtonClick);
            _quickMatchButton.RemoveListenerSafe(OnQuickMatchButtonClick);
        }

        private void SettingsIconRotation()
        {
            var transform = _settingsButton.transform.eulerAngles;

            _settingsButton.transform.DORotate(new Vector3(transform.x, transform.y, transform.z - 360f), 0.25f, 
                RotateMode.FastBeyond360).SetEase(Ease.InOutSine);
        }

        private void OnStateChanged(ScreenType newState)
        {
            if (newState is ScreenType.MainScreen && _previousState is ScreenType.Settings)
                SettingsIconRotation();

            _previousState = newState;
        }

        private void OnSettingsButtonClick()
        {
            AudioManager.Instance.PlaySoundEffect("ui_click");

            SettingsIconRotation();

            _uiManager.SetState(ScreenType.Settings);
        }

        private void OnJoinRoomButtonClick()
        {
            AudioManager.Instance.PlaySoundEffect("ui_click");

            _uiManager.SetState(ScreenType.Lobby);
        }

        private void OnCreateRoomButtonClick()
        {
            AudioManager.Instance.PlaySoundEffect("ui_click");

            _uiManager.SetState(ScreenType.RoomInfo);
        }

        private void OnQuickMatchButtonClick()
        {
            AudioManager.Instance.PlaySoundEffect("ui_click");

            _uiManager.SetState(ScreenType.MatchFound);

            NetworkClient.Send(new ServerRoomMessage
            {
                serverRoomOperation = ServerRoomOperation.QuickMatchJoin
            });
        }


        #endregion
    }
}
