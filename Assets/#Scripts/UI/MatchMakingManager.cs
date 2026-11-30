using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardClash
{
    public class MatchMakingManager : MonoBehaviour
    {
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
        [SerializeField] private TextMeshProUGUI _timerText;

        #endregion

        #region Unity Lifecycle

        private void Start()
        {
            _cancelButton.onClick.AddListener(OnCancelButtonClicked);
        }

        private void OnDestroy()
        {
            _cancelButton.onClick.RemoveListener(OnCancelButtonClicked);
        }

        private void OnCancelButtonClicked()
        {
            _uiManager.SetState(ScreenType.MainScreen);
        }

        #endregion
    }
}