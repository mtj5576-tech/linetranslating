using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Numerics;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace STranslate.Plugin.Tts.MicrosoftEdge;

/// <summary>
/// Direct Microsoft Edge Read Aloud WebSocket TTS client with v2 Sec-MS-GEC authentication
/// and automatic language-aware neural voice selection.
/// </summary>
public static class EdgeTtsClient
{
    private const string TrustedClientToken = "6A5AA1D4EAFF4E9FB37E23D68491D6F4";
    private const string ChromiumFullVersion = "143.0.3650.75";
    private const string ChromiumMajorVersion = "143";
    private const string SecMsGecVersion = "2-" + ChromiumFullVersion;
    private const string WssBaseUrl = "wss://speech.platform.bing.com/consumer/speech/synthesize/readaloud/edge/v1";
    private const string OriginHeader = "chrome-extension://jdiccldimpdaibmpdkjnbmckianbfold";
    private const string UserAgentHeader =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/" +
        ChromiumMajorVersion + ".0.0.0 Safari/537.36 Edg/" + ChromiumMajorVersion + ".0.0.0";
    private const string OutputFormat = "audio-24khz-48kbitrate-mono-mp3";
    private const long WinEpochSeconds = 11644473600L;
    private const int MaxChunkChars = 2400;

    private static readonly byte[] AudioHeaderMarker = Encoding.ASCII.GetBytes("Path:audio\r\n");
    private static readonly HttpClient ClockSyncHttpClient = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static double _clockSkewSeconds;

    private static readonly uint[] Sha256Initial =
    [
        0x6A09E667u, 0xBB67AE85u, 0x3C6EF372u, 0xA54FF53Au,
        0x510E527Fu, 0x9B05688Cu, 0x1F83D9ABu, 0x5BE0CD19u
    ];

    private static readonly uint[] Sha256State =
    [
        0xFD9FBEA2u, 0x91243CE7u, 0xBE499094u, 0xCD2E1E0Au,
        0x6C006F49u, 0x04BD35ABu, 0xFEB0A7E4u, 0x03EFFBD2u
    ];

    private static readonly uint[] Sha256Schedule =
    [
        0xEB24BF9Eu, 0x1558691Fu, 0xA0C09EE2u, 0x0CFA32BAu,
        0xA622EE8Cu, 0xD1DD9491u, 0xC0DD25A0u, 0xF9E70AB6u,
        0xF0C31573u, 0x7058CE4Eu, 0x7188E606u, 0x00E5AB33u,
        0xD258B060u, 0x72766564u
    ];

    private static readonly uint[] Sha256RoundConstants =
    [
        0x428A2F98u, 0x71374491u, 0xB5C0FBCFu, 0xE9B5DBA5u, 0x3956C25Bu, 0x59F111F1u, 0x923F82A4u, 0xAB1C5ED5u,
        0xD807AA98u, 0x12835B01u, 0x243185BEu, 0x550C7DC3u, 0x72BE5D74u, 0x80DEB1FEu, 0x9BDC06A7u, 0xC19BF174u,
        0xE49B69C1u, 0xEFBE4786u, 0x0FC19DC6u, 0x240CA1CCu, 0x2DE92C6Fu, 0x4A7484AAu, 0x5CB0A9DCu, 0x76F988DAu,
        0x983E5152u, 0xA831C66Du, 0xB00327C8u, 0xBF597FC7u, 0xC6E00BF3u, 0xD5A79147u, 0x06CA6351u, 0x14292967u,
        0x27B70A85u, 0x2E1B2138u, 0x4D2C6DFCu, 0x53380D13u, 0x650A7354u, 0x766A0ABBu, 0x81C2C92Eu, 0x92722C85u,
        0xA2BFE8A1u, 0xA81A664Bu, 0xC24B8B70u, 0xC76C51A3u, 0xD192E819u, 0xD6990624u, 0xF40E3585u, 0x106AA070u,
        0x19A4C116u, 0x1E376C08u, 0x2748774Cu, 0x34B0BCB5u, 0x391C0CB3u, 0x4ED8AA4Au, 0x5B9CCA4Fu, 0x682E6FF3u,
        0x748F82EEu, 0x78A5636Fu, 0x84C87814u, 0x8CC70208u, 0x90BEFFFAu, 0xA4506CEBu, 0xBEF9A3F7u, 0xC67178F2u
    ];

