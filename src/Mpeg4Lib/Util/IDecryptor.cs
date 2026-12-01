using System;

namespace Mpeg4Lib.Util;

public interface IDecryptor : IDisposable
{
	void Decrypt(byte[]? iv, ReadOnlySpan<byte> source, Span<byte> destination);
}
