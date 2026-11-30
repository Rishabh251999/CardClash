using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardClash
{
    public class MatchMakingPlayerGUI : MonoBehaviour
    {
        #region UI References

        [Header("UI References")]
        [SerializeField] private Image _playerAvatarImage;
        [Space(2.5f)]
        [SerializeField] private TextMeshProUGUI _playerNameText;

        #endregion
    }
}