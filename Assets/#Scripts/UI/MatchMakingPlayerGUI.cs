using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardClash
{
    public class MatchMakingPlayerGUI : MonoBehaviour
    {
        #region Constants

        private const string AvatarsResourcePath = "Avatars/";

        #endregion

        #region UI References

        [Header("UI References")]
        [SerializeField] private Image _playerAvatarImage;
        [Space(2.5f)]
        [SerializeField] private TextMeshProUGUI _playerNameText;

        #endregion

        #region Client Methods

        [ClientCallback]
        internal void SetPlayerInfo(PlayerRoomInfo info)
        {
            Debug.Log($"Player Info: {JsonUtility.ToJson(info)}");

            _playerNameText.SetText(info.playerName);

            SetAvatar(info.avatarId);
        }

        private void SetAvatar(int avatarIndex)
        {
            if (_playerAvatarImage == null) return;

            var sprite = Resources.Load<Sprite>($"{AvatarsResourcePath}{avatarIndex}");
            if (sprite != null)
                _playerAvatarImage.sprite = sprite;
        }

        #endregion
    }
}