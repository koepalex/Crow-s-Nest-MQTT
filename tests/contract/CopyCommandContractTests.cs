using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;
using CrowsNestMqtt.BusinessLogic.Exporter;
using CrowsNestMqtt.Tests.TestData;
using MQTTnet;
using MQTTnet.Packets;

namespace CrowsNestMqtt.Contract.Tests;

/// <summary>
/// Contract tests for the clipboard text produced by the <c>:copy</c> command.
/// MainViewModel builds the clipboard text with <see cref="TextExporter.GenerateDetailedTextFromMessage"/>,
/// so these tests exercise that method directly. Per-format hex cases live in
/// <see cref="CopyCorrelationDataContractTests"/>.
/// </summary>
public sealed class CopyCommandContractTests
{
    [Theory]
    [InlineData("sensor/temperature/simple")]
    [InlineData("sensor/pressure/binary")]
    [InlineData("device/status/uuid")]
    [InlineData("sensor/location/unicode")]
    [InlineData("alert/emergency/special")]
    [InlineData("bulk/data/long")]
    [InlineData("config/update/json")]
    [InlineData("image/thumbnail/base64")]
    public void Copy_CorrelationData_UsesSameHexFormatAsMetadataTable(string topic)
    {
        var testMessage = MqttTestDataGenerator.GetCorrelationDataTestMessages()
            .Single(m => m.Message.Topic == topic);
        var correlationBytes = testMessage.Message.CorrelationData;
        var textExporter = new TextExporter();

        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(testMessage.Message, testMessage.ReceivedTimestamp);

        var correlationLines = content.Split(Environment.NewLine)
            .Where(l => l.StartsWith("Correlation Data:", StringComparison.Ordinal))
            .ToList();
        Assert.Single(correlationLines);
        Assert.Equal($"Correlation Data: {Convert.ToHexString(correlationBytes)}", correlationLines[0]);
    }

    [Fact]
    public void Copy_LineEndingHandling_ShouldBeConsistentAcrossPlatforms()
    {
        var testMessage = MqttTestDataGenerator.GetCorrelationDataTestMessages()
            .First(m => m.Message.Topic.Contains("simple"));
        var textExporter = new TextExporter();

        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(testMessage.Message, testMessage.ReceivedTimestamp);

        var expectedHex = Convert.ToHexString(Encoding.UTF8.GetBytes("correlation-id-12345"));
        Assert.Contains($"Correlation Data: {expectedHex}{Environment.NewLine}", content);
        Assert.Contains($"Topic: sensor/temperature/simple{Environment.NewLine}", content);
    }

    [Fact]
    public void Copy_PerformanceContract_ShouldCompleteWithin50ms()
    {
        var testMessage = MqttTestDataGenerator.GetCorrelationDataTestMessages()
            .First(m => m.Message.Topic.Contains("simple"));
        var textExporter = new TextExporter();
        // Warm up so JIT time is not counted.
        textExporter.GenerateDetailedTextFromMessage(testMessage.Message, testMessage.ReceivedTimestamp);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(testMessage.Message, testMessage.ReceivedTimestamp);
        stopwatch.Stop();

        Assert.True(stopwatch.ElapsedMilliseconds < 50, $"Copy operation should complete within 50ms, took {stopwatch.ElapsedMilliseconds}ms");
        Assert.Contains("Correlation Data:", content);
    }

    [Fact]
    public void Copy_SensitiveCorrelationData_IsRenderedAsHexNotPlainText()
    {
        var sensitiveData = Encoding.UTF8.GetBytes("secret-api-key-12345");
        var message = CreateTestMessageWithCorrelationData(sensitiveData, "test/sensitive/data");
        var textExporter = new TextExporter();

        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(message, DateTime.UtcNow);

        Assert.Contains($"Correlation Data: {Convert.ToHexString(sensitiveData)}", content);
        Assert.DoesNotContain("secret-api-key-12345", content);
    }

    private static MqttApplicationMessage CreateTestMessageWithCorrelationData(byte[] correlationData, string topic)
    {
        return new MqttApplicationMessage
        {
            Topic = topic,
            PayloadSegment = new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"test\": true}")),
            QualityOfServiceLevel = MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce,
            Retain = false,
            CorrelationData = correlationData,
            UserProperties = new List<MqttUserProperty>(),
            ResponseTopic = null,
            ContentType = "application/json",
            MessageExpiryInterval = 0,
            PayloadFormatIndicator = MQTTnet.Protocol.MqttPayloadFormatIndicator.CharacterData
        };
    }
}
