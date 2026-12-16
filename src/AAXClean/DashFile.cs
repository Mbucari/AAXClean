using AAXClean.Chunks;
using AAXClean.FrameFilters;
using AAXClean.FrameFilters.Audio;
using Mpeg4Lib.Boxes;
using Mpeg4Lib.Util;
using System;
using System.Buffers;
using System.IO;
using System.Linq;

namespace AAXClean;

public class DashFile : Mp4File
{
	public MoofBox FirstMoof { get; }
	public MdatBox FirstMdat => Mdat;
	public SidxBox? Sidx => TopLevelBoxes.OfType<SidxBox>().SingleOrDefault();
	private ulong FragmentDuration => Moov.GetChildOrThrow<MvexBox>().GetChildOrThrow<MehdBox>().FragmentDuration;
	public override TimeSpan Duration => TimeSpan.FromSeconds((double)FragmentDuration / TimeScale);

	private new MdatBox Mdat => base.Mdat;
	public TencBox? Tenc { get; }
	public byte[]? Key { get; private set; }
	public SchmBox.SchemeType ProtectionScheme { get; }

	protected override uint CalculateBitrate()
	{
		if (Sidx is null)
		{
			//No sidx box, so the only way to get the total audio data size is to
			//sum the sizes of all mdat boxes, which is not currently implemented.
			return 0u;
		}
		else
		{
			var totalSize = Sidx.Segments.Sum(s => (long)s.ReferenceSize) * 8;
			var totalDuration = Sidx.Segments.Sum(s => (long)s.SubsegmentDuration);
			var bitRate = totalSize * Sidx.Timescale / totalDuration;
			return (uint)bitRate;
		}
	}

	public DashFile(string fileName, FileAccess access = FileAccess.Read, FileShare share = FileShare.Read)
		: this(File.Open(fileName, FileMode.Open, access, share)) { }
	public DashFile(Stream file) : this(file, file.Length) { }
	public DashFile(Stream file, long fileLength) : base(file, fileLength)
	{
		if (FileType != FileType.Dash)
			throw new ArgumentException($"This instance of {nameof(Mp4File)} is not a Dash file.");

		FirstMoof = TopLevelBoxes.OfType<MoofBox>().Single();

		var audioSampleEntry = Moov.AudioTrack.Mdia.Minf.Stbl.Stsd.AudioSampleEntry
			?? throw new InvalidDataException($"The audio track doesn't contain an {nameof(AudioSampleEntry)}");

		if (audioSampleEntry.GetChild<SinfBox>() is { } sinf)
		{
			ProtectionScheme = sinf.SchemeType?.Type ??
				throw new InvalidDataException($"The audio track's {nameof(SinfBox)} does not contain a {nameof(SchmBox)}.");

			if (ProtectionScheme is not (SchmBox.SchemeType.Cenc or SchmBox.SchemeType.Cbcs))
				throw new NotSupportedException($"Only {nameof(SchmBox.SchemeType.Cenc)} and {nameof(SchmBox.SchemeType.Cbcs)} dash files are currently supported.");
			Tenc = sinf.SchemeInformation?.TrackEncryption;
			audioSampleEntry.Children.Remove(sinf);
			audioSampleEntry.Header.ChangeAtomName(sinf.OriginalFormat.DataFormat);
		}

		foreach (var pssh in Moov.GetChildren<PsshBox>().ToArray())
			Moov.Children.Remove(pssh);

		foreach (var udta in Moov.GetChildren<UdtaBox>().Where(u => u.GetChild<MetaBox>() is null).ToArray())
			Moov.Children.Remove(udta);

		if (AudioSampleEntry.Dec3 is not null || AudioSampleEntry.Dac4 is not null)
		{
			Ftyp = FtypBox.Create("mp42", 0);
			Ftyp.CompatibleBrands.Add("dby1");
			Ftyp.CompatibleBrands.Add("iso8");
			Ftyp.CompatibleBrands.Add("isom");
			Ftyp.CompatibleBrands.Add("mp41");
			Ftyp.CompatibleBrands.Add("M4A ");
			Ftyp.CompatibleBrands.Add("M4B ");
		}
		else
		{
			Ftyp = FtypBox.Create("isom", 0x200);
			Ftyp.CompatibleBrands.Add("iso2");
			Ftyp.CompatibleBrands.Add("mp41");
			Ftyp.CompatibleBrands.Add("M4A ");
			Ftyp.CompatibleBrands.Add("M4B ");
		}
	}

