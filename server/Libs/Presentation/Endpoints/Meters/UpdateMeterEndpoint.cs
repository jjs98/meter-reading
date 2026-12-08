using System.Security.Claims;
using Application.Services;
using Domain.Enums;
using Domain.Exceptions;
using Domain.Models;
using FastEndpoints;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Presentation.Extensions;

namespace Presentation.Endpoints.Meters;

public record UpdateMeterEndpointRequest(
    [property: RouteParam] int Id,
    int UserId,
    string Location,
    string? MeterNumber,
    string? Addition,
    MeterType Type,
    bool HasFeedIn = false
);

public class UpdateMeterEndpointValidator : Validator<UpdateMeterEndpointRequest>
{
    public UpdateMeterEndpointValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("Id is required");
        RuleFor(x => x.UserId).GreaterThan(0).WithMessage("UserId is required");
        RuleFor(x => x.Location).NotEmpty().WithMessage("Location is required");
    }
}

public class UpdateMeterEndpoint(IMeterService meterService, ILogger<UpdateMeterEndpoint> logger)
    : Endpoint<UpdateMeterEndpointRequest, EmptyResponse>
{
    public override void Configure()
    {
        Put("/meter/{Id}");
        Roles("User");
        Description(d => d.Produces204().Produces404());
    }

    public override async Task HandleAsync(UpdateMeterEndpointRequest req, CancellationToken ct)
    {
        try
        {
            var existingMeter = await meterService.GetById(req.Id);

            if (
                existingMeter.UserId
                    != int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "-1")
                && !User.FindAll(ClaimTypes.Role).Any(x => x?.Value == "Admin")
            )
            {
                await Send.UnauthorizedAsync(ct);
                return;
            }

            var meter = new Meter
            {
                Id = req.Id,
                UserId = req.UserId,
                Location = req.Location,
                MeterNumber = req.MeterNumber,
                Addition = req.Addition,
                Type = req.Type,
            HasFeedIn = req.HasFeedIn,
            };
            await meterService.Update(meter);
            await Send.NoContentAsync(cancellation: ct);
        }
        catch (Exception ex)
        {
            if (ex is EntityNotFoundException)
            {
                await Send.NotFoundAsync(ct);
                return;
            }

            var meterId = Sanitize(req.Id);
            logger.LogError(
                ex,
                "An error occurred while updating meter by id for id {MeterId}",
                meterId
            );
            await Send.StringAsync(
                string.Empty,
                StatusCodes.Status500InternalServerError,
                cancellation: ct
            );
        }

        static string Sanitize(int id)
        {
            return id.ToString();
        }
    }
}
