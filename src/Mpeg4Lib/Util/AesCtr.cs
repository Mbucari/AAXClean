using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Security.Cryptography;
using System.Threading;

namespace Mpeg4Lib.Util;

//https://github.com/FFmpeg/FFmpeg/blob/master/libavutil/aes_ctr.c
public class AesCtr : IDecryptor
{
	public const int AES_BLOCK_SIZE = 16;
	private readonly ICryptoTransform Encryptor;
	private readonly System.Security.Cryptography.Aes Aes;
	private readonly byte[] encrypted_counter = GC.AllocateArray<byte>(AES_BLOCK_SIZE, pinned: false);

	private static readonly Action<byte[], ReadOnlySpan<byte>, Span<byte>> Xor16_function;

	static AesCtr()
	{
		Xor16_function = Sse2.IsSupported ? Xor16_SSE2 : Xor16_Managed;
	}

	public AesCtr(byte[] key)
	{
		ArgumentNullException.ThrowIfNull(key, nameof(key));
		if (key.Length != AES_BLOCK_SIZE)
			throw new ArgumentException($"{nameof(key)} must be exactly {AES_BLOCK_SIZE} bytes long.");

		Aes = System.Security.Cryptography.Aes.Create();
		Aes.Padding = PaddingMode.None;
		Aes.Mode = CipherMode.ECB;
		Encryptor = Aes.CreateEncryptor(key, null);
	}

	private static void Xor16_SSE2(byte[] encryptedCounter, ReadOnlySpan<byte> source, Span<byte> destination)
	{
		Sse2.Xor(Vector128.Create(encryptedCounter), Vector128.Create(source)).CopyTo(destination);
	}

	private static void Xor16_Managed(byte[] encryptedCounter, ReadOnlySpan<byte> source, Span<byte> destination)
	{
		var ec = MemoryMarshal.Cast<byte, uint>(encryptedCounter);
		var src = MemoryMarshal.Cast<byte, uint>(source);
		var dst = MemoryMarshal.Cast<byte, uint>(destination);
		for (int i = 0; i < 4; i++)
			dst[i] = ec[i] ^ src[i];
	}

	public void Decrypt([NotNull] byte[]? iv, ReadOnlySpan<byte> source, Span<byte> destination)
	{
		ArgumentNullException.ThrowIfNull(iv, nameof(iv));
		ArgumentOutOfRangeException.ThrowIfNotEqual(iv.Length, AES_BLOCK_SIZE, nameof(iv));

		if (destination.Length < source.Length)
			throw new ArithmeticException($"Destination array is not long enough. (Parameter '{nameof(destination)}')");

		int count = source.Length;

		for (; count >= AES_BLOCK_SIZE; count -= AES_BLOCK_SIZE)
		{
			Encryptor.TransformBlock(iv, 0, AES_BLOCK_SIZE, encrypted_counter, 0);
			IncrementBE(iv);

			Xor16_function(encrypted_counter, source, destination);

			source = source.Slice(AES_BLOCK_SIZE);
			destination = destination.Slice(AES_BLOCK_SIZE);
		}

		if (count > 0)
		{
			Encryptor.TransformBlock(iv, 0, AES_BLOCK_SIZE, encrypted_counter, 0);

			for (int i = 0; i < count; i++)
				destination[i] = (byte)(encrypted_counter[i] ^ source[i]);
		}
	}

	private static void IncrementBE(byte[] data)
	{
		int i = data.Length - 1;
		do
		{
			data[i]++;
		} while (data[i] == 0 && i-- > 0);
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
			Encryptor.Dispose();
			Aes.Dispose();
		}
	}
}
