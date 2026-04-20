using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Slutty.App.Models;

namespace Slutty.App.Services;

public sealed class AssemblyAiStreamingTranscriptionService : IAudioTranscriptionService
{
    private const int SampleRate = 16000;
    private const int BytesPer100MsChunk = 3200;
    private readonly HttpClient _httpClient;
    private readonly Func<string> _workerBaseUrlAccessor;

    public AssemblyAiStreamingTranscriptionService(HttpClient httpClient, Func<string> workerBaseUrlAccessor)
    {
        _httpClient = httpClient;
        _workerBaseUrlAccessor = workerBaseUrlAccessor;
    }

    public async Task<TranscriptionResult> TranscribeAsync(string audioFilePath, CancellationToken cancellationToken)
    {
        var token = await FetchTemporaryTokenAsync(cancellationToken);
        var transcriptSegments = new List<string>();
        using var clientWebSocket = new ClientWebSocket();
        var endpoint = new Uri(
            $"wss://streaming.assemblyai.com/v3/ws?speech_model=u3-rt-pro&sample_rate={SampleRate}&format_turns=true&token={Uri.EscapeDataString(token)}");

        await clientWebSocket.ConnectAsync(endpoint, cancellationToken);

        var receiveTask = ReceiveMessagesAsync(clientWebSocket, transcriptSegments, cancellationToken);
        await SendAudioFileAsync(clientWebSocket, audioFilePath, cancellationToken);
        await SendTerminateMessageAsync(clientWebSocket, cancellationToken);
        await receiveTask;

        var finalTranscript = string.Join(" ", transcriptSegments).Trim();

        return new TranscriptionResult
        {
            Text = string.IsNullOrWhiteSpace(finalTranscript) ? "(no speech recognized)" : finalTranscript,
            ProviderName = "AssemblyAI Streaming"
        };
    }

    private async Task<string> FetchTemporaryTokenAsync(CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsync($"{_workerBaseUrlAccessor().TrimEnd('/')}/transcribe-token", null, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        if (!document.RootElement.TryGetProperty("token", out var tokenProperty))
        {
            throw new InvalidOperationException("Worker token response did not include a token.");
        }

        var token = tokenProperty.GetString();
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Worker token response contained an empty token.");
        }

        return token;
    }

    private static async Task SendAudioFileAsync(ClientWebSocket clientWebSocket, string audioFilePath, CancellationToken cancellationToken)
    {
        using var waveReader = new WaveFileReader(audioFilePath);
        var audioBuffer = new byte[BytesPer100MsChunk];

        while (true)
        {
            var bytesRead = waveReader.Read(audioBuffer, 0, audioBuffer.Length);
            if (bytesRead <= 0)
            {
                break;
            }

            await clientWebSocket.SendAsync(
                new ArraySegment<byte>(audioBuffer, 0, bytesRead),
                WebSocketMessageType.Binary,
                true,
                cancellationToken);

            await Task.Delay(100, cancellationToken);
        }
    }

    private static async Task SendTerminateMessageAsync(ClientWebSocket clientWebSocket, CancellationToken cancellationToken)
    {
        var terminatePayload = Encoding.UTF8.GetBytes("{\"type\":\"Terminate\"}");
        await clientWebSocket.SendAsync(
            new ArraySegment<byte>(terminatePayload),
            WebSocketMessageType.Text,
            true,
            cancellationToken);
    }

    private static async Task ReceiveMessagesAsync(
        ClientWebSocket clientWebSocket,
        List<string> transcriptSegments,
        CancellationToken cancellationToken)
    {
        var receiveBuffer = new byte[8192];

        while (clientWebSocket.State == WebSocketState.Open || clientWebSocket.State == WebSocketState.CloseSent)
        {
            using var messageBuffer = new MemoryStream();
            WebSocketReceiveResult receiveResult;

            do
            {
                receiveResult = await clientWebSocket.ReceiveAsync(new ArraySegment<byte>(receiveBuffer), cancellationToken);
                if (receiveResult.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                messageBuffer.Write(receiveBuffer, 0, receiveResult.Count);
            }
            while (!receiveResult.EndOfMessage);

            if (receiveResult.MessageType != WebSocketMessageType.Text)
            {
                continue;
            }

            var messageText = Encoding.UTF8.GetString(messageBuffer.ToArray());
            using var document = JsonDocument.Parse(messageText);
            var root = document.RootElement;
            if (!root.TryGetProperty("type", out var typeProperty))
            {
                continue;
            }

            var messageType = typeProperty.GetString();
            if (messageType == "Turn")
            {
                var transcript = root.TryGetProperty("transcript", out var transcriptProperty)
                    ? transcriptProperty.GetString() ?? string.Empty
                    : string.Empty;
                var endOfTurn = root.TryGetProperty("end_of_turn", out var endOfTurnProperty)
                    && endOfTurnProperty.GetBoolean();

                if (endOfTurn && !string.IsNullOrWhiteSpace(transcript))
                {
                    transcriptSegments.Add(transcript.Trim());
                }
            }
            else if (messageType == "Termination")
            {
                return;
            }
        }
    }
}
