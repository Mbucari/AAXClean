using Mpeg4Lib.Util;
using System;
using System.IO;
using System.Linq;

namespace Mpeg4Lib.Boxes;

public class SencBox : FullBox
{
	public override long RenderSize => base.RenderSize + 4 + (IVs?.Sum(iv => iv.Length) ?? 0);
	public bool UseSubSampleEncryption => (Flags & 2) == 2;
	public int SampleCount { get; }
	public byte[][]? IVs { get; }

	public SencBox(Stream file, BoxHeader header, IBox? parent) : base(file, header, parent)
	{
		SampleCount = file.ReadInt32BE();

		if (UseSubSampleEncryption)
			throw new NotSupportedException(nameof(UseSubSampleEncryption));

		//This is a hack. By ISO/IEC 23001-7 § 7.2, senc should know Per_Sample_IV_Size.
		//Since Mpeg4Lib doesn't maintain a full-file context when decoding, this reader
		//can't know the value of Per_Sample_IV_Size. Also does not support 
		var ivSize = (int)((header.TotalBoxSize - 16) / SampleCount);
		if (ivSize <= 0)
			return;

		IVs = new byte[SampleCount][];
		for (int i = 0; i < SampleCount; i++)
		{
			IVs[i] = file.ReadBlock(ivSize);
		}
	}

	protected override void Render(Stream file)
	{
		base.Render(file);
		file.WriteInt32BE(SampleCount);
		if (IVs is not null)
		{
			foreach (var iv in IVs)
				file.Write(iv);
		}
	}
}
