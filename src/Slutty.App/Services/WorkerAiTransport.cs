using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Collections.Generic;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Slutty.App.Models;

namespace Slutty.App.Services;

public sealed class WorkerAiTransport : IAiTransport
{
    private const string DefaultModel = "claude-sonnet-4-6";
    private static readonly Regex PointTagRegex = new(@"\[POINT:(?<x>-?\d+(?:\.\d+)?),(?<y>-?\d+(?:\.\d+)?),(?<label>[^:\]]+):(?<screen>[^\]]+)\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly HttpClient _httpClient;

    public WorkerAiTransport(HttpClient httpClient, string workerBaseUrl)
    {
        _httpClient = httpClient;
        WorkerBaseUrl = workerBaseUrl.TrimEnd('/');
    }

    public string WorkerRouteSummary => "/chat, /tts, /transcribe-token";

    public string WorkerBaseUrl { get; set; }

    public string SelectedModel { get; set; } = DefaultModel;

    public string DescribeContract()
    {
        return "Reuse the existing worker contract so the Windows app can share the same Claude, ElevenLabs, and AssemblyAI proxy surface.";
    }

    public async Task<ChatAnalysisResult> AnalyzeForegroundWindowAsync(
        ScreenCaptureResult captureResult,
        string userPrompt,
        string? transcriptText,
        IReadOnlyList<ConversationTurn> conversationHistory,
        Action<string>? onStreamingText,
        CancellationToken cancellationToken)
    {
        var imageBytes = await File.ReadAllBytesAsync(captureResult.FilePath, cancellationToken);
        var effectivePrompt = string.IsNullOrWhiteSpace(transcriptText)
            ? userPrompt
            : $"{userPrompt}{Environment.NewLine}{Environment.NewLine}User said: {transcriptText}";
        var messages = new List<object>();
        foreach (var conversationTurn in conversationHistory)
        {
            messages.Add(new
            {
                role = "user",
                content = conversationTurn.UserText
            });
            messages.Add(new
            {
                role = "assistant",
                content = conversationTurn.AssistantText
            });
        }

        messages.Add(new
        {
            role = "user",
            content = new object[]
            {
                new
                {
                    type = "image",
                    source = new
                    {
                        type = "base64",
                        media_type = "image/png",
                        data = Convert.ToBase64String(imageBytes)
                    }
                },
                new
                {
                    type = "text",
                    text = $"Foreground window title: {captureResult.WindowTitle}"
                },
                new
                {
                    type = "text",
                    text = effectivePrompt
                }
            }
        });

        var requestBody = new
        {
            model = string.IsNullOrWhiteSpace(SelectedModel) ? DefaultModel : SelectedModel,
            max_tokens = 512,
            stream = true,
            system = "You are a concise desktop tutor. Describe what is visible, identify the likely current task, and suggest the next concrete action. If helpful, you may include a point tag in the form [POINT:x,y:label:screenN].",
            messages
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{WorkerBaseUrl}/chat")
        {
            Content = JsonContent.Create(requestBody)
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorText = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(errorText)
                ? $"Worker request failed with status {(int)response.StatusCode}."
                : errorText);
        }

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var streamReader = new StreamReader(responseStream);

        var builder = new StringBuilder();
        var model = string.IsNullOrWhiteSpace(SelectedModel) ? DefaultModel : SelectedModel;
        while (!streamReader.EndOfStream)
        {
            var line = await streamReader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data:", StringComparison.Ordinal))
            {
                continue;
            }

            var payload = line["data:".Length..].Trim();
            if (payload == "[DONE]")
            {
                break;
            }

            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.TryGetProperty("type", out var typeProperty))
            {
                var eventType = typeProperty.GetString();
                if (eventType == "message_start"
                    && root.TryGetProperty("message", out var messageProperty)
                    && messageProperty.TryGetProperty("model", out var modelProperty))
                {
                    model = modelProperty.GetString() ?? model;
                    continue;
                }

                if (eventType == "content_block_delta"
                    && root.TryGetProperty("delta", out var deltaProperty)
                    && deltaProperty.TryGetProperty("text", out var textProperty))
                {
                    var chunk = textProperty.GetString();
                    if (!string.IsNullOrEmpty(chunk))
                    {
                        builder.Append(chunk);
                        onStreamingText?.Invoke(builder.ToString());
                    }
                }
            }
        }

        var rawResponseText = builder.ToString().Trim();
        if (string.IsNullOrWhiteSpace(rawResponseText))
        {
            throw new InvalidOperationException("Worker response stream ended without text content.");
        }

        var pointHint = TryParsePointHint(rawResponseText, captureResult);
        var cleanedResponseText = PointTagRegex.Replace(rawResponseText, string.Empty).Trim();

        return new ChatAnalysisResult
        {
            ResponseText = string.IsNullOrWhiteSpace(cleanedResponseText) ? rawResponseText : cleanedResponseText,
            Model = model,
            PointHint = pointHint,
            WasStreamed = true
        };
    }

    private static PointHint? TryParsePointHint(string rawResponseText, ScreenCaptureResult captureResult)
    {
        var match = PointTagRegex.Match(rawResponseText);
        if (!match.Success)
        {
            return null;
        }

        return new PointHint
        {
            X = double.Parse(match.Groups["x"].Value),
            Y = double.Parse(match.Groups["y"].Value),
            SourceWidth = captureResult.Width,
            SourceHeight = captureResult.Height,
            WindowLeft = captureResult.WindowLeft,
            WindowTop = captureResult.WindowTop,
            Label = match.Groups["label"].Value.Trim(),
            ScreenName = match.Groups["screen"].Value.Trim()
        };
    }

    public async Task<WorkerDiagnosticsResult> GetWorkerDiagnosticsAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{WorkerBaseUrl}/transcribe-token");
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(responseText);
        var root = document.RootElement;
        var token = root.TryGetProperty("token", out var tokenProperty)
            ? tokenProperty.GetString() ?? string.Empty
            : string.Empty;

        var tokenPreview = token.Length <= 14 ? token : $"{token[..10]}...";

        return new WorkerDiagnosticsResult
        {
            TokenPreview = string.IsNullOrWhiteSpace(tokenPreview) ? "empty token returned" : tokenPreview
        };
    }

    public async Task<SpeechSynthesisResult> SynthesizeSpeechAsync(string text, CancellationToken cancellationToken)
    {
        var requestBody = new
        {
            text,
            model_id = "eleven_flash_v2_5"
        };

        using var response = await _httpClient.PostAsJsonAsync($"{WorkerBaseUrl}/tts", requestBody, cancellationToken);
        response.EnsureSuccessStatusCode();

        var filePath = Path.Combine(Path.GetTempPath(), $"slutty-tts-{DateTime.UtcNow:yyyyMMddHHmmssfff}.mp3");
        await using var fileStream = File.Create(filePath);
        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await responseStream.CopyToAsync(fileStream, cancellationToken);

        var fileInfo = new FileInfo(filePath);

        return new SpeechSynthesisResult
        {
            FilePath = filePath,
            ByteCount = checked((int)fileInfo.Length)
        };
    }
}
