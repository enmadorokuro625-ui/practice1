using System.Data;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace WorkoutTracker.Controllers;

[ApiController]
[Route("api/activities")]
public sealed class ActivitiesController(TrackerDb db) : ControllerBase
{
    /// <summary>Получить активности за всё время, день (date=YYYY-MM-DD) или месяц (month=YYYY-MM).</summary>
    [HttpGet]
    [ProducesResponseType<List<ActivityView>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    public async Task<ActionResult<List<ActivityView>>> GetAll(string? date, string? month, CancellationToken ct)
    {
        if (date is not null && month is not null)
            return Problem(statusCode: 400, detail: "Выберите либо дату, либо месяц.");
        var rows = db.Activities.AsNoTracking();
        if (date is not null)
        {
            if (!TryDate(date, out var day))
                return Problem(statusCode: 400, detail: "Дата должна иметь формат YYYY-MM-DD.");
            rows = rows.Where(x => x.Date == day);
        }
        if (month is not null)
        {
            if (month.Length != 7 || !TryDate(month + "-01", out var from))
                return Problem(statusCode: 400, detail: "Месяц должен иметь формат YYYY-MM.");
            var through = from.AddDays(DateTime.DaysInMonth(from.Year, from.Month) - 1);
            rows = rows.Where(x => x.Date >= from && x.Date <= through);
        }
        return await rows.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id)
            .Select(x => new ActivityView(x.Id, x.Date, x.Minutes, x.Notes, x.ExerciseId)).ToListAsync(ct);
    }

    /// <summary>Получить сумму минут и цвет стикера дня: yellow, green или red.</summary>
    [HttpGet("summary")]
    [ProducesResponseType<DaySummary>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    public async Task<ActionResult<DaySummary>> Summary(string? date, CancellationToken ct)
    {
        if (!TryDate(date, out var day))
            return Problem(statusCode: 400, detail: "Укажите дату в формате YYYY-MM-DD.");
        var total = await Total(day, null, ct);
        return new DaySummary(day, total, total < 30 ? "yellow" : total <= 90 ? "green" : "red");
    }

    /// <summary>Получить запись об активности по идентификатору.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ActivityView>(200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ActivityView>> Get(int id, CancellationToken ct)
    {
        var row = await db.Activities.FindAsync([id], ct);
        if (row is null) return NotFound();
        return ViewOf(row);
    }

    /// <summary>Записать активность для активного упражнения. Лимит дня: 1440 минут.</summary>
    [HttpPost]
    [ProducesResponseType<ActivityView>(201)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<ActivityView>> Create(ActivityInput input, CancellationToken ct)
    {
        return await Write(null, input, ct);
    }

    /// <summary>Изменить активность. Если исходное упражнение неактивно, его нельзя заменить.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ActivityView>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<ActivityView>> Update(int id, ActivityInput input, CancellationToken ct)
    {
        return await Write(id, input, ct);
    }

    /// <summary>Удалить запись об активности.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var row = await db.Activities.FindAsync([id], ct);
        if (row is null) return NotFound();
        db.Activities.Remove(row);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<ActionResult<ActivityView>> Write(int? id, ActivityInput input, CancellationToken ct)
    {
        if (input.Date is not DateOnly day)
            return Problem(statusCode: 400, detail: "Дата обязательна.");
        if (input.Minutes <= 0 || input.Minutes > 1440)
            return Problem(statusCode: 400, detail: "Длительность должна быть больше 0 и не больше 1440 минут.");

        // В SQLite обычная serializable-транзакция берёт блокировку записи до чтения суммы.
        // Иначе два запроса могли бы одновременно пройти проверку лимита дня.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var row = id is int rowId
            ? await db.Activities.Include(x => x.Exercise).SingleOrDefaultAsync(x => x.Id == rowId, ct)
            : new Activity();
        if (row is null) return NotFound();

        if (id is null || row.ExerciseId != input.ExerciseId)
        {
            if (id is not null && !row.Exercise.IsActive)
                return Problem(statusCode: 409, detail: "Исходное упражнение неактивно. Поле нельзя изменить.");
            var exercise = await db.Exercises.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.ExerciseId, ct);
            if (exercise is null || !exercise.IsActive)
                return Problem(statusCode: 400, detail: "Можно выбрать только существующее активное упражнение.");
        }

        // При редактировании не учитываем старую длительность этой же записи.
        if (await Total(day, id, ct) + input.Minutes > 1440)
            return Problem(statusCode: 409, detail: "Общая длительность за один день не может превышать 1440 минут.");

        row.Date = day;
        row.Minutes = input.Minutes;
        row.ExerciseId = input.ExerciseId;
        row.Notes = input.Notes?.Trim();
        if (id is null) db.Activities.Add(row);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (id is null) return CreatedAtAction(nameof(Get), new { id = row.Id }, ViewOf(row));
        return ViewOf(row);
    }

    private async Task<decimal> Total(DateOnly day, int? exceptId, CancellationToken ct)
    {
        // EF Core / SQLite не суммирует decimal на стороне БД; считаем точно в C#.
        var query = db.Activities.AsNoTracking().Where(x => x.Date == day);
        if (exceptId is int id) query = query.Where(x => x.Id != id);
        return (await query.Select(x => x.Minutes).ToListAsync(ct)).Sum();
    }

    private static bool TryDate(string? date, out DateOnly day) =>
        DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    private static ActivityView ViewOf(Activity x) => new(x.Id, x.Date, x.Minutes, x.Notes, x.ExerciseId);
}
