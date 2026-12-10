using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ManagedBass;
using osu.Framework.Logging;

namespace PamelloV7.Experiments.Game.Components;

/// <summary>
/// Plays a live MP3 stream (a Pamello internet speaker's /Audio/Out) with as little delay as possible:
/// the HTTP body is decoded by BASS frame by frame as it arrives, kept in a small jitter buffer that shrinks itself to
/// what the network actually needs, and pulled straight from that buffer by an output channel with no playback buffer.
/// <see cref="Started"/> fires once audio is coming out; <see cref="Ended"/> once, when the stream stops for any reason.
/// Callbacks come from background threads.
/// </summary>
public sealed class LiveAudioStream : IDisposable
{
    /// <summary>Buffered audio needed before playing (at the start, and again after running dry).</summary>
    private const double start_ms = 100;

    /// <summary>The least the buffer may keep when it trims itself: room for the network's jitter.</summary>
    private const double safety_ms = 30;

    /// <summary>How long the buffer has to stay above <see cref="safety_ms"/> before the extra is skipped.</summary>
    private const double trim_window_ms = 2000;

    /// <summary>Skipped audio is crossfaded into what follows over this many sample frames (2 ms), so it doesn't click.</summary>
    private const int crossfade_frames = 96;

    /// <summary>
    /// The server sends audio continuously (silence while paused), so this long without data means the stream is dead,
    /// even if the connection is still open (a removed speaker's stream just stops).
    /// </summary>
    private const int stall_ms = 1500;

    public event Action Started;
    public event Action Ended;

    private readonly string url;
    private readonly HttpClient http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    private readonly CancellationTokenSource cancellation = new CancellationTokenSource();

    private Stream network;
    private long lastDataTime;
    private Timer stallCheck;

    // BASS keeps calling these, so they're kept alive here.
    private FileProcedures fileProcedures;
    private StreamProcedure outputProcedure;

    private int decoder;
    private int output;
    private int channels;
    private int sampleRate;

    // Decoding: until the decoder is created, BASS reads ahead to work out the format (~128 KB, seconds of live audio).
    // It's given copies of the first frame instead, so it starts right away.
    private bool decoderCreated;
    private readonly List<byte> headerData = new List<byte>();
    private byte[] firstFrame;

    // Decoded audio waiting to be played (interleaved floats).
    private readonly object bufferLock = new object();
    private float[] buffer;
    private int bufferStart;
    private int bufferCount;
    private bool buffering = true;
    private double lowestInWindow = double.MaxValue;
    private DateTime windowStart = DateTime.UtcNow;
    private float[] outputScratch = Array.Empty<float>();

    private bool started;
    private int ended;
    private bool disposed;

    public LiveAudioStream(string url) {
        this.url = url;
    }

    /// <summary>Connects and starts decoding. Returns once audio is flowing in (or throws if it can't).</summary>
    public async Task StartAsync() {
        var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        network = await response.Content.ReadAsStreamAsync(cancellation.Token).ConfigureAwait(false);

        lastDataTime = Environment.TickCount64;
        stallCheck = new Timer(_ => {
            // Cancelling ends the waiting read, which ends the stream.
            if (Environment.TickCount64 - Interlocked.Read(ref lastDataTime) > stall_ms) cancellation.Cancel();
        }, null, 250, 250);

        // Decoding blocks on the network, so it gets a thread of its own.
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(() => decode(ready)) { IsBackground = true, Name = "Speaker decoder", Priority = ThreadPriority.AboveNormal }.Start();
        await ready.Task.ConfigureAwait(false);
    }

    private void decode(TaskCompletionSource ready) {
        try {
            useGameDevice();

            fileProcedures = new FileProcedures
            {
                Close = _ => { },
                Length = _ => 0,
                Read = readNetwork,
                Seek = (_, _) => false,
            };

            decoder = Bass.CreateStream(StreamSystem.NoBuffer, BassFlags.Decode | BassFlags.Float, fileProcedures);
            if (decoder == 0) throw new InvalidOperationException($"BASS couldn't decode the stream: {Bass.LastError}");
            decoderCreated = true;

            var info = Bass.ChannelGetInfo(decoder);
            channels = info.Channels;
            sampleRate = info.Frequency;
            buffer = new float[sampleRate * channels * 2];

            outputProcedure = fillOutput;
            output = Bass.CreateStream(sampleRate, channels, BassFlags.Float, outputProcedure);
            if (output == 0) throw new InvalidOperationException($"BASS couldn't create the output: {Bass.LastError}");

            // No playback buffer: the device pulls straight from the jitter buffer.
            Bass.ChannelSetAttribute(output, ChannelAttribute.Buffer, 0);
            Bass.ChannelPlay(output);

            ready.TrySetResult();

            // One MP3 frame (1152 samples) at a time, so nothing waits for more than the network has delivered.
            var frame = new float[1152 * channels];

            while (!cancellation.IsCancellationRequested) {
                int bytes = Bass.ChannelGetData(decoder, frame, frame.Length * sizeof(float));
                if (bytes <= 0) break;

                push(frame, bytes / sizeof(float));
            }
        }
        catch (Exception e) {
            if (!ready.TrySetException(e) && !cancellation.IsCancellationRequested)
                Logger.Error(e, "Speaker: the audio stream failed");
        }
        finally {
            if (output != 0) Bass.StreamFree(output);
            if (decoder != 0) Bass.StreamFree(decoder);

            end();
        }
    }

