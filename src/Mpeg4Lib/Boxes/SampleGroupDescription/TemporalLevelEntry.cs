using System.IO;

namespace Mpeg4Lib.Boxes.SampleGroupDescription;

/// <summary>
/// ISO/IEC 14496-12 § 10.5
/// </summary>
internal class TemporalLevelEntry : SampleGroupDescriptionEntry
{
	public override long RenderSize => sizeof(byte);
	public bool LevelIndependentlyDecodable { get; set; }
	public TemporalLevelEntry(Stream file) : base("tele")
	{
		var value = file.ReadByte();
		LevelIndependentlyDecodable = (value & 0x80) != 0;
	}

	public override void Save(Stream file)
	{
		var value = LevelIndependentlyDecodable ? 0x80 : 0;
		file.WriteByte((byte)value);
	}
}