using Mpeg4Lib.Boxes.SampleGroupDescription;
using Mpeg4Lib.Util;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Mpeg4Lib.Boxes;

/// <summary>
/// Sample Group Description Box ISO/IEC 14496-12 § 8.9.3
/// </summary>
internal class SgpdBox : FullBox
{
	public override long RenderSize => base.RenderSize + GetContentsSize();
	public string GroupingType { get; }
	public uint DefaultLength { get; set; }
	public uint DefaultSampleDescriptionIndex { get; }
	public List<SampleGroupDescriptionEntry> Entries { get; }
	public byte[]? Version0Blob { get; }
	public SgpdBox(Stream file, BoxHeader header, IBox? parent) : base(file, header, parent)
	{
		GroupingType = file.ReadType();
		if (Version == 1)
		{
			DefaultLength = file.ReadUInt32BE();
		}
		else if (Version >= 2)
		{
			DefaultSampleDescriptionIndex = file.ReadUInt32BE();
		}
		var entryCount = file.ReadInt32BE();
		Entries = new List<SampleGroupDescriptionEntry>(entryCount);
		if (Version == 1)
		{
			for (int i = 0; i < entryCount; i++)
			{
				var length = DefaultLength == 0 ? file.ReadUInt32BE() : DefaultLength;
				var entry = SampleGroupDescriptionEntry.TryCreate(GroupingType, file)
					?? new UnknownSampleGroupDescriptionEntry(GroupingType, file, checked((int)length));
				Debug.Assert(entry.RenderSize == length, $"Entry size {entry.RenderSize} does not match expected length {length}.");
				Entries.Add(entry);
			}
		}
		else
		{
			//Version 0 is deprecated and Version 2 doesn't have a size parameter. Just parse as
			//unknown boxes since we may not know how large an unknown entry type should be.
			long endPos = header.FilePosition + header.TotalBoxSize;
			int remaining = checked((int)(endPos - file.Position));
			var entrySize = (remaining - 1) / entryCount + 1;
			for (; remaining > 0; remaining -= entrySize)
			{
				Entries.Add(new UnknownSampleGroupDescriptionEntry(GroupingType, file, int.Min(entrySize, remaining)));
			}
		}
	}

	private long GetContentsSize()
	{
		long baseSize = 2 * sizeof(uint); //GroupingType + entryCount
		if (Version == 1)
		{
			baseSize += sizeof(uint); //DefaultLength
			if (DefaultLength == 0)
			{
				baseSize += Entries.Count * sizeof(uint); //lengths for each entry
			}
		}
		else if (Version >= 2)
		{
			baseSize += sizeof(uint); //DefaultSampleDescriptionIndex
		}
		baseSize += Entries.Sum(e => e.RenderSize);
		return baseSize;
	}
	protected override void Render(Stream file)
	{
		base.Render(file);
		file.WriteType(GroupingType);
		if (Version == 1)
		{
			file.WriteUInt32BE(DefaultLength);
		}
		file.WriteInt32BE(Entries.Count);

		foreach (var entry in Entries)
		{
			if (Version == 1 && DefaultLength == 0)
			{
				file.WriteUInt32BE((uint)entry.RenderSize);
			}
			entry.Save(file);
		}
	}
}
