using System;
using System.Threading.Tasks;
using Xunit;
using CrowsNestMqtt.BusinessLogic.Models;
using CrowsNestMqtt.UI.Contracts;
using CrowsNestMqtt.BusinessLogic.Services;
using CrowsNestMqtt.UI.Services;
using CrowsNestMqtt.UI.ViewModels;
using NSubstitute;

namespace CrowsNestMqtt.Contract.Tests
{
    /// <summary>
    /// Contract tests for IResponseIconService, run against <see cref="ResponseIconService"/>.
    /// </summary>
    public class ResponseIconServiceTests
    {
        [Fact]
        public async Task CreateIconViewModelAsync_WithResponseTopic_ShouldReturnViewModel()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-001";
            var hasResponseTopic = true;
            var isResponseTopicSubscribed = true;

            // Act
            var viewModel = await service.CreateIconViewModelAsync(requestMessageId, hasResponseTopic, isResponseTopicSubscribed);

            // Assert
            Assert.NotNull(viewModel);
            Assert.Equal(requestMessageId, viewModel.RequestMessageId);
            Assert.Equal(ResponseStatus.Pending, viewModel.Status);
            Assert.True(viewModel.IsVisible);
            Assert.NotEmpty(viewModel.IconPath);
            Assert.NotEmpty(viewModel.ToolTip);
        }

        [Fact]
        public async Task CreateIconViewModelAsync_WithoutResponseTopic_ShouldReturnNull()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-001";
            var hasResponseTopic = false;
            var isResponseTopicSubscribed = true;

            // Act
            var viewModel = await service.CreateIconViewModelAsync(requestMessageId, hasResponseTopic, isResponseTopicSubscribed);