	public void SetDecryptionKey(string? keyId, string decryptionKey)
	{
		byte[]? keyIdBts = string.IsNullOrWhiteSpace(keyId) ? null
			: keyId.Length == AesCtr.AES_BLOCK_SIZE * 2 ? Convert.FromHexString(keyId)
			: throw new ArgumentException($"{nameof(keyId)} must be {AesCtr.AES_BLOCK_SIZE} bytes long.");

		byte[] decryptionKeyBts
			= !string.IsNullOrWhiteSpace(decryptionKey) && decryptionKey.Length == AesCtr.AES_BLOCK_SIZE * 2 ? Convert.FromHexString(decryptionKey)
			: throw new ArgumentException($"{nameof(decryptionKey)} must be {AesCtr.AES_BLOCK_SIZE} bytes long.");

		SetDecryptionKey(keyIdBts, decryptionKeyBts);
	}

	protected override IChunkReader CreateChunkReader(TimeSpan startTime, TimeSpan endTime)
		=> new DashChunkReader(this, startTime, endTime);

	public override FrameTransformBase<FrameEntry, FrameEntry> GetAudioFrameFilter()
	{
		if (Key is null)
			return Tenc is null ? new AacValidateFilter(AudioTrackIsUsac)
				: throw new InvalidOperationException($"This instance of {nameof(DashFile)} does not have a decryption key set.");
		else if (Tenc is null)
			throw new InvalidOperationException($"This instance of {nameof(DashFile)} has a decryption key set, but does not contain a {nameof(TencBox)}.");
		else
		{
			IDecryptor decryptor = ProtectionScheme switch
			{
				SchmBox.SchemeType.Cenc => new AesCtr(Key),
				SchmBox.SchemeType.Cbcs => new AesCbc(Key, Tenc.DefaultConstantIv ?? throw new InvalidOperationException($"{nameof(Tenc.DefaultConstantIv)} must be used with {nameof(SchmBox.SchemeType.Cbcs)}")),
				_ => throw new NotSupportedException($"Only {nameof(SchmBox.SchemeType.Cenc)} and {nameof(SchmBox.SchemeType.Cbcs)} dash files are currently supported."),
			};

			return new AacValidateFilter(AudioTrackIsUsac, decryptor);
		}
	}

	public void SetDecryptionKey(byte[]? keyId, byte[] decryptionKey)
	{
		if (Tenc is null)
			throw new InvalidOperationException($"This instance of {nameof(DashFile)} does not contain a {nameof(TencBox)}.");
		if (decryptionKey is null || decryptionKey.Length != AesCtr.AES_BLOCK_SIZE)
			throw new ArgumentException($"{nameof(decryptionKey)} must be {AesCtr.AES_BLOCK_SIZE} bytes long.");
		if (keyId is not null)
		{
			if (keyId.Length != AesCtr.AES_BLOCK_SIZE)
				throw new ArgumentException($"{nameof(keyId)} must be {AesCtr.AES_BLOCK_SIZE} bytes long.");
			if (new Guid(keyId, bigEndian: true) != Tenc.DefaultKID)
				throw new InvalidOperationException($"Supplied keyId does not match dash default keyId: {Convert.ToHexString(Tenc.DefaultKID.ToByteArray(bigEndian: true))}");
		}

		Key = decryptionKey;
	}
}
