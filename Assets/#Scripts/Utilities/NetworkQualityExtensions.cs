using Mirror;

namespace CardClash
{
    public static class NetworkQualityExtensions
    {
        private const double FairRttThreshold = 0.15f;
        private const double PoorRttThreshold = 0.35;

        internal static NetworkQuality GetQuality(this NetworkConnectionToClient conn)
        {
            var rtt = conn?.rtt ?? 0;

            if (rtt >= PoorRttThreshold)
                return NetworkQuality.Poor;

            if (rtt >= FairRttThreshold)
                return NetworkQuality.Fair;

            return NetworkQuality.Good;
        }

        internal static void SendWithQuality(this NetworkConnectionToClient conn, ClientRoomMessage msg)
        {
            msg.rtt = conn.rtt;
            msg.connectionQuality = conn.GetQuality();
            conn.Send(msg);
        }
    }
}
