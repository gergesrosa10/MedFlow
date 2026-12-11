using MedFlow.Data;
using MedFlow.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Services;

/// <summary>
/// Atomic slot capacity updates. Each is one UPDATE statement, so two people booking the last
/// place at the same moment cannot both succeed (BR-39, NFR-04, NFR-13).
/// </summary>
public static class SlotCapacity
{
    public static async Task<bool> TryReserveAsync(ApplicationDbContext db, int slotId)
    {
        var rows = await db.AppointmentSlots
            .Where(s => s.SlotID == slotId && s.SlotStatus == SlotStatus.Available && s.AvailableCapacity > 0)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableCapacity, x => x.AvailableCapacity - 1));
        if (rows == 0) return false;
        await db.AppointmentSlots
            .Where(s => s.SlotID == slotId && s.AvailableCapacity == 0 && s.SlotStatus == SlotStatus.Available)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.SlotStatus, SlotStatus.Full));
        return true;
    }

    public static async Task ReleaseAsync(ApplicationDbContext db, int slotId)
    {
        await db.AppointmentSlots.Where(s => s.SlotID == slotId && s.AvailableCapacity < s.Capacity)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableCapacity, x => x.AvailableCapacity + 1));
        await db.AppointmentSlots.Where(s => s.SlotID == slotId && s.SlotStatus == SlotStatus.Full && s.AvailableCapacity > 0)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.SlotStatus, SlotStatus.Available));
    }
}
