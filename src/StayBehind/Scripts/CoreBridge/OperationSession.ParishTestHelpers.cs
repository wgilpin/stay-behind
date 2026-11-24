using StayBehind.Core;

namespace StayBehind.CoreBridge;

public partial class OperationSession
{
    public bool EquipArmouryPe8ForTest(string actorId)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return false;
        }

        var snap = _coordinator.AdjustSoldierOrdnance(actorId, LoadoutOrdnanceKind.DelayPe8, 1);
        NotifyChanged();
        if (snap.Roster == null)
        {
            return false;
        }

        for (int i = 0; i < snap.Roster.Length; i++)
        {
            if (snap.Roster[i].Id == actorId)
            {
                return snap.Roster[i].Loadout.DelayPe8Charges > 0;
            }
        }

        return false;
    }
}