    private const uint Sha256Adjustment = 0xC9DC06A7u;
    private const uint Sha256Sigma0Adjustment = 0x059C0B80u;
    private const uint Sha256Sigma1Adjustment = 0x000B92C0u;

    private static readonly (uint Coeff, uint Offset)[] Cs64Coefficients =
    [
        (0xE82E91B1u, 0xB32700D0u),
        (0x44DE24C6u, 0x88DFF51Du),
        (0x3BEB65BCu, 0x29514038u),
        (0xC89C5933u, 0xB328CBDFu),
        (0x8D1EC211u, 0xD405B4D5u),
        (0x314EF5D5u, 0x26E55F3Cu),
        (0xE92491B1u, 0x607801C6u),
        (0xF0A5B9D5u, 0x82B2C1FBu),
        (0x06064CF3u, 0xFA51A3DAu),
        (0xDA79FA60u, 0x207CC464u),
        (0xBED20560u, 0x3C3C74F3u),
        (0x89F9C9F8u, 0xD2D14B61u),
        (0x35FA38C6u, 0xBB04A2C1u),
        (0xCB49E3C6u, 0xC5626167u)
    ];

    private const uint Cs64Factor = 0x82893933u;
    private const uint Cs64Adjustment0 = 0xF2F90B1Au;
    private const uint Cs64Adjustment1 = 0x0B1A0000u;

    public static async Task<byte[]> SynthesizeAsync(
        string text,
        string? configuredVoice,
        double speed,
        int pitch,
        CancellationToken cancellationToken = default)
    {
        var cleaned = SanitizeText(text);
        if (string.IsNullOrWhiteSpace(cleaned))
            return [];

        var voice = ResolveVoice(cleaned, configuredVoice);
        var chunks = SplitIntoChunks(cleaned, MaxChunkChars);

        using var output = new MemoryStream();
        foreach (var chunk in chunks)
        {
            var audio = await SynthesizeChunkWithRetryAsync(chunk, voice, speed, pitch, cancellationToken)
                .ConfigureAwait(false);
            if (audio.Length > 0)
                await output.WriteAsync(audio, cancellationToken).ConfigureAwait(false);
        }

        return output.ToArray();
    }

