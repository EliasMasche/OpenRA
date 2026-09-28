#region Copyright & License Information
/*
 * Copyright (c) The OpenRA Developers and Contributors
 * This file is part of OpenRA, which is free software. It is made
 * available to you under the terms of the GNU General Public License
 * as published by the Free Software Foundation, either version 3 of
 * the License, or (at your option) any later version. For more
 * information, see COPYING.
 */
#endregion

#nullable enable

using OpenRA.FileFormats;
using OpenRA.Network;

namespace OpenRA.Hosting
{
	public enum ReplaySyncOutcome
	{
		/// <summary>Every recorded frame was replayed and every recorded sync hash matched.</summary>
		Passed,

		/// <summary>A recorded sync hash differs from this build's simulation.</summary>
		Desync,

		/// <summary>The simulation stopped before the recording's last frame.</summary>
		Incomplete,

		/// <summary>The file carries no readable metadata, so it cannot be replayed.</summary>
		Unreadable,

		/// <summary>The recorded map is not installed.</summary>
		MapMissing,
	}

	public readonly record struct ReplaySyncResult(string Replay, ReplaySyncOutcome Outcome, int NetFrame, int RecordedFrames);

	/// <summary>
	/// Replays a recording without a display. Every sync hash the recording carries is compared with the
	/// hash of the world this build simulates, so any change to the simulation shows up as a desync.
	/// </summary>
	public static class ReplaySyncChecker
	{
		/// <summary>
		/// The number of consecutive frames without a world tick after which the recording counts as
		/// exhausted.
		/// A replay never waits for input, because every order is already on disk, so a stall means the
		/// recording ended.
		/// </summary>
		const int StallLimit = 1000;

		public static ReplaySyncResult Check(string replayFile)
		{
			var host = Game.Host;
			if (host.Profile.HasDisplay || host.Clock is not SteppedClock clock)
				throw new HostPortionException(host.Profile, "a replay sync check needs no display and a stepped clock.");

			var metadata = ReplayMetadata.Read(replayFile);
			if (metadata == null)
				return new ReplaySyncResult(replayFile, ReplaySyncOutcome.Unreadable, 0, 0);

			// The StartGame order falls back to the shellmap when the map is missing, which is not a
			// sync check.
			if (Game.ModData.MapCache[metadata.GameInfo.MapUid].Status != MapStatus.Available)
				return new ReplaySyncResult(replayFile, ReplaySyncOutcome.MapMissing, 0, 0);

			Game.JoinReplay(replayFile);
			var orderManager = Game.OrderManager;

			// FinalGameTick stays 0 when a game is quit instead of won, so the recording's last frame is the
			// end.
			var recordedFrames = ((ReplayConnection)orderManager.Connection).TickCount;

			var stalled = 0;
			while (!orderManager.IsOutOfSync && stalled < StallLimit)
			{
				Game.PerformDelayedActions();

				// Processes the lobby orders first, and with them the StartGame order that builds the world.
				orderManager.TickImmediate();

				var world = orderManager.World;
				if (world != null && orderManager.TryTick())
				{
					world.Tick();
					stalled = 0;
				}
				else
					stalled++;

				clock.Advance(orderManager.SuggestedTimestep);
			}

			var outcome = orderManager.IsOutOfSync ? ReplaySyncOutcome.Desync
				: orderManager.NetFrameNumber >= recordedFrames ? ReplaySyncOutcome.Passed
				: ReplaySyncOutcome.Incomplete;

			return new ReplaySyncResult(replayFile, outcome, orderManager.NetFrameNumber, recordedFrames);
		}
	}
}
