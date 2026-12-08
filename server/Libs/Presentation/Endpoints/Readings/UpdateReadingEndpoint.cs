using System.Security.Claims;
using Application.Services;
using Domain.Exceptions;
using Domain.Models;
using FastEndpoints;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Presentation.Extensions;

namespace Presentation.Endpoints.Readings;

public record UpdateReadingEndpointRequest(
    [property: RouteParam] int Id,
    int MeterId,
    string Number,
    DateTime ReadingDate,
    string? FeedInNumber = null
);

public class UpdateReadingEndpointValidator : Validator<UpdateReadingEndpointRequest>
{
    public UpdateReadingEndpointValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("Id is required");
        RuleFor(x => x.MeterId).GreaterThan(0).WithMessage("MeterId is required");
        RuleFor(x => x.Number).NotEmpty().WithMessage("Number is required");
        RuleFor(x => x.ReadingDate).NotEmpty().WithMessage("ReadingDate is required");
    }
}

public class UpdateReadingEndpoint(
    IReadingService readingService,
    IMeterService meterService,
    ILogger<UpdateReadingEndpoint> logger
) : Endpoint<UpdateReadingEndpointRequest, EmptyResponse>
{
    public override void Configure()
    {
        Put("/reading/{Id}");
        Roles("User");
        Description(d => d.Produces204().Produces404());
    }

    public override async Task HandleAsync(UpdateReadingEndpointRequest req, CancellationToken ct)
    {
        try
        {
            var existingReading = await readingService.GetById(req.Id);
            var sourceMeter = await meterService.GetById(existingReading.MeterId);
            var targetMeter = await meterService.GetById(req.MeterId);
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "-1");

            if (userId == -1)
            {
                await Send.UnauthorizedAsync(ct);
                return;
            }

            if (!User.FindAll(ClaimTypes.Role).Any(x => x?.Value == "Admin"))
            {
                var sharedMeters = await meterService.GetShared(userId);
                bool HasAccess(Meter meter) =>
                    meter.UserId == userId || sharedMeters.Any(x => x.Id == meter.Id);

                // The reading may be moved, so both the current and the new meter count.
                if (!HasAccess(sourceMeter) || !HasAccess(targetMeter))
                {
                    await Send.UnauthorizedAsync(ct);
                    return;
                }
            }

            var reading = new Reading
            {
                Id = req.Id,
                MeterId = req.MeterId,
                Number = req.Number,
                ReadingDate = req.ReadingDate,
                FeedInNumber = req.FeedInNumber,
            };
            await readingService.Update(reading);
            await Send.NoContentAsync(cancellation: ct);
        }
        catch (Exception ex)
        {
            if (ex is EntityNotFoundException)
            {
                await Send.NotFoundAsync(ct);
                return;
            }

            logger.LogError(
                ex,
                "An error occurred while updating reading by id for id {Id}",
                req.Id
            );
            await Send.StringAsync(
                string.Empty,
                StatusCodes.Status500InternalServerError,
                cancellation: ct
            );
        }
    }
}
