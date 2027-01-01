using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using CrowsNestMqtt.BusinessLogic.Models;
using CrowsNestMqtt.BusinessLogic.Services;
using CrowsNestMqtt.Utils.Models;
using CrowsNestMqtt.BusinessLogic;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CrowsNestMqtt.Contract.Tests;

/// <summary>
/// Contract tests for IDeleteTopicService, run against <see cref="DeleteTopicService"/>
/// with a substituted <see cref="IMqttService"/>.
/// </summary>
public class DeleteTopicServiceTests
{
    private readonly IMqttService _mqttService = Substitute.For<IMqttService>();

    [Fact]
    public async Task DeleteTopicAsync_WithValidCommand_ReturnsSuccessResult()
    {
        // Arrange
        var service = CreateDeleteTopicService();
        var command = new DeleteTopicCommand
        {
            TopicPattern = "test/topic",
            MaxTopicLimit = 500,
            RequireConfirmation = false,
            Timestamp = DateTime.UtcNow
        };
        var cancellationToken = CancellationToken.None;

        // Act
        var result = await service.DeleteTopicAsync(command, cancellationToken);

        // Assert - exact topics are cleared directly by publishing an empty retained message
        Assert.NotNull(result);
        Assert.Equal(DeleteOperationStatus.CompletedSuccessfully, result.Status);
        Assert.Equal(1, result.TotalTopicsFound);
        Assert.Equal(1, result.SuccessfulDeletions);
        Assert.Empty(result.FailedDeletions);
        await _mqttService.Received(1).ClearRetainedMessageAsync(
            "test/topic", Arg.Any<MQTTnet.Protocol.MqttQualityOfServiceLevel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteTopicAsync_WithNullCommand_ThrowsArgumentNullException()
    {
        // Arrange
        var service = CreateDeleteTopicService();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            service.DeleteTopicAsync(null!, CancellationToken.None));
    }

    [Fact]
    public async Task DeleteTopicAsync_WithCancellationToken_RespectsCancellation()
    {
        // Arrange
        var service = CreateDeleteTopicService();
        var command = new DeleteTopicCommand
        {
            TopicPattern = "test/cancellation",
            MaxTopicLimit = 500,
            RequireConfirmation = false,
            Timestamp = DateTime.UtcNow
        };
        using var cancellationToken = new CancellationTokenSource();
        await cancellationToken.CancelAsync();

        // Act
        var result = await service.DeleteTopicAsync(command, cancellationToken.Token);

        // Assert - cancellation is reported through the result, not thrown
        Assert.Equal(DeleteOperationStatus.Aborted, result.Status);
        Assert.True(result.WasCancelled);
        Assert.Equal(0, result.SuccessfulDeletions);
        await _mqttService.DidNotReceive().ClearRetainedMessageAsync(
            Arg.Any<string>(), Arg.Any<MQTTnet.Protocol.MqttQualityOfServiceLevel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FindTopicsWithRetainedMessages_WithValidPattern_ReturnsTopicNames()
    {
        // Arrange
        var service = CreateDeleteTopicService();
        _mqttService.GetBufferedTopics().Returns(new[]
        {
            "test/sensors/temp",
            "test/sensors/humidity",
            "test/other/temp"
        });
        _mqttService.GetBufferedMessagesForTopic("test/sensors/temp").Returns(new[] { CreateBufferedMessage("test/sensors/temp", retain: true) });
        _mqttService.GetBufferedMessagesForTopic("test/sensors/humidity").Returns(new[] { CreateBufferedMessage("test/sensors/humidity", retain: false) });
        _mqttService.GetBufferedMessagesForTopic("test/other/temp").Returns(new[] { CreateBufferedMessage("test/other/temp", retain: true) });

        // Act
        var result = await service.FindTopicsWithRetainedMessages("test/sensors/#");

        // Assert - only matching topics that hold a retained message are returned
        Assert.Equal(new[] { "test/sensors/temp" }, result);
    }

    [Fact]
    public async Task FindTopicsWithRetainedMessages_WithNullPattern_ThrowsArgumentNullException()
    {
        // Arrange
        var service = CreateDeleteTopicService();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            service.FindTopicsWithRetainedMessages(null!));
    }

    [Fact]
    public void ValidateDeleteOperation_WithValidParameters_ReturnsValidationResult()
    {
        // Arrange
        var service = CreateDeleteTopicService();
        var topicPattern = "test/validation";
        var maxLimit = 500;

        // Act
        var result = service.ValidateDeleteOperation(topicPattern, maxLimit);

        // Assert
        Assert.True(result.IsValid);
        Assert.Empty(result.ErrorMessages);
        Assert.Empty(result.WarningMessages);
    }

    [Fact]
    public void ValidateDeleteOperation_WithExcessiveLimit_ReturnsInvalidResult()
    {
        // Arrange
        var service = CreateDeleteTopicService();
        var topicPattern = "test/excessive";
        var maxLimit = 50000; // Exceeds maximum allowed

        // Act
        var result = service.ValidateDeleteOperation(topicPattern, maxLimit);

        // Assert
        Assert.NotNull(result);
        Assert.False(result.IsValid);
        Assert.NotEmpty(result.ErrorMessages);
    }

    private IDeleteTopicService CreateDeleteTopicService()
    {
        return new DeleteTopicService(
            _mqttService,
            NullLogger<DeleteTopicService>.Instance);
    }

    private static CrowsNestMqtt.Utils.BufferedMqttMessage CreateBufferedMessage(string topic, bool retain)
    {
        var message = new MQTTnet.MqttApplicationMessage { Topic = topic, Retain = retain };
        return new CrowsNestMqtt.Utils.BufferedMqttMessage(Guid.NewGuid(), message, DateTime.UtcNow);
    }
}