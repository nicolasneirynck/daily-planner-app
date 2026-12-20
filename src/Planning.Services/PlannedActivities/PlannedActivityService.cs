using Microsoft.EntityFrameworkCore;
using Planning.Domain.PlannedActivities;
using Planning.Persistence;
using Planning.Persistence.PlannedActivities;
using Planning.Services.Identity;
using Planning.Shared.PlannedActivities;
using Planning.Shared.Identity;

namespace Planning.Services.PlannedActivities;

public class PlannedActivityService(
    ApplicationDbContext dbContext,
    ISessionContextProvider sessionContextProvider) : IPlannedActivityService
{
    public async Task<Result<PlannedActivityDetailsDto>> GetActivityAsync(
        int activityId, CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();

        if (string.IsNullOrWhiteSpace(userId))
            return Result<PlannedActivityDetailsDto>.Unauthorized();

        var activity = await dbContext.PlannedActivities
            .AsNoTracking()
            .Where(activity => // in SQL eerst join en dan where, maar hier is het leesbaarder om omgekeerd te schrijven. Achter de schermen gebeurt eerst de join.
                activity.Id == activityId &&
                activity.UserId == userId)
            .Join( // JOIN "TimeBlocks" AS timeBlock ON activity."TimeBlockId" = timeBlock."Id" AND activity."UserId" = timeBlock."UserId"
                dbContext.TimeBlocks.AsNoTracking(),
                activity => new { activity.TimeBlockId, activity.UserId },
                timeBlock => new { TimeBlockId = timeBlock.Id, timeBlock.UserId },
                (activity, timeBlock) => new PlannedActivityDetailsDto
                {
                    Id = activity.Id,
                    Name = activity.Name,
                    Description = activity.Description,
                    Date = activity.Date,
                    TimeBlockId = timeBlock.Id,
                    TimeBlockName = timeBlock.Name,
                    StartTime = timeBlock.StartTime,
                    EndTime = timeBlock.EndTime,
                    IsImportant = activity.IsImportant,
                    IsCompleted = activity.IsCompleted
                })
            .SingleOrDefaultAsync(ctx); // null, PlannedActivityDetailsDto of fout (bij meer dan 1 resultaat)

        if (activity is null)
            return Result.NotFound("Planned activity was not found.");

        activity.Steps = await dbContext.PlannedActivitySteps
            .AsNoTracking()
            .Where(step => step.PlannedActivityId == activityId)
            .OrderBy(step => step.SortOrder)
            .Select(step => new PlannedActivityStepDto
            {
                Id = step.Id,
                Name = step.Name,
                SortOrder = step.SortOrder,
                IsCompleted = step.IsCompleted
            })
            .ToListAsync(ctx);

        return Result.Success(activity);
    }

    public async Task<Result<PlannedActivityStepDto>> AddStepAsync(
        int activityId, AddPlannedActivityStepRequest request,
        CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result<PlannedActivityStepDto>.Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = StepRules.NameRequiredMessage
            });

        if (request.Name.Length > StepRules.MaxNameLength)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = StepRules.NameTooLongMessage
            });

        var activity = await dbContext.PlannedActivities
            .Include(item => item.Steps)
            .SingleOrDefaultAsync(item => item.Id == activityId && item.UserId == userId, ctx);

        if (activity is null)
            return Result.NotFound("Planned activity was not found.");

        var step = activity.StepPlan.AddStep(request.Name);
        await dbContext.SaveChangesAsync(ctx);

        return Result.Success(new PlannedActivityStepDto
        {
            Id = step.Id,
            Name = step.Name,
            SortOrder = step.SortOrder,
            IsCompleted = step.IsCompleted
        });
    }

    public async Task<Result<PlannedActivityStepDto>> RestoreStepAsync(
        int activityId, RestoreStepRequest request, CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result<PlannedActivityStepDto>.Unauthorized();

        if (request.OperationId == Guid.Empty)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.OperationId),
                ErrorMessage = "Operation ID is required."
            });

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = StepRules.NameRequiredMessage
            });

        if (request.Name.Length > StepRules.MaxNameLength)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = StepRules.NameTooLongMessage
            });

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ctx);

        // Lock before reading the operation or steps so a waiting retry sees the committed result.
        var activity = await dbContext.PlannedActivities
            .FromSql($"""
                SELECT * FROM "PlannedActivity"
                WHERE "Id" = {activityId} AND "UserId" = {userId}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ctx);

        if (activity is null)
            return Result.NotFound("Planned activity was not found.");

        var operation = await dbContext.StepRestoreOperations.AsNoTracking()
            .SingleOrDefaultAsync(item => item.PlannedActivityId == activityId &&
                                          item.OperationId == request.OperationId, ctx);

        if (operation is not null)
            return await GetRestoredStepAsync(operation, ctx);

        // haal alle bijbehorende stappen van de activiteit op uit de database en laadt ze in activity.Steps
        /*
         * explicit loading in Entity Framework Core
         *
         * Waarom hier pas? Door idempotentiecontrole: wanneer de operatie al is uitgevoerd hoeft de backend het volledige stappenplan niet meer op te halen
         *
         * Wanneer het een nieuwe hersteloperatie is, heeft de backend de bestaande stappen wel nodig om
         * - doelpositie te valideren
         * - herstelde stap op juiste positie in te voegen
         * - de sorteervolgorde van de overige stappen bij te werken
         *
         * Wat is het verschil met de include() die we vaak gebruiken?
         * -> include is eager loading.
         * Met explicit loading stellen we het ophalen van de stappen uit tot we zeker weten dat we ze nodig hebben.
         * Daarnaast ook het voordeel dat we pessimistic locking kunnen toepassen. We kunnen bewust de volgorde van de databasebewerking bepalen:
         * 1. De activiteit ophalen en vergrendelen.
           2. Controleren of de operatie al uitgevoerd is.
           3. Indien nodig de actuele stappen ophalen.
           4. De stap herstellen.
           
           Met Include() zouden we de stappen al bij de eerste bewerking ophalen.
           
           Er is wel een nadeel aan explicit loading. Bij een nieuwe hersteloperatie is een extra databasequery nodig. Het is dus niet automatisch performanter dan eager loading.
           
           De belangrijkste reden om hier explicit loading te gebruiken is de controle over wanneer en onder welke voorwaarden je de gerelateerde gegevens ophaalt.
         */
        await dbContext.Entry(activity).Collection(item => item.Steps).LoadAsync(ctx);

        if (request.TargetPosition < 1 || request.TargetPosition > activity.Steps.Count + 1)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.TargetPosition),
                ErrorMessage = "Target position must be within the step plan."
            });

        var previousSortOrders = activity.Steps.ToDictionary(item => item.Id, item => item.SortOrder);
        var step = activity.StepPlan.InsertStep(
            request.Name, request.IsCompleted, request.TargetPosition);

        foreach (var existingStep in activity.Steps.Where(item => item != step &&
                     item.SortOrder != previousSortOrders[item.Id]))
        {
            await dbContext.PlannedActivitySteps
                .Where(item => item.Id == existingStep.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.SortOrder, existingStep.SortOrder), ctx);

            // ExecuteUpdateAsync heeft de nieuwe SortOrder al opgeslagen; markeer de geladen stap als ongewijzigd zodat SaveChangesAsync die niet opnieuw schrijft. Dit veronderstelt dat er geen andere wijzigingen aan deze stap openstaan.
            dbContext.Entry(existingStep).State = EntityState.Unchanged;
        }

        dbContext.PlannedActivitySteps.Add(step);
        await dbContext.SaveChangesAsync(ctx);
        dbContext.StepRestoreOperations.Add(new StepRestoreOperation(activityId, request.OperationId, step.Id));
        await dbContext.SaveChangesAsync(ctx);
        await transaction.CommitAsync(ctx);

        return Result.Success(new PlannedActivityStepDto
        {
            Id = step.Id,
            Name = step.Name,
            SortOrder = step.SortOrder,
            IsCompleted = step.IsCompleted
        });
    }

    /// <summary>
    /// Retrieves the current state of a previously restored step
    /// when the same restore operation is requested again.
    /// </summary>
    /// <returns>
    /// The current step details, or NotFound if the restored step
    /// has since been deleted.
    /// </returns>
    private async Task<Result<PlannedActivityStepDto>> GetRestoredStepAsync(
        StepRestoreOperation operation, CancellationToken ctx)
    {
        var step = await dbContext.PlannedActivitySteps
            .Where(item => item.PlannedActivityId == operation.PlannedActivityId &&
                           item.Id == operation.RestoredStepId)
            .Select(item => new PlannedActivityStepDto
            {
                Id = item.Id,
                Name = item.Name,
                SortOrder = item.SortOrder,
                IsCompleted = item.IsCompleted
            })
            .SingleOrDefaultAsync(ctx);

        return step is null
            ? Result.NotFound("The restored step was deleted.")
            : Result.Success(step);
    }

    public async Task<Result<PlannedActivityDto>> CreateActivityAsync(
        CreatePlannedActivityRequest request, CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result.Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = PlannedActivityRules.NameRequiredMessage
            });

        if (request.Name.Length > PlannedActivityRules.MaxNameLength)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = PlannedActivityRules.NameTooLongMessage
            });

        if (request.Description?.Length > PlannedActivityRules.MaxDescriptionLength)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Description),
                ErrorMessage = PlannedActivityRules.DescriptionTooLongMessage
            });

        var blockExists = await dbContext.TimeBlocks.AnyAsync(block =>
            block.Id == request.TimeBlockId &&
            block.UserId == userId, ctx);

        if (!blockExists)
            return Result.NotFound("Time block was not found.");

        var activity = new PlannedActivity
        {
            UserId = userId,
            Date = request.Date,
            TimeBlockId = request.TimeBlockId,
            Name = request.Name,
            Description = request.Description,
            IsImportant = request.IsImportant
        };
        dbContext.PlannedActivities.Add(activity);

        await dbContext.SaveChangesAsync(ctx);
        return Result.Success(new PlannedActivityDto
        {
            Id = activity.Id,
            Name = activity.Name,
            Description = activity.Description,
            IsCompleted = activity.IsCompleted,
            IsImportant = activity.IsImportant
        });
    }

    public async Task<Result> UpdateActivityAsync(
        int activityId, UpdatePlannedActivityRequest request,
        CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result.Unauthorized();

        var activity = await dbContext.PlannedActivities.SingleOrDefaultAsync(
            activity => activity.Id == activityId &&
                        activity.UserId == userId,
            ctx);

        if (activity is null)
            return Result.NotFound("Planned activity was not found.");

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = PlannedActivityRules.NameRequiredMessage
            });

        if (request.Name.Length > PlannedActivityRules.MaxNameLength)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = PlannedActivityRules.NameTooLongMessage
            });

        if (request.Description?.Length > PlannedActivityRules.MaxDescriptionLength)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.Description),
                ErrorMessage = PlannedActivityRules.DescriptionTooLongMessage
            });

        var blockExists = await dbContext.TimeBlocks.AnyAsync(block =>
            block.Id == request.TimeBlockId &&
            block.UserId == userId, ctx);

        if (!blockExists)
            return Result.NotFound("Time block was not found.");

        activity.Name = request.Name;
        activity.Description = request.Description;
        activity.IsImportant = request.IsImportant;
        activity.Date = request.Date;
        activity.TimeBlockId = request.TimeBlockId;

        await dbContext.SaveChangesAsync(ctx);
        return Result.Success();
    }

    public async Task<Result> SetActivityCompletionAsync(
        int activityId, bool isCompleted, CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result.Unauthorized();

        var activity = await dbContext.PlannedActivities.SingleOrDefaultAsync(
            activity => activity.Id == activityId &&
                        activity.UserId == userId,
            ctx);

        if (activity is null)
            return Result.NotFound("Planned activity was not found.");

        activity.IsCompleted = isCompleted;
        await dbContext.SaveChangesAsync(ctx);
        return Result.Success();
    }

    public async Task<Result> SetStepCompletionAsync(
        int activityId, int stepId, bool isCompleted, CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result.Unauthorized();

        var step = await dbContext.PlannedActivitySteps.SingleOrDefaultAsync(
            step => step.Id == stepId &&
                    step.PlannedActivityId == activityId &&
                    dbContext.PlannedActivities.Any(activity =>
                        activity.Id == activityId && activity.UserId == userId),
            ctx);

        if (step is null)
            return Result.NotFound("Planned activity step was not found.");

        step.SetCompletion(isCompleted);
        await dbContext.SaveChangesAsync(ctx);
        
        return Result.Success();
    }

    public async Task<Result> MoveStepAsync(
        int activityId, int stepId, int targetPosition, CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result.Unauthorized();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ctx);
        var activity = await dbContext.PlannedActivities
            .Include(item => item.Steps)
            .SingleOrDefaultAsync(item => item.Id == activityId && item.UserId == userId, ctx);

        if (activity is null)
            return Result.NotFound("Planned activity was not found.");

        var step = activity.Steps.SingleOrDefault(item => item.Id == stepId);
        if (step is null)
            return Result.NotFound("Planned activity step was not found.");

        if (targetPosition < 1 || targetPosition > activity.Steps.Count)
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(targetPosition),
                ErrorMessage = "Target position must be within the step plan."
            });

        var previousSortOrders = activity.Steps.ToDictionary(item => item.Id, item => item.SortOrder);
        activity.StepPlan.MoveStep(step, targetPosition);
        var changedSteps = activity.Steps
            .Where(item => item.SortOrder != previousSortOrders[item.Id])
            .ToList();

        // ExecuteUpdate sends each change directly to PostgreSQL, avoiding EF Core's
        // update ordering cycle. The deferrable constraint checks uniqueness at commit.
        foreach (var changedStep in changedSteps)
        {
            await dbContext.PlannedActivitySteps
                .Where(item => item.Id == changedStep.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.SortOrder, changedStep.SortOrder), ctx);
        }

        await transaction.CommitAsync(ctx);

        return Result.Success();
    }

    public async Task<Result> DeleteStepAsync(
        int activityId, int stepId, CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result.Unauthorized();

        var deletedCount = await dbContext.PlannedActivitySteps
            .Where(step =>
                step.Id == stepId &&
                step.PlannedActivityId == activityId &&
                dbContext.PlannedActivities.Any(activity =>
                    activity.Id == activityId && activity.UserId == userId))
            .ExecuteDeleteAsync(ctx);

        return deletedCount == 0
            ? Result.NotFound("Planned activity step was not found.")
            : Result.Success();
    }

    public async Task<Result> DeletePlannedActivityAsync(
        int plannedActivityId, CancellationToken ctx = default)
    {
        var userId = sessionContextProvider.User?.GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
            return Result.Unauthorized();

        var deletedCount = await dbContext.PlannedActivities
            .Where(activity =>
                activity.Id == plannedActivityId &&
                activity.UserId == userId)
            .ExecuteDeleteAsync(ctx);

        return deletedCount == 0
            ? Result.NotFound("Planned activity was not found.")
            : Result.Success();
    }
}
