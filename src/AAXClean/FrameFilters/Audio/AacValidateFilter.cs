using Mpeg4Lib.Util;
using System;

namespace AAXClean.FrameFilters.Audio;

internal class AacValidateFilter(bool audioIsUsac = false, IDecryptor? decryptor = null)
	: FrameTransformBase<FrameEntry, FrameEntry>
{
	protected override int InputBufferSize => 1000;

	public override FrameEntry PerformFiltering(FrameEntry input)
	{
		var frameData = input.FrameData.Span;
		if (decryptor is not null)
		{
			var iv = input.ExtraData as byte[];
			decryptor.Decrypt(iv, frameData, frameData);
		}

		if (!ValidateFrame(input.FrameData.Span))
			throw new Exception("Aac error!");

		//For USAC (xHE-AAC), ISO/IEC 23003-3 § H.1 requires stss to reference only
		//Immediate Play-out Frames (IPFs), not plain Independency Frames (IFs) that lack
		//AudioPreRoll(). Per § 7.18.2, an IPF with AudioPreRoll() starts with bits 110
		//(usacIndependencyFlag=1, usacExtElementPresent=1, usacExtElementUseDefaultLength=0).
		if (audioIsUsac)
			input.IsSyncSample = !frameData.IsEmpty && (frameData[0] & 0xE0) == 0xC0;

		return input;
	}

	private static bool ValidateFrame(ReadOnlySpan<byte> frame) => (AV_RB16(frame) & 0xfff0) != 0xfff0;

	//Defined at
	//http://man.hubwiz.com/docset/FFmpeg.docset/Contents/Resources/Documents/api/intreadwrite_8h_source.html
	private static ushort AV_RB16(ReadOnlySpan<byte> frame)
	{
		return (ushort)(frame[0] << 8 | frame[1]);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && !Disposed)
			decryptor?.Dispose();
		base.Dispose(disposing);
	}
}
