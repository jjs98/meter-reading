using System.Net;
using Domain.Enums;
using FastEndpoints;
using Presentation.Endpoints.Readings;
using Presentation.Tests.Integration.Builder;

namespace Presentation.Tests.Integration.Readings;

public class UpdateReadingTests : TestBase
{
    [Test]
    public async Task UpdateReading_ReturnsNoContent_WhenUserIsOwner()
    {
        // Arrange
        var user = GetTestUser();
        using var dbContext = CreateDbContext();
        (var client, var userEntity) = await CreateAuthenticatedClientAsync(user, dbContext);

        var meterBuilder = new MeterBuilder(dbContext);
        var meterData = meterBuilder.WithMeter("Location", userEntity, MeterType.Gas).Build();
        var meterId = meterData.Meters[0].Id;

        var readingBuilder = new ReadingBuilder(dbContext);
        var readingData = readingBuilder
            .WithReading("100", DateTime.UtcNow.AddDays(-1), meterData.Meters[0])
            .Build();
        var readingId = readingData.Readings[0].Id;

        var newReadingDate = DateTime.UtcNow;
        var request = new UpdateReadingEndpointRequest(readingId, meterId, "200", newReadingDate);

        // Act
        var response = await client.PUTAsync<
            UpdateReadingEndpoint,
            UpdateReadingEndpointRequest,
            EmptyResponse
        >(request);

        // Assert
        await Assert.That(response.Response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task UpdateReading_ReturnsNoContent_WhenUserHasSharedAccess()
    {
        // Arrange
        var user = GetTestUser();
        using var dbContext = CreateDbContext();
        (var client, var userEntity) = await CreateAuthenticatedClientAsync(user, dbContext);
        var owner = GetTestUser();
        var userBuilder = new UserBuilder(dbContext);
        var userData = userBuilder.WithUser(owner).Build();

        var meterBuilder = new MeterBuilder(dbContext);
        var meterData = meterBuilder
            .WithMeter("Location", userData.Users[0], MeterType.Gas)
            .Build();
        var meterId = meterData.Meters[0].Id;

        meterBuilder.WithSharedMeter(meterData.Meters[0], userEntity).Build();

        var readingBuilder = new ReadingBuilder(dbContext);
        var readingData = readingBuilder
            .WithReading("100", DateTime.UtcNow.AddDays(-1), meterData.Meters[0])
            .Build();
        var readingId = readingData.Readings[0].Id;

        var request = new UpdateReadingEndpointRequest(readingId, meterId, "300", DateTime.UtcNow);

        // Act
        var response = await client.PUTAsync<
            UpdateReadingEndpoint,
            UpdateReadingEndpointRequest,
            EmptyResponse
        >(request);

        // Assert
        await Assert.That(response.Response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task UpdateReading_ReturnsUnauthorized_WhenUserIsNotOwnerOrShared()
    {
        // Arrange
        var user = GetTestUser();
        using var dbContext = CreateDbContext();
        (var client, var userEntity) = await CreateAuthenticatedClientAsync(user, dbContext);
        var owner = GetTestUser();
        var userBuilder = new UserBuilder(dbContext);
        var userData = userBuilder.WithUser(owner).Build();

        var meterBuilder = new MeterBuilder(dbContext);
        var meterData = meterBuilder
            .WithMeter("Location", userData.Users[0], MeterType.Gas)
            .Build();
        var meterId = meterData.Meters[0].Id;

        var readingBuilder = new ReadingBuilder(dbContext);
        var readingData = readingBuilder
            .WithReading("100", DateTime.UtcNow.AddDays(-1), meterData.Meters[0])
            .Build();
        var readingId = readingData.Readings[0].Id;

        var request = new UpdateReadingEndpointRequest(readingId, meterId, "999", DateTime.UtcNow);

        // Act
        var response = await client.PUTAsync<
            UpdateReadingEndpoint,
            UpdateReadingEndpointRequest,
            EmptyResponse
        >(request);

        // Assert
        await Assert.That(response.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task UpdateReading_ReturnsUnauthorized_WhenOwnMeterIdIsSentForForeignReading()
    {
        // Arrange
        var user = GetTestUser();
        using var dbContext = CreateDbContext();
        (var client, var userEntity) = await CreateAuthenticatedClientAsync(user, dbContext);
        var userData = new UserBuilder(dbContext).WithUser(GetTestUser()).Build();

        var meterData = new MeterBuilder(dbContext)
            .WithMeter("Own", userEntity, MeterType.Gas)
            .WithMeter("Foreign", userData.Users[0], MeterType.Gas)
            .Build();
        var ownMeter = meterData.Meters[0];
        var foreignMeter = meterData.Meters[1];

        var readingData = new ReadingBuilder(dbContext)
            .WithReading("100", DateTime.UtcNow.AddDays(-1), foreignMeter)
            .Build();
        var readingId = readingData.Readings[0].Id;

        var request = new UpdateReadingEndpointRequest(
            readingId,
            ownMeter.Id,
            "999",
            DateTime.UtcNow
        );

        // Act
        var response = await client.PUTAsync<
            UpdateReadingEndpoint,
            UpdateReadingEndpointRequest,
            EmptyResponse
        >(request);

        // Assert
        await Assert.That(response.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        using var verifyContext = CreateDbContext();
        var storedReading = await verifyContext.Readings.FindAsync(readingId);
        await Assert.That(storedReading!.MeterId).IsEqualTo(foreignMeter.Id);
        await Assert.That(storedReading.Number).IsEqualTo("100");
    }

    [Test]
    public async Task UpdateReading_ReturnsUnauthorized_WhenMovingReadingToForeignMeter()
    {
        // Arrange
        var user = GetTestUser();
        using var dbContext = CreateDbContext();
        (var client, var userEntity) = await CreateAuthenticatedClientAsync(user, dbContext);
        var userData = new UserBuilder(dbContext).WithUser(GetTestUser()).Build();

        var meterData = new MeterBuilder(dbContext)
            .WithMeter("Own", userEntity, MeterType.Gas)
            .WithMeter("Foreign", userData.Users[0], MeterType.Gas)
            .Build();
        var ownMeter = meterData.Meters[0];
        var foreignMeter = meterData.Meters[1];

        var readingData = new ReadingBuilder(dbContext)
            .WithReading("100", DateTime.UtcNow.AddDays(-1), ownMeter)
            .Build();
        var readingId = readingData.Readings[0].Id;

        var request = new UpdateReadingEndpointRequest(
            readingId,
            foreignMeter.Id,
            "999",
            DateTime.UtcNow
        );

        // Act
        var response = await client.PUTAsync<
            UpdateReadingEndpoint,
            UpdateReadingEndpointRequest,
            EmptyResponse
        >(request);

        // Assert
        await Assert.That(response.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        using var verifyContext = CreateDbContext();
        var storedReading = await verifyContext.Readings.FindAsync(readingId);
        await Assert.That(storedReading!.MeterId).IsEqualTo(ownMeter.Id);
    }

    [Test]
    public async Task UpdateReading_ReturnsNotFound_WhenReadingDoesNotExist()
    {
        // Arrange
        var user = GetTestUser();
        using var dbContext = CreateDbContext();
        (var client, var userEntity) = await CreateAuthenticatedClientAsync(user, dbContext);

        var meterBuilder = new MeterBuilder(dbContext);
        var meterData = meterBuilder.WithMeter("Location", userEntity, MeterType.Gas).Build();
        var meterId = meterData.Meters[0].Id;

        var request = new UpdateReadingEndpointRequest(999999, meterId, "200", DateTime.UtcNow);

        // Act
        var response = await client.PUTAsync<
            UpdateReadingEndpoint,
            UpdateReadingEndpointRequest,
            EmptyResponse
        >(request);

        // Assert
        await Assert.That(response.Response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task UpdateReading_ReturnsUnauthorized_WhenNoBearerToken()
    {
        // Arrange
        using var client = Factory.CreateClient();
        var request = new UpdateReadingEndpointRequest(1, 1, "200", DateTime.UtcNow);

        // Act
        var response = await client.PUTAsync<
            UpdateReadingEndpoint,
            UpdateReadingEndpointRequest,
            EmptyResponse
        >(request);

        // Assert
        await Assert.That(response.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }
}
