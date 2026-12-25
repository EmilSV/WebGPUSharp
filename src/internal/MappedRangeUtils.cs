using WebGpuSharp.FFI;

namespace WebGpuSharp.Internal;

internal static unsafe class MappedRangeUtils
{
    /// <param name="offset">Offset in bytes.</param>
    /// <param name="size">Number of <typeparamref name="T"/> elements, or <see cref="WebGPU_FFI.WHOLE_MAP_SIZE"/>.</param>
    public static ReadOnlySpan<T> GetConstMappedRange<T>(BufferHandle handle, nuint offset, nuint size)
        where T : unmanaged
    {
        void* ptr = handle.GetConstMappedRange(offset, GetSizeInBytes<T>(size));
        return ptr == null ? [] : new ReadOnlySpan<T>(ptr, GetLength<T>(handle, offset, size));
    }

    /// <inheritdoc cref="GetConstMappedRange{T}(BufferHandle, nuint, nuint)"/>
    public static Span<T> GetMappedRange<T>(BufferHandle handle, nuint offset, nuint size)
        where T : unmanaged
    {
        void* ptr = handle.GetMappedRange(offset, GetSizeInBytes<T>(size));
        return ptr == null ? [] : new Span<T>(ptr, GetLength<T>(handle, offset, size));
    }

    // WHOLE_MAP_SIZE is a sentinel, so it has to reach the native call unscaled.
    private static nuint GetSizeInBytes<T>(nuint size) where T : unmanaged =>
        size == WebGPU_FFI.WHOLE_MAP_SIZE ? size : size * (nuint)sizeof(T);

    // Only call this after the native call succeeded, as that guarantees offset is within the buffer.
    private static int GetLength<T>(BufferHandle handle, nuint offset, nuint size) where T : unmanaged =>
        size == WebGPU_FFI.WHOLE_MAP_SIZE
            ? checked((int)((handle.GetSize() - offset) / (ulong)sizeof(T)))
            : (int)size;
}
