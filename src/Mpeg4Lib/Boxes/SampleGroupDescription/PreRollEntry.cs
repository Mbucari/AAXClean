using Mpeg4Lib.Util;
using System.IO;

namespace Mpeg4Lib.Boxes.SampleGroupDescription;

/// <summary>
/// ISO/IEC 14496-12 § 10.1
/// </summary>
internal class PreRollEntry : SampleGroupDescriptionEntry
{
	public override long RenderSize => sizeof(short);
	public short RollDistance { get; set; }
	public PreRollEntry(Stream file) : base("prol")
	{
		RollDistance = file.ReadInt16BE();
	}

	public override void Save(Stream file)
	{
		file.WriteInt16BE(RollDistance);
	}
}
