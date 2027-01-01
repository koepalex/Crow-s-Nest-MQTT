using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using CrowsNestMqtt.BusinessLogic.Contracts;
using CrowsNestMqtt.BusinessLogic.Services;
using NSubstitute;

namespace CrowsNestMqtt.Contract.Tests
{
    /// <summary>
    /// Contract tests for IResponseNavigationService, run against <see cref="ResponseNavigationService"/>
    /// with a real <see cref="MessageCorrelationService"/> and substituted subscription/UI services.
    /// </summary>
    public class ResponseNavigationServiceTests
    {
        private const string RequestId = "req-001";
        private const string ResponseId = "resp-001";
        private const string ResponseTopic = "response/topic";
        private static readonly byte[] CorrelationData = { 0x01, 0x02, 0x03, 0x04 };

        private readonly MessageCorrelationService _correlationService = new();
        private readonly ITopicSubscriptionService _subscriptionService = Substitute.For<ITopicSubscriptionService>();
        private readonly IUINavigationService _uiNavigationService = Substitute.For<IUINavigationService>();

        [Fact]
        public async Task NavigateToResponseAsync_WithValidRequest_ShouldReturnSuccessResult()
        {
            // Arrange
            var service = CreateService();
            await ArrangeRequestWithReceivedResponseAsync();

            // Act
            var result = await service.NavigateToResponseAsync(RequestId);

            // Assert
            Assert.True(result.Success, "Navigation should succeed for valid request");
            Assert.Equal(ResponseId, result.SelectedMessageId);
            Assert.Equal(ResponseTopic, result.SelectedTopic);
            Assert.Null(result.ErrorMessage);
            await _uiNavigationService.Received(1).NavigateToTopicAsync(ResponseTopic);
            await _uiNavigationService.Received(1).SelectMessageAsync(ResponseId);
        }

        [Fact]
        public async Task NavigateToResponseAsync_WithEmptyRequestId_ShouldReturnRequestNotFound()
        {
            // Arrange
            var service = CreateService();

            // Act
            var result = await service.NavigateToResponseAsync(string.Empty);

            // Assert
            Assert.False(result.Success, "Navigation should fail for invalid request");
            Assert.Null(result.SelectedMessageId);
            Assert.NotNull(result.ErrorMessage);
            Assert.Equal(NavigationError.RequestNotFound, result.ErrorType);
        }

        [Fact]
        public async Task NavigateToResponseAsync_WithNoCorrelationData_ShouldReturnAppropriateError()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-no-correlation";

            // Act
            var result = await service.NavigateToResponseAsync(requestMessageId);

