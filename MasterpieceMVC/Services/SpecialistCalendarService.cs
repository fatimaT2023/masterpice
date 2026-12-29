using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services;

/// <summary>One square of the month: the sessions, the working hours and the note pinned on it.</summary>
public record MonthDay(DateOnly Date, bool Inside, TimeOnly? From, TimeOnly? To, List<DaySession> Sessions, SpecialistDayNote? Note);

/// <summary>One sheet of the pad: six weeks, from Sunday.</summary>
public record MonthSheet(DateOnly First, MonthDay[] Days)
{
    public IEnumerable<MonthDay> Inside => Days.Where(d => d.Inside);
}

/// <param name="Under">The sheet that shows when the first one is torn off.</param>
/// <param name="Open">The day that is open on the sheet, if there is one.</param>
/// <param name="Pin">An empty note waits on the open day.</param>
public record CalendarModel(MonthSheet Sheet, MonthSheet Under, MonthDay Picked, MonthDay? Open, bool Pin)
{
    public static string Key(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}

/// <summary>The month of a specialist as a tear-off calendar, and the private notes pinned on it (Views/Specialist/ScheduleMonth.cshtml).</summary>
public class SpecialistCalendarService(ApplicationDbContext db, SpecialistDayService day)
{
    public const int MaxText = 84;
    /// <summary>The colours of the paper. Their values are in specialist-calendar.css.</summary>
    public static readonly (string Key, Words Name)[] Colours =
        [("lemon", new("Yellow", "أصفر")), ("peach", new("Peach", "خوخي")), ("mint", new("Mint", "نعناعي")), ("sky", new("Sky blue", "سماوي"))];

    /// <summary>About three years each way; an address with a wrong or far date opens today.</summary>
    public static bool InReach(DateOnly d) => Math.Abs(d.DayNumber - DateOnly.FromDateTime(DateTime.Now).DayNumber) <= 1000;

    public async Task<CalendarModel> MonthAsync(Specialist me, string? month, string? open, bool pin)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        DateOnly? opened = BookingService.TryDate(open, out var o) && InReach(o) ? o : null;
        var first = opened ?? (BookingService.TryDate(month + "-01", out var m) && InReach(m) ? m : today);
        first = new(first.Year, first.Month, 1);

        var start = Sunday(first);
        var end = Sunday(first.AddMonths(1)).AddDays(42);
        var sessions = (await day.SessionsAsync(me.SpecialistId)).Select(x => x.Card).Where(c => !c.IsOff && c.Date >= start && c.Date < end).ToLookup(c => c.Date);
        var hours = (await db.SpecialistAvailabilities.AsNoTracking().Where(a => a.SpecialistId == me.SpecialistId).ToListAsync()).ToLookup(h => h.DayOfWeek);
        var notes = await db.SpecialistDayNotes.AsNoTracking().Where(n => n.SpecialistId == me.SpecialistId && n.Day >= start && n.Day < end).ToDictionaryAsync(n => n.Day);

        MonthSheet Sheet(DateOnly of) => new(of, Enumerable.Range(0, 42).Select(Sunday(of).AddDays).Select(d => new MonthDay(d, d.Month == of.Month,
            hours[d.DayOfWeek].Select(h => (TimeOnly?)h.StartTime).Min(), hours[d.DayOfWeek].Select(h => (TimeOnly?)h.EndTime).Max(),
            sessions[d].OrderBy(s => s.Start).ToList(), notes.GetValueOrDefault(d))).ToArray());

        var sheet = Sheet(first);
        var inside = sheet.Inside.ToList();
        return new(sheet, Sheet(first.AddMonths(1)), inside.Find(d => d.Date == (opened ?? today)) ?? inside[0], inside.Find(d => d.Date == opened), pin);

        static DateOnly Sunday(DateOnly d) => d.AddDays(-(int)d.DayOfWeek);
    }

    /// <summary>Pins, changes or (with an empty text) takes away the note of a day.</summary>
    public async Task<bool> SaveNoteAsync(Specialist me, string? day, string? text, string? colour)
    {
        if (!BookingService.TryDate(day, out var date) || !InReach(date)) return false;
        text = string.Join('\n', (text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l != ""));
        if (text.Length > MaxText) return false;
        if (!Colours.Any(c => c.Key == colour)) colour = Colours[0].Key;

        var note = await db.SpecialistDayNotes.FirstOrDefaultAsync(n => n.SpecialistId == me.SpecialistId && n.Day == date);
        if (text == "") { if (note != null) db.SpecialistDayNotes.Remove(note); }
        else
        {
            if (note == null) db.SpecialistDayNotes.Add(note = new() { SpecialistId = me.SpecialistId, Day = date });
            (note.Text, note.Colour, note.UpdatedAt) = (text, colour!, DateTime.UtcNow);
        }
        await db.SaveChangesAsync();
        return true;
    }
}
