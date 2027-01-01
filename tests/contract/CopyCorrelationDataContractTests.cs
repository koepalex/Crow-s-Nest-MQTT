using System;
using System.Linq;
using System.Text;
using Xunit;
using CrowsNestMqtt.BusinessLogic.Exporter;
using CrowsNestMqtt.Tests.TestData;

namespace CrowsNestMqtt.Contract.Tests;

/// <summary>
/// Contract tests for the correlation data format produced by <see cref="TextExporter"/>,
/// which backs both the <c>:copy</c> command and text export.
///
/// Per contracts/copy-command.md (spec 002):
/// - Clipboard content must match what the user sees in the metadata table
/// - Correlation data is rendered as uppercase hex (<see cref="Convert.ToHexString(byte[])"/>), not base64
/// - The "Correlation Data:" line is omitted when correlation data is null or empty
/// </summary>
public class CopyCorrelationDataContractTests
{
    [Fact]
    public void TextExporter_SimpleCorrelationData_UsesHex()
    {
        AssertTopicUsesHex("simple", Encoding.UTF8.GetBytes("correlation-id-12345"));
    }

    [Fact]
    public void TextExporter_BinaryCorrelationData_UsesHex()
    {
        AssertTopicUsesHex("binary", new byte[] { 0x01, 0x02, 0x03, 0xFF, 0xFE, 0xFD });
    }

    [Fact]
    public void TextExporter_UuidCorrelationData_UsesHex()
    {
        AssertTopicUsesHex("uuid", Guid.Parse("550e8400-e29b-41d4-a716-446655440000").ToByteArray());
    }

    [Fact]
    public void TextExporter_UnicodeCorrelationData_PreservesBytesInHex()
    {
        var unicodeBytes = Encoding.UTF8.GetBytes("корреляция-测试-🔗");
        var content = AssertTopicUsesHex("unicode", unicodeBytes);

        var hexLine = content.Split(Environment.NewLine).Single(l => l.StartsWith("Correlation Data:", StringComparison.Ordinal));
        var roundTripped = Convert.FromHexString(hexLine["Correlation Data: ".Length..]);
        Assert.Equal("корреляция-测试-🔗", Encoding.UTF8.GetString(roundTripped));
    }

    [Fact]
    public void TextExporter_SpecialCharacterCorrelationData_UsesHex()
    {
        AssertTopicUsesHex("special", Encoding.UTF8.GetBytes("!@#$%^&*()_+-={}|[]\\:\";'<>?,./"));
    }

    [Fact]
    public void TextExporter_EmptyCorrelationData_OmitsCorrelationDataLine()
    {
        var testMessage = MqttTestDataGenerator.GetCorrelationDataTestMessages()
            .First(m => m.Message.Topic.Contains("empty"));
        var textExporter = new TextExporter();

        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(testMessage.Message, testMessage.ReceivedTimestamp);

        Assert.DoesNotContain("Correlation Data:", content);
        Assert.Contains("Topic: heartbeat/empty", content);
    }

    [Fact]
    public void TextExporter_NullCorrelationData_OmitsCorrelationDataLine()
    {
        var testMessage = MqttTestDataGenerator.GetCorrelationDataTestMessages()
            .First(m => m.Message.Topic.Contains("null"));
        var textExporter = new TextExporter();

        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(testMessage.Message, testMessage.ReceivedTimestamp);

        Assert.DoesNotContain("Correlation Data:", content);
        Assert.Contains("Topic: heartbeat/null", content);
    }

    [Fact]
    public void TextExporter_LargeCorrelationData_ShouldFormatWithGoodPerformance()
    {
        var testMessage = MqttTestDataGenerator.GetCorrelationDataTestMessages()
            .First(m => m.Message.Topic.Contains("long"));
        var textExporter = new TextExporter();
        var expectedHex = Convert.ToHexString(Encoding.UTF8.GetBytes(new string('A', 1000) + "END"));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(testMessage.Message, testMessage.ReceivedTimestamp);
        stopwatch.Stop();

        Assert.True(stopwatch.ElapsedMilliseconds < 100, $"Format operation took {stopwatch.ElapsedMilliseconds}ms, should be <100ms");
        Assert.Contains($"Correlation Data: {expectedHex}", content);
    }

    [Theory]
    [InlineData(0)]      // Empty
    [InlineData(1)]      // Single byte
    [InlineData(16)]     // GUID size
    [InlineData(100)]    // Medium size
    [InlineData(1000)]   // Large size
    public void TextExporter_VariousCorrelationDataSizes_ShouldMaintainFormatConsistency(int dataSize)
    {
        var correlationData = Encoding.UTF8.GetBytes(new string('A', dataSize));
        var message = CreateTestMessage(correlationData, $"test/size/{dataSize}");
        var textExporter = new TextExporter();

        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(message, DateTime.UtcNow);

        if (dataSize == 0)
        {
            Assert.DoesNotContain("Correlation Data:", content);
        }
        else
        {
            Assert.Contains($"Correlation Data: {Convert.ToHexString(correlationData)}{Environment.NewLine}", content);
        }
    }

    [Fact]
    public void Contract_ClipboardFormatMustMatchMetadataTableDisplay()
    {
        // The metadata table (MainViewModel) renders correlation data with Convert.ToHexString.
        var correlationBytes = Encoding.UTF8.GetBytes("test-correlation");
        var testMessage = CreateTestMessage(correlationBytes, "contract/format/test");
        var textExporter = new TextExporter();
        const string metadataTableFormat = "746573742D636F7272656C6174696F6E";

        var (clipboardContent, _, _) = textExporter.GenerateDetailedTextFromMessage(testMessage, DateTime.UtcNow);

        Assert.Equal(metadataTableFormat, Convert.ToHexString(correlationBytes));
        Assert.Contains($"Correlation Data: {metadataTableFormat}", clipboardContent);
        Assert.DoesNotContain(Convert.ToBase64String(correlationBytes), clipboardContent);
    }

    private static string AssertTopicUsesHex(string topicMarker, byte[] expectedBytes)
    {
        var testMessage = MqttTestDataGenerator.GetCorrelationDataTestMessages()
            .First(m => m.Message.Topic.Contains(topicMarker));
        var textExporter = new TextExporter();

        var (content, _, _) = textExporter.GenerateDetailedTextFromMessage(testMessage.Message, testMessage.ReceivedTimestamp);

        Assert.Contains($"Correlation Data: {Convert.ToHexString(expectedBytes)}{Environment.NewLine}", content);
        Assert.DoesNotContain(Convert.ToBase64String(expectedBytes), content);
        return content;
    }

    private static MQTTnet.MqttApplicationMessage CreateTestMessage(byte[] correlationData, string topic)
    {
        return new MQTTnet.MqttApplicationMessage
        {
            Topic = topic,
            PayloadSegment = new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"test\": true}")),
            QualityOfServiceLevel = MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce,
            Retain = false,
            CorrelationData = correlationData,
            ContentType = "application/json"
        };
    }
}
