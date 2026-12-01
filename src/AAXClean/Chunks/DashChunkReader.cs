using AAXClean.FrameFilters;
using Mpeg4Lib.Boxes;
using Mpeg4Lib.Chunks;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AAXClean.Chunks;

internal class DashChunkReader : ChunkReader
{
	private DashFile Dash { get; }

	public DashChunkReader(DashFile dash, TimeSpan startTime, TimeSpan endTime)
		: base(dash.InputStream, startTime, endTime)
	{
		Dash = dash;
	}

	protected override FrameEntry CreateFrameEntry(ChunkEntry chunk, int frameInChunk, uint frameDelta, long startSample, Memory<byte> frameData)
	{
		var entry = base.CreateFrameEntry(chunk, frameInChunk, frameDelta, startSample, frameData);
		entry.ExtraData
			= chunk.ExtraData is not object[] frameExtras ? chunk.ExtraData
			: frameInChunk < frameExtras.Length ? frameExtras[frameInChunk]
			: throw new InvalidDataException($"There are only {frameExtras.Length} frame extras in the chunk, but caller requested frame extra at index {frameInChunk}.");

		return entry;
	}

	public override void AddTrack(TrakBox track, FrameFilterBase<FrameEntry> filter)
	{
		if (TrackEntries.Count > 0)
			throw new InvalidOperationException($"The {nameof(DashChunkReader)} currently only supports a single track.");
		base.AddTrack(track, filter);
	}

	protected override IEnumerable<ChunkEntry> EnumerateChunks()
	{
		//Currently support only a single DASH track
		var singleTrack = TrackEntries.Values.Single();

		long minimumSample = (long)(StartTime.TotalSeconds * singleTrack.Timescale);
		long maximumSample = (long)(EndTime.TotalSeconds * singleTrack.Timescale);

		return new DashChunkEntries(InputStream, singleTrack.TrackId, Dash.Sidx, Dash.FirstMoof, Dash.FirstMdat, minimumSample, maximumSample);
	}
}
