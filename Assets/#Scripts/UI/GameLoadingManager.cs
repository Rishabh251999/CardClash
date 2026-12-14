
using DG.Tweening;
using Mirror;
using System.Collections;
using TMPro;
using UnityEngine;

namespace CardClash
{
    public class GameLoadingManager : MonoBehaviour
    {
        #region Constants

        private const float RotationSpeed = 45f;
        private const float MessageChangeInterval = 1.5f;

        private static readonly string[] Messages =
        {
            "Joining your match...",
            "Almost there...",
            "Loading your cards..."
        };

        #endregion

        #region Inspector References

        [Header("Scripts References")]
        [SerializeField] private UIManager _uiManager;

        [Header("UI References")]
        [SerializeField] private TextMeshProUGUI _descriptionText;

        [Header("GameObject References")]
        [SerializeField] private GameObject _ringGameObject;

        #endregion

        #region Runtime State

        private Transform _ringTransform;
        private Coroutine _loadingCoroutine;
        private WaitForSeconds _messageWait;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _ringTransform = _ringGameObject.transform;

            _messageWait = new(MessageChangeInterval);

            _uiManager.OnScreenOpened += HandleScreenOpened;
        }

        private void OnDestroy()
        {
            _uiManager.OnScreenOpened -= HandleScreenOpened;
        }

        private void Update()
        {
            if (_loadingCoroutine == null)
                return;

            _ringTransform.Rotate(0f, 0f, -RotationSpeed * Time.deltaTime);
        }

        private void HandleScreenOpened(ScreenType screenType)
        {
            if (screenType == ScreenType.GameLoading)
            {
                StartLoading();
                return;
            }

            StopLoading();
        }

        private void StartLoading()
        {
            StopLoading();

            _loadingCoroutine = StartCoroutine(ChangeLoadingMessage());
        }

        private void StopLoading()
        {
            if (_loadingCoroutine == null)
                return;

            StopCoroutine(_loadingCoroutine);
            _loadingCoroutine = null;
        }

        private IEnumerator ChangeLoadingMessage()
        {
            foreach (var message in Messages)
            {
                _descriptionText.text = message;

                yield return _messageWait;
            }

            _loadingCoroutine = null;

            DOVirtual.DelayedCall(0.25f, StartGame);
        }

        private void StartGame()
        {
            if (!NetworkClient.active || !NetworkClient.isConnected)
            {
                Debug.LogWarning("Cannot start game: Client is not connected.");
                return;
            }

            NetworkClient.Send(new ServerRoomMessage
            {
                serverRoomOperation = ServerRoomOperation.Start
            });
        }

        #endregion
    }
}
