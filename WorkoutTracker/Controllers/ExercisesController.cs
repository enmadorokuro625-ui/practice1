using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace WorkoutTracker.Controllers;

[ApiController]
[Route("api/exercises")]
public sealed class ExercisesController(TrackerDb db) : ControllerBase
{
    /// <summary>Получить упражнения. Для списка выбора передайте activeOnly=true.</summary>
    [HttpGet]
    public Task<List<ExerciseView>> GetAll([FromQuery] bool activeOnly, CancellationToken ct)
    {
        var rows = db.Exercises.AsNoTracking();
        if (activeOnly) rows = rows.Where(x => x.IsActive);
        return rows.OrderBy(x => x.Id)
            .Select(x => new ExerciseView(x.Id, x.Name, x.ProgramId, x.IsActive)).ToListAsync(ct);
    }

    /// <summary>Получить упражнение по идентификатору.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ExerciseView>(200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ExerciseView>> Get(int id, CancellationToken ct)
    {
        var row = await db.Exercises.FindAsync([id], ct);
        if (row is null) return NotFound();
        return ViewOf(row);
    }

    /// <summary>Добавить упражнение в существующую программу.</summary>
    [HttpPost]
    [ProducesResponseType<ExerciseView>(201)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    public async Task<ActionResult<ExerciseView>> Create(ExerciseInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await db.Programs.AnyAsync(x => x.Id == input.ProgramId, ct))
            return Problem(statusCode: 400, detail: "Программа не существует.");
        var row = new Exercise { Name = input.Name.Trim(), ProgramId = input.ProgramId, IsActive = input.IsActive };
        db.Exercises.Add(row);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = row.Id }, ViewOf(row));
    }

    /// <summary>Изменить упражнение, его программу или признак активности.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ExerciseView>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ExerciseView>> Update(int id, ExerciseInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await db.Exercises.FindAsync([id], ct);
        if (row is null) return NotFound();
        if (!await db.Programs.AnyAsync(x => x.Id == input.ProgramId, ct))
            return Problem(statusCode: 400, detail: "Программа не существует.");
        row.Name = input.Name.Trim();
        row.ProgramId = input.ProgramId;
        row.IsActive = input.IsActive;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ViewOf(row);
    }

    /// <summary>Удалить упражнение, если для него ещё нет исторических записей.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var row = await db.Exercises.FindAsync([id], ct);
        if (row is null) return NotFound();
        db.Exercises.Remove(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            return Problem(statusCode: 409,
                detail: "У упражнения есть история. Снимите признак активности, чтобы её сохранить.");
        }
        return NoContent();
    }

    private static ExerciseView ViewOf(Exercise x) => new(x.Id, x.Name, x.ProgramId, x.IsActive);
}
