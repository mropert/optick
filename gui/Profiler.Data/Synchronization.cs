using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Profiler.Data
{
	// Wait reasons are decoded per platform: see SyncReason.cs

	public enum CallStackReason : uint
	{
		SysCall = 1 << 0,
		AutoSample = 1 << 1,
	}

	public struct SyncEvent : IComparable<SyncEvent>
	{
		public Tick Timestamp;
		public UInt64 OldThreadID;
		public UInt64 NewThreadID;
		public byte CPUID;
		// Wire value: its meaning depends on the capture's platform, decode with SyncReasonDecoder
		public byte RawReason;
		public SyncEvent(BinaryReader reader)
		{
			Timestamp = new Tick() { Start = Durable.ReadTime(reader) };
			OldThreadID = reader.ReadUInt64();
			NewThreadID = reader.ReadUInt64();
			CPUID = reader.ReadByte();
			RawReason = reader.ReadByte();
		}
		public int CompareTo(SyncEvent other)
		{
			return Timestamp.Start.CompareTo(other.Timestamp.Start);
		}
	}

	public class SyncInterval : Durable
	{
		public SyncReason Reason { get; set; }
		public UInt64 NewThreadId { get; set; }
		public byte Core { get; set; }
	}

	public class WaitInterval : Durable
	{
		public SyncReason Reason { get; set; }
		public byte core;

		public ThreadDescription newThreadDesc;
		public UInt64 newThreadId;

		public string ReasonText
		{
			get
			{
				if (!Reason.IsActive)
				{
					return Reason.ToString() + String.Format("\nNew thread \"{0}\", 0x{1:X}", (newThreadDesc == null) ? "Unknown" : newThreadDesc.FullName, newThreadId);
				}

				return "Active\nCPU core : " + core.ToString();
			}
		}

		public WaitInterval() { }
	}

	public class NodeWaitInterval : Durable
	{
		public int Count { get; set; }
		public Durable NodeInterval { get; set; }
		public SyncReason Reason { get; set; }
		public double Percent
		{
			get
			{
				long nodeTime = (NodeInterval.Finish - NodeInterval.Start);
				long waitTime = (this.Finish - this.Start);
				double percent = ((double)waitTime / (double)nodeTime) * 100.0;
				return percent;
			}
		}

		public string Desc
		{
			get
			{
				return Percent.ToString("F3") + "%, " + DurationF3 + " ms, " + Count;
			}
		}


		public NodeWaitInterval() { }
	}

	public class NodeWaitIntervalList : List<NodeWaitInterval> { }

	public class SynchronizationMap : IResponseHolder
	{
		public override DataResponse Response { get; set; }
		public FrameGroup Group { get; set; }
		public Dictionary<UInt64, Synchronization> SyncMap { get; set; }
		public List<SyncEvent> Events { get; set; }
		public SyncPlatform Platform { get; set; }
		public uint Version { get; set; }

		public void Load(List<SyncEvent> events)
		{
			Events = events;

			SyncMap = new Dictionary<UInt64, Synchronization>();

			// A capture has a single platform, so every raw value decodes the same way: decode each one once
			SyncReason?[] decoded = new SyncReason?[256];

			for (int i = 0; i < events.Count; ++i)
			{
				SyncEvent scEvent = events[i];

				if (scEvent.OldThreadID != 0)
				{
					Synchronization oldSync = null;
					if (!SyncMap.TryGetValue(scEvent.OldThreadID, out oldSync))
					{
						oldSync = new Synchronization();
						SyncMap.Add(scEvent.OldThreadID, oldSync);
					}

					if (oldSync.Count > 0)
					{
						SyncInterval interval = oldSync[oldSync.Count - 1];
						SyncReason? reason = decoded[scEvent.RawReason];
						if (!reason.HasValue)
						{
							reason = SyncReasonDecoder.Decode(Platform, scEvent.RawReason, Version);
							decoded[scEvent.RawReason] = reason;
						}
						interval.Reason = reason.Value;
						interval.Finish = scEvent.Timestamp.Start;
						interval.NewThreadId = scEvent.NewThreadID;
					}
				}

				if (scEvent.NewThreadID != 0)
				{
					Synchronization newSync = null;
					if (!SyncMap.TryGetValue(scEvent.NewThreadID, out newSync))
					{
						newSync = new Synchronization();
						SyncMap.Add(scEvent.NewThreadID, newSync);
					}

					SyncInterval data = new SyncInterval()
					{
						Start = scEvent.Timestamp.Start,
						Finish = long.MaxValue,
						Core = scEvent.CPUID,
					};

					while (newSync.Count > 0)
					{
						SyncInterval previous = newSync[newSync.Count - 1];
						if (previous.Finish <= data.Start)
							break;

						newSync.RemoveAt(newSync.Count - 1);
					}

					newSync.Add(data);
				}
			}

#if DEBUG
			foreach (Synchronization sync in SyncMap.Values)
			{
				for (int i = 0; i < sync.Count - 1; ++i)
				{
					Debug.Assert(sync[i].IsValid, "Invalid data!");
					Debug.Assert(sync[i].Finish <= sync[i + 1].Start, "Not sorted!");
				}
			}
#endif

		}

		public SynchronizationMap(List<SyncEvent> events, SyncPlatform platform = SyncPlatform.Windows)
		{
			Platform = platform;
			Version = NetworkProtocol.NETWORK_PROTOCOL_VERSION;
			Load(events);
		}

		public SynchronizationMap(DataResponse response, FrameGroup group)
		{
			Response = response;
			Group = group;
			// The summary pack is sent before the board, so it is already attached to the group here
			Platform = SyncReasonDecoder.PlatformFromSummary(group != null ? group.Summary : null);
			Version = response.Version;

			int count = response.Reader.ReadInt32();
			List<SyncEvent> events = new List<SyncEvent>(count);
			for (int i = 0; i < count; ++i)
				events.Add(new SyncEvent(response.Reader));

			Load(events);
		}
	}


	public class Synchronization : List<SyncInterval>
	{
		public bool IsWait { get; set; }
	}


	public class FiberSyncInterval : Durable
	{
		public UInt64 threadId { get; set; }

		public static FiberSyncInterval Read(DataResponse response)
		{
			FiberSyncInterval interval = new FiberSyncInterval();
			interval.ReadDurable(response.Reader);

			interval.threadId = response.Reader.ReadUInt64();

			return interval;
		}
	}


	public class FiberSynchronization : IResponseHolder
	{
		public override DataResponse Response { get; set; }
		public int FiberIndex { get; set; }
		public FrameGroup Group { get; set; }

		public List<FiberSyncInterval> Intervals { get; set; }

		public FiberSynchronization(DataResponse response, FrameGroup group)
		{
			Group = group;
			Response = response;
			FiberIndex = response.Reader.ReadInt32();

			int count = response.Reader.ReadInt32();
			Intervals = new List<FiberSyncInterval>(count);

			for (int i = 0; i < count; ++i)
			{
				Intervals.Add(FiberSyncInterval.Read(response));
			}
		}
	}
}