            // Assert - an unregistered request has no correlation to navigate from
            Assert.False(result.Success);
            Assert.Equal(NavigationError.NoCorrelationData, result.ErrorType);
            Assert.Contains("correlation", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task NavigateToResponseAsync_WithUnsubscribedResponseTopic_ShouldReturnAppropriateError()
        {
            // Arrange
            var service = CreateService();
            await _correlationService.RegisterRequestAsync(RequestId, CorrelationData, ResponseTopic);
            _subscriptionService.IsTopicSubscribedAsync(ResponseTopic).Returns(false);

            // Act
            var result = await service.NavigateToResponseAsync(RequestId);

            // Assert
            Assert.False(result.Success);
            Assert.Equal(NavigationError.ResponseTopicNotSubscribed, result.ErrorType);
            Assert.Equal(ResponseTopic, result.SelectedTopic);
            await _uiNavigationService.DidNotReceive().NavigateToTopicAsync(Arg.Any<string>());
            Assert.Contains("subscribed", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task CanNavigateToResponseAsync_WithValidRequest_ShouldReturnTrue()
        {
            // Arrange
            var service = CreateService();
            await ArrangeRequestWithReceivedResponseAsync();

            // Act
            var canNavigate = await service.CanNavigateToResponseAsync(RequestId);

            // Assert
            Assert.True(canNavigate, "Should be able to navigate to valid response");
        }

        [Fact]
        public async Task CanNavigateToResponseAsync_WithInvalidRequest_ShouldReturnFalse()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "nonexistent-req";

            // Act
            var canNavigate = await service.CanNavigateToResponseAsync(requestMessageId);

            // Assert
            Assert.False(canNavigate, "Should not be able to navigate to invalid request");
        }

        [Fact]
        public async Task GetNavigationCommandAsync_WithValidRequest_ShouldReturnCommand()
        {
            // Arrange
            var service = CreateService();
            await ArrangeRequestWithReceivedResponseAsync();

            // Act
            var command = await service.GetNavigationCommandAsync(RequestId);

            // Assert
            Assert.Equal($":gotoresponse {RequestId}", command);
        }

        [Fact]
        public async Task GetNavigationCommandAsync_WithEmptyRequest_ShouldReturnNull()
        {
            var service = CreateService();

            var command = await service.GetNavigationCommandAsync(string.Empty);

            Assert.Null(command);
        }

        [Fact]
        public async Task GetNavigationCommandAsync_WithUnknownRequest_ReturnsCommandThatReportsMissingCorrelation()
        {
            var service = CreateService();

            var command = await service.GetNavigationCommandAsync("nonexistent-req");
            Assert.Equal(":gotoresponse nonexistent-req", command);

            var result = await service.ExecuteNavigationCommandAsync(command!);
            Assert.False(result.Success);
            Assert.Equal(NavigationError.NoCorrelationData, result.ErrorType);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(":custom-goto-response")]
        public async Task RegisterNavigationCommandAsync_NotYetImplemented_ReturnsFalse(string? customCommand)
        {
            // Arrange - command registration is not implemented; the service reports that by returning false
            var service = CreateService();
            await ArrangeRequestWithReceivedResponseAsync();

            // Act
            var result = await service.RegisterNavigationCommandAsync(RequestId, customCommand);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public async Task ExecuteNavigationCommandAsync_WithValidCommand_ShouldNavigate()
        {
            // Arrange
            var service = CreateService();
            await ArrangeRequestWithReceivedResponseAsync();
            var command = $":gotoresponse {RequestId}";

            // Act
            var result = await service.ExecuteNavigationCommandAsync(command);

            // Assert
            Assert.True(result.Success, "Should execute valid navigation command");
            Assert.Equal(ResponseId, result.SelectedMessageId);
            Assert.Equal(ResponseTopic, result.SelectedTopic);
        }

        [Fact]
        public async Task ExecuteNavigationCommandAsync_WithInvalidCommand_ShouldReturnError()
        {
            // Arrange
            var service = CreateService();
            var command = ":invalid-command";

            // Act
            var result = await service.ExecuteNavigationCommandAsync(command);

            // Assert
            Assert.False(result.Success);
            Assert.NotNull(result.ErrorMessage);
        }

        [Fact]
        public async Task ExecuteNavigationCommandAsync_WithoutMessageId_ShouldReturnFormatError()
        {
            // Arrange
            var service = CreateService();
            var command = "gotoresponse";

            // Act
            var result = await service.ExecuteNavigationCommandAsync(command);

            // Assert
            Assert.False(result.Success);
            Assert.Equal(NavigationError.RequestNotFound, result.ErrorType);
            Assert.Contains(":gotoresponse <message-id>", result.ErrorMessage, StringComparison.Ordinal);
            await _uiNavigationService.DidNotReceive().NavigateToTopicAsync(Arg.Any<string>());
        }

        [Fact]
        public async Task GetAvailableNavigationCommandsAsync_NotYetImplemented_ReturnsEmpty()
        {
            // Arrange - command discovery is not implemented, even when correlations exist
            var service = CreateService();
            await ArrangeRequestWithReceivedResponseAsync();

            // Act
            var commands = await service.GetAvailableNavigationCommandsAsync();

            // Assert
            Assert.NotNull(commands);
            Assert.Empty(commands);
        }

        [Fact]
        public async Task NavigationCompleted_ShouldRaiseEventOnNavigation()
        {
            // Arrange
            var service = CreateService();
            NavigationCompletedEventArgs? eventArgs = null;
            service.NavigationCompleted += (_, args) => eventArgs = args;

            // Act
            var result = await service.NavigateToResponseAsync("req-without-correlation");

            // Assert
            Assert.NotNull(eventArgs);
            Assert.Equal("req-without-correlation", eventArgs.RequestMessageId);
            Assert.False(eventArgs.Result.Success);
            Assert.Equal(result.ErrorType, eventArgs.Result.ErrorType);
        }

        [Fact]
        public async Task NavigationResult_ShouldIncludeTiming()
        {
            // Arrange
            var service = CreateService();
            await ArrangeRequestWithReceivedResponseAsync();
            var before = DateTime.UtcNow;

            // Act
            var result = await service.NavigateToResponseAsync(RequestId);

            // Assert
            Assert.True(result.Success);
            Assert.True(result.NavigatedAt >= before);
            Assert.True(result.NavigationDuration >= TimeSpan.Zero);
        }

        [Fact]
        public void NavigationCommand_ShouldHaveRequiredProperties()
        {
            // Arrange & Act
            var command = new NavigationCommand
            {
                Command = ":gotoresponse req-001",
                Description = "Navigate to response for request req-001",
                RequestMessageId = "req-001",
                ResponseTopic = "response/topic",
                IsEnabled = true
            };

            // Assert
            Assert.NotEmpty(command.Command);
            Assert.NotEmpty(command.Description);
            Assert.NotEmpty(command.RequestMessageId);
            Assert.NotEmpty(command.ResponseTopic);
            Assert.True(command.IsEnabled);
        }

        private IResponseNavigationService CreateService()
        {
            return new ResponseNavigationService(
                _correlationService,
                _subscriptionService,
                _uiNavigationService);
        }

        private async Task ArrangeRequestWithReceivedResponseAsync()
        {
            Assert.True(await _correlationService.RegisterRequestAsync(RequestId, CorrelationData, ResponseTopic));
            Assert.True(await _correlationService.LinkResponseAsync(ResponseId, CorrelationData, ResponseTopic));
            _subscriptionService.IsTopicSubscribedAsync(ResponseTopic).Returns(true);
        }
    }
}