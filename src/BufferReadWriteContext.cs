using WebGpuSharp.FFI;
using WebGpuSharp.Marshalling;


namespace WebGpuSharp;

public readonly unsafe ref struct BufferReadWriteContext
{
    private readonly ReadOnlySpan<Buffer> _buffersUsedInContext;

    internal BufferReadWriteContext(ReadOnlySpan<Buffer> buffersUsedInContext)
    {
        _buffersUsedInContext = buffersUsedInContext;
    }

    public readonly bool HasBuffer(Buffer buffer)
    {
        foreach (var item in _buffersUsedInContext)
        {
            if (item == buffer)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns a read-only span over the mapped range.
    /// It must not be written; writing to this range causes undefined behavior.
    /// The span is empty if the range could not be retrieved, see MappedRangeBehavior for error conditions and guarantees.
    /// This function is safe to call inside spontaneous callbacks (see CallbackReentrancy).
    /// </summary>
    /// <param name="buffer">The buffer to get const mapped range from.</param>
    /// <param name="offset">Offset in bytes, not elements, relative to the beginning of the buffer.</param>
    /// <param name="size">
    /// Number of <typeparamref name="T"/> elements, not bytes, to get.
    /// If this is <see cref="WebGPU_FFI.WHOLE_MAP_SIZE"/>, the range extends from <paramref name="offset"/>
    /// to the end of the buffer, and trailing bytes that do not fill a whole element are left out.
    /// </param>
    public readonly ReadOnlySpan<T> GetConstMappedRange<T>(Buffer buffer, nuint offset, nuint size)
        where T : unmanaged
    {
        foreach (Buffer item in _buffersUsedInContext)
        {
            if (item == buffer)
            {
                bool wholeSize = size == WebGPU_FFI.WHOLE_MAP_SIZE;
                void* ptr = WebGPUMarshal.GetHandle(buffer).GetConstMappedRange(offset, wholeSize ? size : size * (nuint)sizeof(T));
                nuint length = wholeSize ? ((nuint)buffer.GetSize() - offset) / (nuint)sizeof(T) : size;
                if (ptr == null)
                {
                    return [];
                }

                return new ReadOnlySpan<T>(ptr, (int)length);
            }
        }

        throw new WebGPUNotInReadWriteContextException("Buffer is not in read/write context");
    }


    /// <param name="buffer">The buffer to get const mapped range from.</param>
    /// <inheritdoc cref="GetConstMappedRange{T}(Buffer, nuint, nuint)"/>
    public readonly ReadOnlySpan<T> GetConstMappedRange<T>(Buffer buffer)
        where T : unmanaged
    {
        ulong bufferSize = buffer.GetSize();

        foreach (Buffer item in _buffersUsedInContext)
        {
            if (item == buffer)
            {
                void* ptr = WebGPUMarshal.GetHandle(buffer).GetConstMappedRange(0, (nuint)bufferSize);
                if (ptr == null)
                {
                    return [];
                }

                return new ReadOnlySpan<T>(ptr, (int)bufferSize / sizeof(T));
            }
        }

        throw new WebGPUNotInReadWriteContextException("Buffer is not in read/write context");
    }

    /// <summary>
    /// Gets a span over the given mapped range of the buffer.
    /// The span is empty if the range could not be retrieved, for example because it is not mapped.
    /// </summary>
    /// <param name="buffer">The buffer to get mapped range from.</param>
    /// <param name="offset">Offset in bytes, not elements, relative to the beginning of the buffer.</param>
    /// <param name="size">
    /// Number of <typeparamref name="T"/> elements, not bytes, to get.
    /// If this is <see cref="WebGPU_FFI.WHOLE_MAP_SIZE"/>, the range extends from <paramref name="offset"/>
    /// to the end of the buffer, and trailing bytes that do not fill a whole element are left out.
    /// </param>
    public readonly Span<T> GetMappedRange<T>(Buffer buffer, nuint offset, nuint size)
        where T : unmanaged
    {
        foreach (var item in _buffersUsedInContext)
        {
            if (item == buffer)
            {
                bool wholeSize = size == WebGPU_FFI.WHOLE_MAP_SIZE;
                void* ptr = WebGPUMarshal.GetHandle(buffer).GetMappedRange(offset, wholeSize ? size : size * (nuint)sizeof(T));
                nuint length = wholeSize ? ((nuint)buffer.GetSize() - offset) / (nuint)sizeof(T) : size;
                if (ptr == null)
                {
                    return [];
                }

                return new Span<T>(ptr, (int)length);
            }
        }

        throw new WebGPUNotInReadWriteContextException("Buffer is not in read/write context");
    }

    /// <param name="buffer">The buffer to get mapped range from.</param>
    /// <inheritdoc cref="GetMappedRange{T}(Buffer, nuint, nuint)"/>
    public readonly Span<T> GetMappedRange<T>(Buffer buffer)
        where T : unmanaged
    {
        ulong bufferSize = buffer.GetSize();
        foreach (var item in _buffersUsedInContext)
        {
            if (item == buffer)
            {
                void* ptr = WebGPUMarshal.GetHandle(buffer).GetMappedRange(0, (nuint)bufferSize);
                if (ptr == null)
                {
                    return [];
                }

                return new Span<T>(ptr, (int)bufferSize / sizeof(T));
            }
        }

        throw new WebGPUNotInReadWriteContextException("Buffer is not in read/write context");
    }
}