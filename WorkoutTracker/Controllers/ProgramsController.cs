using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace WorkoutTracker.Controllers;

[ApiController]
[Route("api/programs")]
public sealed class ProgramsController(TrackerDb db) : ControllerBase
{
    /// <summary>Получить все тренировочные программы.</summary>
    [HttpGet]
    public Task<List<ProgramView>> GetAll(CancellationToken ct) =>
        db.Programs.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new ProgramView(x.Id, x.Name, x.Type, x.IsActive)).ToListAsync(ct);

    /// <summary>Получить тренировочную программу по идентификатору.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ProgramView>(200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ProgramView>> Get(int id, CancellationToken ct)
    {
        var row = await db.Programs.FindAsync([id], ct);
        if (row is null) return NotFound();
        return ViewOf(row);
    }

    /// <summary>Добавить тренировочную программу.</summary>
    [HttpPost]
    [ProducesResponseType<ProgramView>(201)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    public async Task<ActionResult<ProgramView>> Create(ProgramInput input, CancellationToken ct)
    {
        var row = new TrainingProgram { Name = input.Name.Trim(), Type = input.Type.Trim(), IsActive = input.IsActive };
        db.Programs.Add(row);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = row.Id }, ViewOf(row));
    }

    /// <summary>Изменить название, тип или признак активности программы.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ProgramView>(200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ProgramView>> Update(int id, ProgramInput input, CancellationToken ct)
    {
        var row = await db.Programs.FindAsync([id], ct);
        if (row is null) return NotFound();
        row.Name = input.Name.Trim();
        row.Type = input.Type.Trim();
        row.IsActive = input.IsActive;
        await db.SaveChangesAsync(ct);
        return ViewOf(row);
    }

    /// <summary>Удалить программу без привязанных упражнений.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var row = await db.Programs.FindAsync([id], ct);
        if (row is null) return NotFound();
        db.Programs.Remove(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            return Problem(statusCode: 409,
                detail: "К программе привязаны упражнения. Сначала перенесите или удалите их.");
        }
        return NoContent();
    }

    private static ProgramView ViewOf(TrainingProgram x) => new(x.Id, x.Name, x.Type, x.IsActive);
}