    /// <summary>
    /// Uses the audio device osu!framework opened (BASS picks the device per thread, and this is a thread of our own).
    /// </summary>
    private static void useGameDevice() {
        for (int i = 1; Bass.GetDeviceInfo(i, out var device); i++) {
            if (!device.IsInitialized) continue;

            Bass.CurrentDevice = i;
            return;
        }

        throw new InvalidOperationException("No audio device is open");
    }

    /// <summary>Blocks until the network has something, then returns what's there, so decoding never waits for more.</summary>
    private int readNetwork(IntPtr target, int length, IntPtr user) {
        if (!decoderCreated && firstFrame != null) {
            int fake = Math.Min(length, firstFrame.Length);
            Marshal.Copy(firstFrame, 0, target, fake);
            return fake;
        }

        try {
            // Waiting on a cancellable read: closing the stream doesn't interrupt a read that's already waiting.
            var data = new byte[length];
            int read = network.ReadAsync(data, 0, length, cancellation.Token).GetAwaiter().GetResult();
            if (read <= 0) return 0;

            Interlocked.Exchange(ref lastDataTime, Environment.TickCount64);
            Marshal.Copy(data, 0, target, read);

            if (!decoderCreated) {
                headerData.AddRange(new ArraySegment<byte>(data, 0, read));
                firstFrame ??= findFirstFrame(headerData);
            }

            return read;
        }
        catch {
            return 0;
        }
    }

    /// <summary>The first whole MPEG-1/2 Layer III frame in the data, or null while there isn't one yet.</summary>
    private static byte[] findFirstFrame(List<byte> data) {
        ReadOnlySpan<int> bitrates = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
        ReadOnlySpan<int> sampleRates = [44100, 48000, 32000, 0];

        for (int i = 0; i + 4 <= data.Count; i++) {
            if (data[i] != 0xFF || (data[i + 1] & 0xE0) != 0xE0) continue;

            int bitrate = bitrates[(data[i + 2] >> 4) & 0xF] * 1000;
            int rate = sampleRates[(data[i + 2] >> 2) & 3];
            if (bitrate == 0 || rate == 0) continue;

            int length = 144 * bitrate / rate + ((data[i + 2] >> 1) & 1);
            return i + length <= data.Count ? data.GetRange(i, length).ToArray() : null;
        }

        return null;
    }

    private double milliseconds(int samples) => samples * 1000.0 / (sampleRate * channels);
    private int samples(double milliseconds) => (int)(milliseconds * sampleRate / 1000) * channels;

    private void push(float[] data, int count) {
        lock (bufferLock) {
            if (bufferCount + count > buffer.Length)
                skip(bufferCount + count - buffer.Length);

            int write = (bufferStart + bufferCount) % buffer.Length;
            for (int i = 0; i < count; i++) buffer[(write + i) % buffer.Length] = data[i];
            bufferCount += count;
        }
    }

    /// <summary>Drops the oldest <paramref name="count"/> samples, crossfading the dropped audio into what follows.</summary>
    private void skip(int count) {
        count -= count % channels;

        int fade = Math.Min(crossfade_frames * channels, bufferCount - count);

        for (int i = 0; i < fade; i++) {
            float amount = (float)(i / channels) / crossfade_frames;
            int dropped = (bufferStart + i) % buffer.Length;
            int kept = (bufferStart + count + i) % buffer.Length;
            buffer[kept] = buffer[dropped] * (1 - amount) + buffer[kept] * amount;
        }

        bufferStart = (bufferStart + count) % buffer.Length;
        bufferCount -= count;
    }

    /// <summary>Called by BASS from the audio device whenever it needs more.</summary>
    private int fillOutput(int handle, IntPtr target, int length, IntPtr user) {
        int wanted = length / sizeof(float);
        if (outputScratch.Length < wanted) outputScratch = new float[wanted];

        bool startedNow = false;

        lock (bufferLock) {
            if (buffering && bufferCount >= samples(start_ms)) buffering = false;

            int given = buffering ? 0 : Math.Min(wanted, bufferCount);
            for (int i = 0; i < given; i++) outputScratch[i] = buffer[(bufferStart + i) % buffer.Length];
            Array.Clear(outputScratch, given, wanted - given);

            bufferStart = (bufferStart + given) % buffer.Length;
            bufferCount -= given;

            if (!buffering && given < wanted) buffering = true;

            if (given > 0 && !started) {
                started = true;
                startedNow = true;
            }

            if (!buffering) lowestInWindow = Math.Min(lowestInWindow, milliseconds(bufferCount));

            // If the buffer never got near empty for a whole window, the extra is only delay: skip it.
            if ((DateTime.UtcNow - windowStart).TotalMilliseconds >= trim_window_ms) {
                if (!buffering && lowestInWindow != double.MaxValue && lowestInWindow > safety_ms + 10)
                    skip(samples(lowestInWindow - safety_ms));

                lowestInWindow = double.MaxValue;
                windowStart = DateTime.UtcNow;
            }
        }

        Marshal.Copy(outputScratch, 0, target, wanted);

        if (startedNow) Started?.Invoke();

        return length;
    }

    private void end() {
        if (Interlocked.Exchange(ref ended, 1) == 1) return;

        stallCheck?.Dispose();

        Ended?.Invoke();
    }

    public void Dispose() {
        if (disposed) return;

        disposed = true;

        cancellation.Cancel();
        stallCheck?.Dispose();

        // Cancelling ends the waiting read, which ends decoding (and frees the channels on its way out).
        network?.Dispose();
        http.Dispose();
    }
}
