using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Stellar.Kernel.Interop;

/// <summary>
/// The conventions of flat native exports, for the C# side of every wrapper over P/Invoke: the one of the native
/// core and those of native modules.
/// </summary>
/// <remarks>
/// Every export returns a <see cref="NativeResult"/>; a failed one leaves its message as the last error of the calling
/// thread, which each library gives through an export of its own (<see cref="TextReader"/>). A yes/no answer comes
/// back through an <c>int</c>, and text through a buffer that tells the size it needs.
/// </remarks>
public static unsafe class NativeExports
{
    /// <summary>A call that fills a buffer of UTF-8 text and tells the size it needs.</summary>
    public delegate NativeResult TextReader(byte* buffer, nuint capacity, nuint* required);

    /// <summary>
    /// Throws if a call failed.
    /// </summary>
    /// <param name="result">What the call returned.</param>
    /// <param name="lastError">The export that gives the last error of the library.</param>
    /// <exception cref="NativeCoreException">The call failed.</exception>
    public static void Check(NativeResult result, TextReader lastError)
    {
        if (result != NativeResult.Ok)
        {
            throw new NativeCoreException(result, LastError(lastError));
        }
    }

    /// <summary>
    /// Reads the yes/no answer of a call.
    /// </summary>
    /// <param name="result">What the call returned.</param>
    /// <param name="answer">The answer it wrote.</param>
    /// <param name="lastError">The export that gives the last error of the library.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="NativeCoreException">The call failed.</exception>
    public static bool Ask(NativeResult result, int answer, TextReader lastError)
    {
        Check(result, lastError);
        return answer != 0;
    }

    /// <summary>
    /// Reads the text a call writes: into a buffer on the stack, or on the heap when it does not fit.
    /// </summary>
    /// <param name="reader">The call.</param>
    /// <param name="lastError">The export that gives the last error of the library.</param>
    /// <returns>The text.</returns>
    /// <exception cref="NativeCoreException">The call failed.</exception>
    public static string ReadText(TextReader reader, TextReader lastError)
    {
        Span<byte> stackBuffer = stackalloc byte[128];

        fixed (byte* buffer = stackBuffer)
        {
            nuint required;
            NativeResult result = reader(buffer, (nuint)stackBuffer.Length, &required);

            if (result == NativeResult.Ok)
            {
                return Encoding.UTF8.GetString(buffer, checked((int)required));
            }

            if (result != NativeResult.BufferTooSmall)
            {
                throw new NativeCoreException(result, LastError(lastError));
            }

            byte[] heapBuffer = new byte[checked((int)required + 1)];

            fixed (byte* retry = heapBuffer)
            {
                Check(reader(retry, (nuint)heapBuffer.Length, &required), lastError);
                return Encoding.UTF8.GetString(retry, checked((int)required));
            }
        }
    }

    /// <summary>
    /// Reads the last error of a library for the calling thread.
    /// </summary>
    /// <param name="lastError">The export that gives it.</param>
    /// <returns>The message, or an empty string when there is none to read.</returns>
    public static string LastError(TextReader lastError)
    {
        Span<byte> buffer = stackalloc byte[1024];

        fixed (byte* data = buffer)
        {
            nuint required;
            NativeResult result = lastError(data, (nuint)buffer.Length, &required);

            return result == NativeResult.Ok ? Encoding.UTF8.GetString(data, checked((int)required)) : string.Empty;
        }
    }
}

/// <summary>
/// A view of UTF-8 text for a flat export: the layout of <c>StellarStringView</c>. The text must stay pinned while
/// the call runs.
/// </summary>
/// <param name="data">The first byte.</param>
/// <param name="size">The number of bytes.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly unsafe struct NativeStringView(byte* data, int size)
{
    private readonly byte* _data = data;
    private readonly nuint _size = (nuint)size;
}
