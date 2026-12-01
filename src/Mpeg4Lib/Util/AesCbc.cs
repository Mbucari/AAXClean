using System;
using System.Security.Cryptography;
using System.Threading;

namespace Mpeg4Lib.Util;

public class AesCbc : IDecryptor
{
	public const int AES_BLOCK_SIZE = 16;
	private readonly Aes Aes;
	public readonly byte[]? IV;

	public AesCbc(byte[] key, byte[]? iv = null)
	{
		ArgumentNullException.ThrowIfNull(key, nameof(key));
		if (key.Length != AES_BLOCK_SIZE)
			throw new ArgumentException($"{nameof(key)} must be exactly {AES_BLOCK_SIZE} bytes long.");
		if (iv != null && iv.Length != AES_BLOCK_SIZE)
			throw new ArgumentException($"{nameof(iv)} must be exactly {AES_BLOCK_SIZE} bytes long.");

		Aes = Aes.Create();
		Aes.Padding = PaddingMode.None;
		Aes.Mode = CipherMode.CBC;
		Aes.Key = key;
		IV = iv;
	}

	public void Decrypt(byte[]? iv, ReadOnlySpan<byte> source, Span<byte> destination)
	{
		iv ??= IV ?? throw new ArgumentNullException(nameof(iv), "IV must be provided either in the constructor or in the Decrypt method.");
		if (iv.Length != AES_BLOCK_SIZE)
			throw new ArgumentException($"{nameof(iv)} must be exactly {AES_BLOCK_SIZE} bytes long.");

		var toDecrypt = source.Length & 0x7ffffff0;
		if (destination.Length < toDecrypt)
			throw new ArgumentOutOfRangeException(nameof(destination), $"Destination array is not long enough.");
		if (source.Length > toDecrypt)
			source = source.Slice(0, toDecrypt);

		Aes.DecryptCbc(source, iv, destination, PaddingMode.None);
	}

	public void Dispose()
	{
		Dispose(true);
		GC.SuppressFinalize(this);
	}

	private int isDisposed;
	private void Dispose(bool disposing)
	{
		if (disposing & Interlocked.CompareExchange(ref isDisposed, 0, 1) == 0)
		{
			Aes.Dispose();
		}
	}
}