    public static string ResolveVoice(string text, string? configuredVoice)
    {
        if (!string.IsNullOrWhiteSpace(configuredVoice) &&
            !configuredVoice.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            return configuredVoice.Trim();
        }

        int cjkCount = 0;
        int japaneseKanaCount = 0;
        int koreanCount = 0;
        int cyrillicCount = 0;
        int latinCount = 0;

        foreach (var ch in text)
        {
            if (ch is >= '\u3040' and <= '\u30FF')
                japaneseKanaCount++;
            else if (ch is >= '\uAC00' and <= '\uD7AF' or >= '\u1100' and <= '\u11FF')
                koreanCount++;
            else if (ch is >= '\u4E00' and <= '\u9FFF' or >= '\u3400' and <= '\u4DBF')
                cjkCount++;
            else if (ch is >= '\u0400' and <= '\u04FF')
                cyrillicCount++;
            else if (ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z')
                latinCount++;
        }

        if (japaneseKanaCount > 0)
            return "ja-JP-NanamiNeural";
        if (koreanCount > 0)
            return "ko-KR-SunHiNeural";
        if (cjkCount > 0 && cjkCount * 3 >= latinCount)
            return "zh-CN-XiaoxiaoNeural";
        if (cyrillicCount > latinCount && cyrillicCount > 0)
            return "ru-RU-SvetlanaNeural";

        return "en-US-AvaMultilingualNeural";
    }

    public static string GenerateSecMsGecV2(double? unixTimestamp = null)
    {
        var ts = unixTimestamp ?? (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 + Volatile.Read(ref _clockSkewSeconds));
        var ticks = ts + WinEpochSeconds;
        ticks -= ticks % 300.0;
        var fileTimeTicks = (long)Math.Round(ticks * 10_000_000.0, MidpointRounding.AwayFromZero);
        var strToHash = $"{fileTimeTicks}{TrustedClientToken}";
        var data = Encoding.ASCII.GetBytes(strToHash);

        var sha256 = ComputeModifiedSha256(data);
        var (csA, csB) = ComputeCs64(data, sha256);

        Span<byte> csBytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(csBytes.Slice(0, 4), csA);
        BinaryPrimitives.WriteUInt32LittleEndian(csBytes.Slice(4, 4), csB);

        return $"{Convert.ToHexString(csBytes)}-{Convert.ToHexString(sha256)}";
    }

    private static async Task<byte[]> SynthesizeChunkWithRetryAsync(
        string text,
        string voice,
        double speed,
        int pitch,
        CancellationToken cancellationToken)
    {
        try
        {
            return await SynthesizeChunkOnceAsync(text, voice, speed, pitch, cancellationToken).ConfigureAwait(false);
        }
        catch (WebSocketException)
        {
            await SyncServerClockAsync(cancellationToken).ConfigureAwait(false);
            return await SynthesizeChunkOnceAsync(text, voice, speed, pitch, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task SyncServerClockAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Head, "https://speech.platform.bing.com/");
            using var resp = await ClockSyncHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (resp.Headers.Date.HasValue)
            {
                var skew = (resp.Headers.Date.Value - DateTimeOffset.UtcNow).TotalSeconds;
                Volatile.Write(ref _clockSkewSeconds, skew);
            }
        }
        catch
        {
            // Ignore clock sync errors and proceed with current clock.
        }
    }

    private static async Task<byte[]> SynthesizeChunkOnceAsync(
        string text,
        string voice,
        double speed,
        int pitch,
        CancellationToken cancellationToken)
    {
        var connectionId = Guid.NewGuid().ToString("N");
        var requestId = Guid.NewGuid().ToString("N");
        var secMsGec = GenerateSecMsGecV2();
        var muid = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        var uri = new Uri(
            $"{WssBaseUrl}?TrustedClientToken={TrustedClientToken}" +
            $"&Sec-MS-GEC={secMsGec}&Sec-MS-GEC-Version={SecMsGecVersion}&ConnectionId={connectionId}");

        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("Origin", OriginHeader);
        ws.Options.SetRequestHeader("User-Agent", UserAgentHeader);
        ws.Options.SetRequestHeader("Pragma", "no-cache");
        ws.Options.SetRequestHeader("Cache-Control", "no-cache");
        ws.Options.SetRequestHeader("Accept-Language", "en-US,en;q=0.9");
        ws.Options.SetRequestHeader("Cookie", $"muid={muid};");

        await ws.ConnectAsync(uri, cancellationToken).ConfigureAwait(false);

        var timestamp = DateTime.UtcNow.ToString("ddd MMM dd yyyy HH:mm:ss 'GMT+0000 (Coordinated Universal Time)'", CultureInfo.InvariantCulture);

        var configMsg =
            $"X-Timestamp:{timestamp}\r\n" +
            "Content-Type:application/json; charset=utf-8\r\n" +
            "Path:speech.config\r\n\r\n" +
            $"{{\"context\":{{\"synthesis\":{{\"audio\":{{\"metadataoptions\":{{\"sentenceBoundaryEnabled\":\"false\",\"wordBoundaryEnabled\":\"false\"}},\"outputFormat\":\"{OutputFormat}\"}}}}}}}}\r\n";

        await SendTextAsync(ws, configMsg, cancellationToken).ConfigureAwait(false);

        var ratePct = (int)Math.Round((Math.Clamp(speed, 0.5, 2.0) - 1.0) * 100.0);
        var rateStr = ratePct >= 0 ? $"+{ratePct}%" : $"{ratePct}%";
        var pitchHz = Math.Clamp(pitch, -50, 50);
        var pitchStr = pitchHz >= 0 ? $"+{pitchHz}Hz" : $"{pitchHz}Hz";
        var lang = ExtractLocaleFromVoice(voice);
        var escapedText = SecurityElement.Escape(text) ?? string.Empty;

        var ssml =
            $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='{lang}'>" +
            $"<voice name='{voice}'>" +
            $"<prosody pitch='{pitchStr}' rate='{rateStr}' volume='+0%'>{escapedText}</prosody>" +
            "</voice></speak>";

        var ssmlMsg =
            $"X-RequestId:{requestId}\r\n" +
            "Content-Type:application/ssml+xml\r\n" +
            $"X-Timestamp:{timestamp}Z\r\n" +
            "Path:ssml\r\n\r\n" +
            ssml;

        await SendTextAsync(ws, ssmlMsg, cancellationToken).ConfigureAwait(false);

        using var audioBuffer = new MemoryStream();
        var recvBuf = new byte[16384];
        using var messageBuffer = new MemoryStream();

        while (ws.State == WebSocketState.Open)
        {
            messageBuffer.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(recvBuf, cancellationToken).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                    break;
                if (result.Count > 0)
                    messageBuffer.Write(recvBuf, 0, result.Count);
            }
            while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close)
                break;

            var payload = messageBuffer.ToArray();
            if (result.MessageType == WebSocketMessageType.Text)
            {
                var msgText = Encoding.UTF8.GetString(payload);
                if (msgText.Contains("Path:turn.end", StringComparison.Ordinal))
                    break;
            }
            else if (result.MessageType == WebSocketMessageType.Binary && payload.Length > 2)
            {
                var headerLength = BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(0, 2));
                var dataStart = 2 + headerLength;
                if (dataStart < payload.Length)
                {
                    var headerSpan = payload.AsSpan(2, headerLength);
                    if (headerSpan.IndexOf(AudioHeaderMarker) >= 0)
                    {
                        audioBuffer.Write(payload, dataStart, payload.Length - dataStart);
                    }
                }
            }
        }

        if (ws.State == WebSocketState.Open)
        {
            try
            {
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch
            {
                // Ignore graceful close errors.
            }
        }

        return audioBuffer.ToArray();
    }

    private static Task SendTextAsync(ClientWebSocket ws, string message, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(message);
        return ws.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
    }

    private static string ExtractLocaleFromVoice(string voice)
    {
        var parts = voice.Split('-');
        return parts.Length >= 2 ? $"{parts[0]}-{parts[1]}" : "en-US";
    }

    private static string SanitizeText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch is '\t' or '\n' or '\r' || (ch >= 0x20 && ch != 0x7F))
                sb.Append(ch);
            else
                sb.Append(' ');
        }
        return sb.ToString().Trim();
    }

    private static List<string> SplitIntoChunks(string text, int maxChars)
    {
        var result = new List<string>();
        if (text.Length <= maxChars)
        {
            result.Add(text);
            return result;
        }

        int start = 0;
        while (start < text.Length)
        {
            int len = Math.Min(maxChars, text.Length - start);
            if (start + len < text.Length)
            {
                int breakPos = text.LastIndexOfAny(['\n', '。', '！', '？', '.', '!', '?', ' '], start + len - 1, len);
                if (breakPos > start)
                    len = breakPos - start + 1;
            }
            var segment = text.Substring(start, len).Trim();
            if (segment.Length > 0)
                result.Add(segment);
            start += len;
        }

        return result;
    }

    private static uint Rol16(uint value) => (value << 16) | (value >> 16);

    private static uint Sigma0(uint value) =>
        BitOperations.RotateRight(value, 7) ^ BitOperations.RotateRight(value, 18) ^ (value >> 3);

    private static uint Sigma1(uint value) =>
        BitOperations.RotateRight(value, 17) ^ BitOperations.RotateRight(value, 19) ^ (value >> 10);

    private static uint[] Sha256Rounds(uint[] state, uint[] words, int firstRound = 0)
    {
        unchecked
        {
            uint a = state[0], b = state[1], c = state[2], d = state[3];
            uint e = state[4], f = state[5], g = state[6], h = state[7];

            for (int index = firstRound; index < 64; index++)
            {
                uint k = (firstRound == 14 && index == 14) ? Sha256Adjustment : Sha256RoundConstants[index];
                uint s1 = BitOperations.RotateRight(e, 6) ^ BitOperations.RotateRight(e, 11) ^ BitOperations.RotateRight(e, 25);
                uint ch = g ^ (e & (f ^ g));
                uint t1 = h + s1 + ch + k + words[index];
                uint s0 = BitOperations.RotateRight(a, 2) ^ BitOperations.RotateRight(a, 13) ^ BitOperations.RotateRight(a, 22);
                uint maj = (a & b) | (c & (a | b));
                uint t2 = s0 + maj;

                h = g;
                g = f;
                f = e;
                e = d + t1;
                d = c;
                c = b;
                b = a;
                a = t1 + t2;
            }

            return [a, b, c, d, e, f, g, h];
        }
    }

    private static void ExpandSha256Schedule(uint[] words, int firstWord = 16)
    {
        unchecked
        {
            for (int index = firstWord; index < 64; index++)
            {
                words[index] = Sigma1(words[index - 2]) + words[index - 7] + Sigma0(words[index - 15]) + words[index - 16];
            }
        }
    }

    private static uint[] ComputeSha256Init(ReadOnlySpan<byte> data7)
    {
        unchecked
        {
            var words = new uint[64];
            words[14] = ((uint)data7[0] << 16) | ((uint)data7[1] << 8) | data7[2];
            words[15] = BinaryPrimitives.ReadUInt32BigEndian(data7.Slice(3, 4));

            for (int index = 16; index < 30; index++)
            {
                uint value = Sha256Schedule[index - 16];
                if (index - 2 >= 14)
                {
                    uint s1 = Sigma1(words[index - 2]);
                    value += index == 16 ? (s1 ^ Sha256Sigma1Adjustment) : s1;
                }
                if (index - 7 >= 14)
                {
                    value += words[index - 7];
                }
                if (index - 15 >= 14)
                {
                    uint s0 = Sigma0(words[index - 15]);
                    value += index == 29 ? (s0 ^ Sha256Sigma0Adjustment) : s0;
                }
                words[index] = value;
            }

            words[30] = Sigma1(words[28]) + words[23] + Sigma0(words[15]) + words[14]
                        + Sha256Adjustment - Sha256RoundConstants[14];
            ExpandSha256Schedule(words, 31);

            var working = Sha256Rounds(Sha256State, words, 14);
            var result = new uint[8];
            for (int i = 0; i < 8; i++)
                result[i] = Sha256Initial[i] + working[i];
            return result;
        }
    }

    private static byte[] ComputeModifiedSha256(byte[] data)
    {
        unchecked
        {
            if (data.Length < 7)
                throw new ArgumentException("Token salt must contain at least seven bytes.", nameof(data));

            ulong totalLength = (ulong)(57 + data.Length);
            int tailLen = data.Length - 7;
            int padZeros = (int)(((55L - (long)(totalLength % 64)) + 64L) % 64L);
            var padded = new byte[tailLen + 1 + padZeros + 8];
            Buffer.BlockCopy(data, 7, padded, 0, tailLen);
            padded[tailLen] = 0x80;
            BinaryPrimitives.WriteUInt64BigEndian(padded.AsSpan(padded.Length - 8, 8), totalLength * 8UL);

            var state = ComputeSha256Init(data.AsSpan(0, 7));
            var words = new uint[64];

            for (int offset = 0; offset < padded.Length; offset += 64)
            {
                for (int i = 0; i < 16; i++)
                    words[i] = BinaryPrimitives.ReadUInt32BigEndian(padded.AsSpan(offset + i * 4, 4));
                ExpandSha256Schedule(words, 16);
                var working = Sha256Rounds(state, words, 0);
                for (int i = 0; i < 8; i++)
                    state[i] += working[i];
            }

            var output = new byte[32];
            for (int i = 0; i < 8; i++)
                BinaryPrimitives.WriteUInt32BigEndian(output.AsSpan(i * 4, 4), state[i]);
            return output;
        }
    }

    private static (uint First, uint Second) ComputeCs64(byte[] data, byte[] digest)
    {
        unchecked
        {
            uint keyA = BinaryPrimitives.ReadUInt32LittleEndian(digest.AsSpan(0, 4)) | 1u;
            uint keyB = BinaryPrimitives.ReadUInt32LittleEndian(digest.AsSpan(4, 4)) | 1u;
            uint factor0 = keyA * Cs64Factor;
            uint factor1 = keyB * Cs64Factor;

            var terms = new List<uint>(32);
            var offsets = new List<uint>(32);

            for (int i = 0; i < Cs64Coefficients.Length; i++)
            {
                terms.Add(Cs64Coefficients[i].Coeff * (i % 2 == 0 ? factor0 : factor1));
                offsets.Add(Cs64Coefficients[i].Offset);
            }

            var prefixed = new byte[data.Length + 1];
            Buffer.BlockCopy(data, 0, prefixed, 1, data.Length);
            int paddedLen = prefixed.Length + ((4 - (prefixed.Length % 4)) % 4);
            var padded = new byte[paddedLen];
            Buffer.BlockCopy(prefixed, 0, padded, 0, prefixed.Length);

            var words = new List<uint>(paddedLen / 4 + 1);
            for (int i = 0; i < paddedLen; i += 4)
                words.Add(BinaryPrimitives.ReadUInt32LittleEndian(padded.AsSpan(i, 4)));
            if (words.Count % 2 != 0)
                words.Add(0u);

            for (int i = 0; i < words.Count; i++)
            {
                uint word = words[i];
                uint term = word * (i % 2 == 0 ? keyA : keyB);
                uint offset = Rol16(word) * (i % 2 == 0 ? 0xEF0569FBu : 0xC31713DBu);
                if (i == 0)
                {
                    term += Cs64Adjustment0 * factor0;
                    offset += Cs64Adjustment1;
                }
                terms.Add(term);
                offsets.Add(offset);
            }

            uint swapAcc = 0, swapLast = 0, state = 0, acc = 0;
            for (int i = 0; i < terms.Count; i += 2)
            {
                uint x = terms[i];
                uint y = terms[i + 1];

                uint t = Rol16(offsets[i] + x);
                uint q = t * 0x76F50F34u;
                swapAcc += Rol16(q) * 0xC3EFEA97u + q;

                t = Rol16(offsets[i + 1] + y);
                q = t * 0x1881CE3Cu;
                swapLast = Rol16(q) * 0x35BD1EC9u + q;
                swapAcc += swapLast;

                state = state * keyA + x;
                state = Rol16(state) * 0xCF98B111u;
                state = Rol16(state) * 0x87085B9Fu;
                state = Rol16(state) * 0x12CEB96Du;
                state = Rol16(state) * 0x257E1D83u;
                acc += state;

                t = state * keyB + y;
                t = Rol16(t) * 0xA27416F5u;
                t = Rol16(t) * 0xD38396FFu;
                state = Rol16(Rol16(t) * 0x7C932B89u) * 0xBFA49F69u;
                acc += state;
            }

            return (swapLast ^ state, swapAcc ^ acc);
        }
    }
}
