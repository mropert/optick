using System;

namespace Profiler.Data
{
	// Wait reasons travel over the wire as a single byte, with every platform sharing one number space:
	//   Windows / XBox  : raw KWAIT_REASON, no offset
	//   Linux / Android : 38 + process_state index (see PROCESS_STATE_REASON_START in optick_core.linux.h; 40 in protocol 23)
	//   FreeBSD (PS4)   : 46 + SWT_* switch type (see SyncWireLayout)
	//   MacOS           : always 0
	// Newer Windows versions define wait reasons past 36, which collide with the Linux range.
	// To decode them without changing the protocol, the viewer uses the "Platform" entry of the capture summary.

	public enum SyncPlatform : byte
	{
		Unknown,
		Windows,
		Linux,
		FreeBSD,
		MacOS,
	}

	// What the viewer needs to know about a wait, independently of the platform.
	public enum SyncCategory : byte
	{
		Unknown,
		Active,		// Not a wait: the thread was running (viewer-side only, never on the wire)
		UserWait,	// The thread blocked on purpose (lock, event, sleep, ...)
		KernelWait,	// Blocked inside the kernel (paging, kernel resources, ...)
		Preempted,	// Taken off the CPU while it still wanted to run
	}

	// KWAIT_REASON
	public enum WinWaitReason : byte
	{
		Executive = 0,
		FreePage,
		PageIn,
		PoolAllocation,
		DelayExecution,
		Suspended,
		UserRequest,
		WrExecutive,
		WrFreePage,
		WrPageIn,
		WrPoolAllocation,
		WrDelayExecution,
		WrSuspended,
		WrUserRequest,
		WrEventPair,
		WrQueue,
		WrLpcReceive,
		WrLpcReply,
		WrVirtualMemory,
		WrPageOut,
		WrRendezvous,
		WrKeyedEvent,
		WrTerminated,
		WrProcessInSwap,
		WrCpuRateControl,
		WrCalloutStack,
		WrKernel,
		WrResource,
		WrPushLock,
		WrMutex,
		WrQuantumEnd,
		WrDispatchInt,
		WrPreempted,
		WrYieldExecution,
		WrFastMutex,
		WrGuardedMutex,
		WrRundown,
		WrAlertByThreadId,
		WrDeferredPreempt,
		WrPhysicalFault,
	}

	// ft::process_state in optick_core.linux.h (parsed from the ftrace prev_state letter)
	public enum LinuxThreadState : byte
	{
		Unknown = 0,
		UninterruptibleSleep,	// D
		Running,				// R
		InterruptibleSleep,		// S
		Stopped,				// T
		Dead,					// X
		Zombie,					// Z
	}

	// SWT_* in FreeBSD's sys/proc.h
	public enum FreeBsdSwitchType : byte
	{
		None = 0,
		Preempt,
		OwePreempt,
		Turnstile,
		SleepQ,
		SleepQTimeout,
		Relinquish,
		NeedResched,
		Idle,
		IWait,
		Suspend,
		RemotePreempt,
		RemoteWakeIdle,
	}

	// Platform-agnostic view of a wait reason: the platform-specific values above only exist inside the decoder
	public struct SyncReason
	{
		public string Name { get; }
		public SyncCategory Category { get; }

		public SyncReason(string name, SyncCategory category)
		{
			Name = name;
			Category = category;
		}

		public static readonly SyncReason Active = new SyncReason("Active", SyncCategory.Active);
		public static readonly SyncReason None = new SyncReason("Unknown", SyncCategory.Unknown);

		public bool IsActive { get { return Category == SyncCategory.Active; } }

		// Waits the thread asked for, as opposed to preemptions and kernel-internal waits
		public bool IsUserInitiated { get { return Category == SyncCategory.UserWait || Category == SyncCategory.Unknown; } }

		// Used by the hover text; bind to Name in XAML so sorting compares strings
		public override string ToString() { return Name ?? "Unknown"; }
	}

	// Where each platform's range starts in the shared wire byte, for a given protocol version
	public struct SyncWireLayout
	{
		public byte LinuxBase;
		public byte FreeBsdBase;

		// Protocol 23 (2019-02-14) introduced Linux tracing with the Linux range at 40.
		// On 2019-04-02 it moved to 38 and the FreeBSD range was added at 46, without a protocol bump:
		// protocol 24 captures made with development builds before that date still use 40.
		// Every tagged release (1.1.2.0 and later) uses 38/46, so 24 and later are read as 38/46.
		public static SyncWireLayout ForVersion(uint version)
		{
			if (version <= NetworkProtocol.NETWORK_PROTOCOL_VERSION_23)
				return new SyncWireLayout { LinuxBase = 40, FreeBsdBase = byte.MaxValue };

			return new SyncWireLayout { LinuxBase = 38, FreeBsdBase = 46 };
		}
	}

	public static class SyncReasonDecoder
	{
		// Matched on prefixes: besides Optick's own names (Windows, XBox, Linux, Android, MacOS, PS4),
		// integrations such as the Unreal Engine plugin attach their own "Platform" entry with names
		// like "WindowsNoEditor", "XboxOne", "LinuxNoEditor" or "Mac".
		static readonly string[][] PlatformPrefixes =
		{
			new[] { "windows", "xbox", "durango", "scarlett" },	// SyncPlatform.Windows
			new[] { "linux", "android" },						// SyncPlatform.Linux
			new[] { "ps4", "freebsd", "orbis" },				// SyncPlatform.FreeBSD
			new[] { "mac", "osx" },								// SyncPlatform.MacOS
		};
		static readonly SyncPlatform[] PrefixPlatforms = { SyncPlatform.Windows, SyncPlatform.Linux, SyncPlatform.FreeBSD, SyncPlatform.MacOS };

