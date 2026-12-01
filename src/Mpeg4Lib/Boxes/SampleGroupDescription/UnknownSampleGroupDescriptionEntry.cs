using Mpeg4Lib.Util;
using System.IO;

namespace Mpeg4Lib.Boxes.SampleGroupDescription;

internal class UnknownSampleGroupDescriptionEntry(string groupingType, Stream file, int size)
	: SampleGroupDescriptionEntry(groupingType)
{
	public override long RenderSize => Data.Length;
	public byte[] Data { get; } = file.ReadBlock(size);

	public override void Save(Stream file)
	{
		file.Write(Data);
	}
}