            // Assert
            Assert.Null(viewModel);
        }

        [Fact]
        public async Task CreateIconViewModelAsync_WithUnsubscribedResponseTopic_ShouldReturnNull()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-001";
            var hasResponseTopic = true;
            var isResponseTopicSubscribed = false;

            // Act
            var viewModel = await service.CreateIconViewModelAsync(requestMessageId, hasResponseTopic, isResponseTopicSubscribed);

            // Assert - per FR-006 no icon is shown when the response topic is not subscribed
            Assert.Null(viewModel);
            Assert.Null(await service.GetIconViewModelAsync(requestMessageId));
        }

        [Fact]
        public async Task UpdateIconStatusAsync_WithValidRequest_ShouldUpdateStatus()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-001";

            // First create the icon
            await service.CreateIconViewModelAsync(requestMessageId, true, true);

            // Act
            var result = await service.UpdateIconStatusAsync(requestMessageId, ResponseStatus.Received);

            // Assert
            Assert.True(result, "Should successfully update icon status");
        }

        [Fact]
        public async Task UpdateIconStatusAsync_WithNonExistentIcon_ShouldReturnFalse()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "nonexistent-req";

            // Act
            var result = await service.UpdateIconStatusAsync(requestMessageId, ResponseStatus.Received);

            // Assert
            Assert.False(result, "Should fail to update non-existent icon");
        }

        [Fact]
        public async Task HandleIconClickAsync_WithReceivedStatus_ShouldTriggerNavigation()
        {
            // Arrange
            var requestMessageId = "req-001";
            var correlationData = new byte[] { 0x0A, 0x0B, 0x0C };
            var correlationService = new MessageCorrelationService();
            await correlationService.RegisterRequestAsync(requestMessageId, correlationData, "response/topic");
            await correlationService.LinkResponseAsync("resp-001", correlationData, "response/topic");
            var subscriptionService = Substitute.For<ITopicSubscriptionService>();
            subscriptionService.IsTopicSubscribedAsync("response/topic").Returns(true);
            var uiNavigationService = Substitute.For<IUINavigationService>();
            var navigationService = new ResponseNavigationService(correlationService, subscriptionService, uiNavigationService);
            var service = new ResponseIconService(correlationService, navigationService);

            // Create icon with received status
            await service.CreateIconViewModelAsync(requestMessageId, true, true);
            await service.UpdateIconStatusAsync(requestMessageId, ResponseStatus.Received);

            // Act
            var result = await service.HandleIconClickAsync(requestMessageId);

            // Assert
            Assert.True(result.Handled, "Click should be handled");
            Assert.True(result.NavigationTriggered, "Navigation should be triggered");
            Assert.Null(result.ErrorMessage);
            Assert.Equal($":gotoresponse {requestMessageId}", result.NavigationCommand);
            await uiNavigationService.Received(1).NavigateToTopicAsync("response/topic");
            await uiNavigationService.Received(1).SelectMessageAsync("resp-001");
        }

        [Fact]
        public async Task HandleIconClickAsync_WithPendingStatus_ShouldNotTriggerNavigation()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-001";

            // Create icon with pending status
            await service.CreateIconViewModelAsync(requestMessageId, true, true);

            // Act
            var result = await service.HandleIconClickAsync(requestMessageId);

            // Assert
            Assert.True(result.Handled, "Click should be handled");
            Assert.False(result.NavigationTriggered, "Navigation should not be triggered for pending status");
        }

        [Fact]
        public async Task HandleIconClickAsync_WithNavigationDisabled_ShouldNotTriggerNavigation()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-001";

            // Create icon, then disable navigation (e.g. correlation expired)
            await service.CreateIconViewModelAsync(requestMessageId, true, true);
            await service.UpdateIconStatusAsync(requestMessageId, ResponseStatus.NavigationDisabled);

            // Act
            var result = await service.HandleIconClickAsync(requestMessageId);

            // Assert
            Assert.True(result.Handled, "Click should be handled");
            Assert.False(result.NavigationTriggered, "Navigation should not be triggered when disabled");
            Assert.Contains("disabled", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task GetIconViewModelAsync_WithExistingIcon_ShouldReturnViewModel()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-001";

            await service.CreateIconViewModelAsync(requestMessageId, true, true);

            // Act
            var viewModel = await service.GetIconViewModelAsync(requestMessageId);

            // Assert
            Assert.NotNull(viewModel);
            Assert.Equal(requestMessageId, viewModel.RequestMessageId);
        }

        [Fact]
        public async Task GetIconViewModelAsync_WithNonExistentIcon_ShouldReturnNull()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "nonexistent-req";

            // Act
            var viewModel = await service.GetIconViewModelAsync(requestMessageId);

            // Assert
            Assert.Null(viewModel);
        }

        [Fact]
        public async Task RemoveIconAsync_WithExistingIcon_ShouldReturnTrue()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "req-001";

            await service.CreateIconViewModelAsync(requestMessageId, true, true);

            // Act
            var result = await service.RemoveIconAsync(requestMessageId);

            // Assert
            Assert.True(result, "Should successfully remove existing icon");

            // Verify icon is removed
            var viewModel = await service.GetIconViewModelAsync(requestMessageId);
            Assert.Null(viewModel);
        }

        [Fact]
        public async Task RemoveIconAsync_WithNonExistentIcon_ShouldReturnFalse()
        {
            // Arrange
            var service = CreateService();
            var requestMessageId = "nonexistent-req";

            // Act
            var result = await service.RemoveIconAsync(requestMessageId);

            // Assert
            Assert.False(result, "Should fail to remove non-existent icon");
        }

        [Fact]
        public async Task GetIconConfigurationAsync_ShouldReturnConfiguration()
        {
            // Arrange
            var service = CreateService();

            // Act
            var config = await service.GetIconConfigurationAsync();

            // Assert
            Assert.NotNull(config);
            Assert.NotEmpty(config.ClockIconPath);
            Assert.NotEmpty(config.ArrowIconPath);
            Assert.NotEmpty(config.DisabledClockIconPath);
            Assert.True(config.IconSize > 0);
        }

        [Fact]
        public async Task UpdateIconConfigurationAsync_WithValidConfig_ShouldReturnTrue()
        {
            // Arrange
            var service = CreateService();
            var config = new IconConfiguration
            {
                ClockIconPath = "/icons/clock.svg",
                ArrowIconPath = "/icons/arrow.svg",
                DisabledClockIconPath = "/icons/clock-disabled.svg",
                IconColor = "#666666",
                HoverColor = "#333333",
                DisabledColor = "#CCCCCC",
                IconSize = 16.0,
                EnableHoverEffects = true,
                EnableClickAnimation = true
            };

            // Act
            var result = await service.UpdateIconConfigurationAsync(config);

            // Assert
            Assert.True(result, "Should successfully update icon configuration");
        }

        [Fact]
        public void ResponseIconViewModel_ShouldHaveCorrectInitialState()
        {
            // Arrange & Act
            var viewModel = new ResponseIconViewModel
            {
                RequestMessageId = "req-001",
                Status = ResponseStatus.Pending,
                IconPath = "/icons/clock.svg",
                ToolTip = "Awaiting response",
                IsClickable = false,
                IsVisible = true,
                NavigationCommand = null
            };

            // Assert
            Assert.Equal("req-001", viewModel.RequestMessageId);
            Assert.Equal(ResponseStatus.Pending, viewModel.Status);
            Assert.False(viewModel.IsClickable);
            Assert.True(viewModel.IsVisible);
            Assert.True(viewModel.LastUpdated > DateTime.MinValue);
        }

        [Fact]
        public void IconClickResult_ShouldHaveCorrectProperties()
        {
            // Arrange & Act
            var result = new IconClickResult
            {
                Handled = true,
                NavigationTriggered = true,
                ErrorMessage = null,
                NavigationCommand = ":gotoresponse req-001"
            };

            // Assert
            Assert.True(result.Handled);
            Assert.True(result.NavigationTriggered);
            Assert.Null(result.ErrorMessage);
            Assert.NotNull(result.NavigationCommand);
        }

        [Fact]
        public void IconConfiguration_ShouldHaveReasonableDefaults()
        {
            // Arrange & Act
            var config = new IconConfiguration();

            // Assert
            Assert.Equal(string.Empty, config.ClockIconPath);
            Assert.Equal(string.Empty, config.ArrowIconPath);
            Assert.Equal(16.0, config.IconSize);
            Assert.True(config.EnableHoverEffects);
            Assert.True(config.EnableClickAnimation);
        }

        [Fact]
        public async Task IconStatusChanged_ShouldRaiseEventOnStatusChange()
        {
            // Arrange
            var service = CreateService();
            await service.CreateIconViewModelAsync("req-status", hasResponseTopic: true, isResponseTopicSubscribed: true);
            IconStatusChangedEventArgs? eventArgs = null;
            service.IconStatusChanged += (_, args) => eventArgs = args;

            // Act
            await service.UpdateIconStatusAsync("req-status", ResponseStatus.Received);

            // Assert
            Assert.NotNull(eventArgs);
            Assert.Equal("req-status", eventArgs.RequestMessageId);
            Assert.Equal(ResponseStatus.Pending, eventArgs.OldStatus);
            Assert.Equal(ResponseStatus.Received, eventArgs.NewStatus);
        }

        [Fact]
        public async Task IconClicked_ShouldRaiseEventOnClick()
        {
            // Arrange
            var service = CreateService();
            await service.CreateIconViewModelAsync("req-click", hasResponseTopic: true, isResponseTopicSubscribed: true);
            IconClickedEventArgs? eventArgs = null;
            service.IconClicked += (_, args) => eventArgs = args;

            // Act
            await service.HandleIconClickAsync("req-click");

            // Assert
            Assert.NotNull(eventArgs);
            Assert.Equal("req-click", eventArgs.RequestMessageId);
            Assert.Equal(ResponseStatus.Pending, eventArgs.CurrentStatus);
        }

        private static IResponseIconService CreateService()
        {
            return new ResponseIconService(new MessageCorrelationService(), navigationService: null);
        }
    }
}