		public static SyncPlatform PlatformFromName(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
				return SyncPlatform.Unknown;

			string lower = name.Trim().ToLowerInvariant();
			for (int i = 0; i < PlatformPrefixes.Length; ++i)
				foreach (string prefix in PlatformPrefixes[i])
					if (lower.StartsWith(prefix, StringComparison.Ordinal))
						return PrefixPlatforms[i];

			return SyncPlatform.Unknown;
		}

		// A capture can carry several "Platform" entries (Optick's own and an integration's): use the first one we recognize
		public static SyncPlatform PlatformFromSummary(SummaryPack summary)
		{
			if (summary != null && summary.SummaryTable != null)
				foreach (SummaryPack.Item item in summary.SummaryTable)
					if (item.Name == "Platform")
					{
						SyncPlatform platform = PlatformFromName(item.Value);
						if (platform != SyncPlatform.Unknown)
							return platform;
					}

			return SyncPlatform.Unknown;
		}

		// version: the protocol version of the response the value came from
		public static SyncReason Decode(SyncPlatform platform, byte raw, uint version)
		{
			SyncWireLayout layout = SyncWireLayout.ForVersion(version);
			switch (platform)
			{
				case SyncPlatform.Windows:
					return DecodeWindows(raw);
				case SyncPlatform.Linux:
					return DecodeLinux(raw, layout);
				case SyncPlatform.FreeBSD:
					return DecodeFreeBsd(raw, layout);
				case SyncPlatform.MacOS:
					return new SyncReason(raw == 0 ? "Unknown" : Unnamed(raw), SyncCategory.Unknown);
				default:
					return DecodeLegacy(raw, layout);
			}
		}

		// Captures without a recognized platform: decode from the ranges, as the viewer always did.
		// The DLL only attaches "Platform" to the summary since 2019-03-30, so this covers older captures
		// and integrations whose platform name we don't recognize.
		static SyncReason DecodeLegacy(byte raw, SyncWireLayout layout)
		{
			if (raw < layout.LinuxBase)
				return DecodeWindows(raw);	// 37 can only come from Windows: WrAlertByThreadId
			if (raw < layout.FreeBsdBase)
				return DecodeLinux(raw, layout);
			return DecodeFreeBsd(raw, layout);
		}

		static SyncReason DecodeWindows(byte raw)
		{
			if (!Enum.IsDefined(typeof(WinWaitReason), raw))
				return new SyncReason(Unnamed(raw), SyncCategory.Unknown);

			WinWaitReason reason = (WinWaitReason)raw;
			SyncCategory category = SyncCategory.Unknown;

            switch (reason)
            {
                case WinWaitReason.WrQuantumEnd:
                case WinWaitReason.WrDispatchInt:
                case WinWaitReason.WrPreempted:
                case WinWaitReason.WrYieldExecution:
                case WinWaitReason.WrDeferredPreempt:
                    category = SyncCategory.Preempted; break;

                // SRW locks, condition variables, WaitOnAddress
                case WinWaitReason.WrAlertByThreadId:
                    category = SyncCategory.UserWait; break;

                default:
                    category = reason <= WinWaitReason.UserRequest ? SyncCategory.UserWait : SyncCategory.KernelWait;
					break;
            }

            return new SyncReason(reason.ToString(), category);
		}

		static SyncReason DecodeLinux(byte raw, SyncWireLayout layout)
		{
			if (raw < layout.LinuxBase || !Enum.IsDefined(typeof(LinuxThreadState), (byte)(raw - layout.LinuxBase)))
				return new SyncReason(Unnamed(raw), SyncCategory.Unknown);

			byte value = (byte)(raw - layout.LinuxBase);
			LinuxThreadState state = (LinuxThreadState)value;
			SyncCategory category;
			switch (state)
			{
				case LinuxThreadState.InterruptibleSleep:	category = SyncCategory.UserWait; break;
				case LinuxThreadState.UninterruptibleSleep:	category = SyncCategory.KernelWait; break;
				case LinuxThreadState.Running:				category = SyncCategory.Preempted; break;
				default:									category = SyncCategory.Unknown; break;
			}
			return new SyncReason(state.ToString(), category);
		}

		static SyncReason DecodeFreeBsd(byte raw, SyncWireLayout layout)
		{
			if (raw < layout.FreeBsdBase || !Enum.IsDefined(typeof(FreeBsdSwitchType), (byte)(raw - layout.FreeBsdBase)))
				return new SyncReason(Unnamed(raw), SyncCategory.Unknown);

			byte value = (byte)(raw - layout.FreeBsdBase);
			FreeBsdSwitchType type = (FreeBsdSwitchType)value;
			SyncCategory category;
			switch (type)
			{
				case FreeBsdSwitchType.Preempt:
				case FreeBsdSwitchType.OwePreempt:
				case FreeBsdSwitchType.NeedResched:
				case FreeBsdSwitchType.RemotePreempt:
					category = SyncCategory.Preempted; break;
				case FreeBsdSwitchType.Turnstile:
				case FreeBsdSwitchType.SleepQ:
				case FreeBsdSwitchType.SleepQTimeout:
				case FreeBsdSwitchType.Relinquish:
					category = SyncCategory.UserWait; break;
				case FreeBsdSwitchType.IWait:
				case FreeBsdSwitchType.Suspend:
					category = SyncCategory.KernelWait; break;
				default:
					category = SyncCategory.Unknown; break;
			}
			return new SyncReason(type.ToString(), category);
		}

		static string Unnamed(byte raw)
		{
			return "Reason " + raw.ToString();
		}
	}
}
