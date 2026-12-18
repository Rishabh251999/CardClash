using Mirror;
using System.Collections;
using UnityEngine;

namespace CardClash
{
    public class CardPlayerController : NetworkBehaviour
    {
        #region Constants/Readonly

        #endregion

        #region Unity Lifecycle

        public override void OnStartLocalPlayer()
        {
            if (CardGameController.Instance != null)
                CardGameController.Instance.RefreshTurnDependentUI();
        }

        public void TryPlayCard(Card card)
        {
            if (!isLocalPlayer)
                return;

            var gameController = CardGameController.Instance;

            if (!gameController.IsMyTurn())
                return;

            if (card.CardData.Type is CardType.Wild or CardType.WildDrawFour)
            {
                card.SetInteractable(false); // prevent double-clicks while choosing

                StartCoroutine(ShowColorPickerDelayed(card, gameController));
                return;
            }

            SendPlay(card, CardColor.None);
        }

        private IEnumerator ShowColorPickerDelayed(Card card, CardGameController controller)
        {
            yield return card.SettleInDropZone(controller.CardTargetTransform);

            controller.ShowColorPicker(chosenColor => SendPlay(card, chosenColor), card);
        }

        private void SendPlay(Card card, CardColor chosenColor)
        {
            card.BeginReturnWatch();

            NetworkClient.Send(new ServerDeckMessage
            {
                serverDeckOperation = ServerDeckOperation.PlayCard,
                Card = card.CardData,
                chosenWildColor = chosenColor
            });

            var gameController = CardGameController.Instance;

            card.PlayTowards(gameController.CardTargetTransform, gameController._canvas.transform);
        }

        #endregion
    }
}