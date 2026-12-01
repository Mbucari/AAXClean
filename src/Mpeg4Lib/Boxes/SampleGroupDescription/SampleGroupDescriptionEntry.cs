using System.IO;

namespace Mpeg4Lib.Boxes.SampleGroupDescription;

public abstract class SampleGroupDescriptionEntry
{
	public abstract long RenderSize { get; }
	public string GroupingType { get; }
	public abstract void Save(Stream file);
	protected SampleGroupDescriptionEntry(string groupingType)
		=> GroupingType = groupingType;

	public static SampleGroupDescriptionEntry? TryCreate(string groupingType, Stream file)
	{
		return groupingType switch
		{
			"roll" => new RollRecoveryEntry(file),
			"prol" => new PreRollEntry(file),
			"rap " => new RandomAccessPointEntry(file),
			"tele" => new TemporalLevelEntry(file),
			_ => null
		};
	}

	public virtual string DebuggerDisplay => $"[{GroupingType}] - " + GroupingType switch
	{
		"roll" => "Roll Recovery Entry",
		"prol" => "Pre Roll Entry",
		"rap " => "Random Access Point Entry",
		"tele" => "Temporal Level Entry",
		_ => $"[{GroupingType}] (Unknown Entry)"
	};
}
