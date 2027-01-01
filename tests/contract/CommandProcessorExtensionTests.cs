using System;
using System.Threading;
using System.Threading.Tasks;
using CrowsNestMqtt.BusinessLogic.Models;
using CrowsNestMqtt.BusinessLogic.Services;
using CrowsNestMqtt.UI.Commands;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace CrowsNestMqtt.Contract.Tests;

/// <summary>
/// Contract tests for the <see cref="DeleteTopicCommandExtensions.ExecuteDeleteTopicCommand"/>
/// extension on <see cref="ICommandProcessor"/>.
/// </summary>
public class CommandProcessorExtensionTests
{
    private readonly ICommandProcessor _processor = Substitute.For<ICommandProcessor>();
    private readonly IDeleteTopicService _deleteTopicService = Substitute.For<IDeleteTopicService>();

    [Fact]
    public async Task ExecuteDeleteTopicCommand_WithNoArguments_RequiresTopicPattern()
    {
        var result = await _processor.ExecuteDeleteTopicCommand([], _deleteTopicService, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("Topic pattern required", result.Message, StringComparison.Ordinal);
        await _deleteTopicService.DidNotReceiveWithAnyArgs().DeleteTopicAsync(default!, default);
    }

    [Fact]
    public async Task ExecuteDeleteTopicCommand_WithTopicArgument_DeletesSpecifiedTopic()
    {
        _deleteTopicService.DeleteTopicAsync(Arg.Any<DeleteTopicCommand>(), Arg.Any<CancellationToken>())
            .Returns(new DeleteTopicResult
            {
                Status = DeleteOperationStatus.CompletedSuccessfully,
                SummaryMessage = "Deleted test/specific/topic",
            });

        var result = await _processor.ExecuteDeleteTopicCommand(["test/specific/topic"], _deleteTopicService, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Contains("test/specific/topic", result.Message, StringComparison.Ordinal);
        await _deleteTopicService.Received(1).DeleteTopicAsync(
            Arg.Is<DeleteTopicCommand>(c => c.TopicPattern == "test/specific/topic" && !c.RequireConfirmation),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteDeleteTopicCommand_WithInvalidTopic_ReturnsError()
    {
        var result = await _processor.ExecuteDeleteTopicCommand(["invalid#topic+pattern"], _deleteTopicService, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("invalid", result.Message, StringComparison.OrdinalIgnoreCase);
        await _deleteTopicService.DidNotReceiveWithAnyArgs().DeleteTopicAsync(default!, default);
    }

    [Fact]
    public async Task ExecuteDeleteTopicCommand_WithMoreThanOneArgument_ReturnsUsageError()
    {
        var result = await _processor.ExecuteDeleteTopicCommand(["test/confirm", "--confirm"], _deleteTopicService, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("Invalid arguments", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteDeleteTopicCommand_WhenCancelled_ReturnsCancelledResult()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();
        _deleteTopicService.DeleteTopicAsync(Arg.Any<DeleteTopicCommand>(), cancellationTokenSource.Token)
            .ThrowsAsync(new OperationCanceledException(cancellationTokenSource.Token));

        var result = await _processor.ExecuteDeleteTopicCommand(["test/cancellation"], _deleteTopicService, cancellationTokenSource.Token);

        Assert.False(result.Success);
        Assert.Contains("cancelled", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteDeleteTopicCommand_WhenServiceReportsFailure_ReturnsUnsuccessfulResult()
    {
        _deleteTopicService.DeleteTopicAsync(Arg.Any<DeleteTopicCommand>(), Arg.Any<CancellationToken>())
            .Returns(new DeleteTopicResult { Status = DeleteOperationStatus.Failed });

        var result = await _processor.ExecuteDeleteTopicCommand(["test/failure"], _deleteTopicService, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains(nameof(DeleteOperationStatus.Failed), result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteDeleteTopicCommand_WhenServiceThrows_ReturnsFailureMessage()
    {
        _deleteTopicService.DeleteTopicAsync(Arg.Any<DeleteTopicCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("broker offline"));

        var result = await _processor.ExecuteDeleteTopicCommand(["test/error"], _deleteTopicService, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("broker offline", result.Message, StringComparison.Ordinal);
    }
}
