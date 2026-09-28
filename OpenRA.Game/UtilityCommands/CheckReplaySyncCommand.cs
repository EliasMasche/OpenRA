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

using System;
using System.Linq;
using OpenRA.Hosting;

namespace OpenRA.UtilityCommands
{
	sealed class CheckReplaySyncCommand : IUtilityCommand
	{
		string IUtilityCommand.Name => "--check-replay-sync";

		bool IUtilityCommand.ValidateArguments(string[] args)
		{
			return args.Length >= 2;
		}

		[Desc("REPLAYFILE [REPLAYFILE...]",
			"Replay each recording without a display and compare every sync hash with this build's simulation. Exits 1 on any desync.")]
		void IUtilityCommand.Run(Utility utility, string[] args)
		{
			// The replay's StartGame order builds the world through the static Game state.
			var modData = Game.ModData = utility.ModData;
			modData.InitializeLoaders(modData.DefaultFileSystem);
			modData.MapCache.LoadPreviewImages = false;
			modData.MapCache.LoadMaps(modData);

			var failed = 0;
			foreach (var replay in args.Skip(1))
			{
				var result = ReplaySyncChecker.Check(replay);
				Console.WriteLine($"{result.Outcome,-11} frame {result.NetFrame}/{result.RecordedFrames}  {replay}");
				if (result.Outcome != ReplaySyncOutcome.Passed)
					failed++;
			}

			Console.WriteLine($"{args.Length - 1 - failed} passed, {failed} failed.");
			if (failed > 0)
				Environment.ExitCode = 1;
		}
	}
}
