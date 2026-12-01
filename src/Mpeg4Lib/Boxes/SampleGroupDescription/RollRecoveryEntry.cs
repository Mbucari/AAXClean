using Mpeg4Lib.Util;
using System.IO;

namespace Mpeg4Lib.Boxes.SampleGroupDescription;

/// <summary>
/// ISO/IEC 14496-12 § 10.1
/// </summary>
internal class RollRecoveryEntry(Stream file) : SampleGroupDescriptionEntry("roll")
{
	public override long RenderSize => sizeof(short);
	public short RollDistance { get; set; } = file.ReadInt16BE();

	public override void Save(Stream file)
	{
		file.WriteInt16BE(RollDistance);
	}
}
