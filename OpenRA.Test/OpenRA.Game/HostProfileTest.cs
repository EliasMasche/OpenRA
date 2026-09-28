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
using NUnit.Framework;
using OpenRA.Hosting;

namespace OpenRA.Test
{
	/// <summary>
	/// Game.Host is process-wide, so every fixture in this assembly runs under the Tooling profile,
	/// which is what OpenRA.Utility runs.
	/// </summary>
	[SetUpFixture]
	sealed class TestHostSetup
	{
		[OneTimeSetUp]
		public void CreateHost()
		{
			Game.InitializeHost(HostProfile.Tooling);
		}
	}

	[TestFixture]
	sealed class HostProfileTest
	{
		[Test]
		public void AvailableProfilesAreValid()
		{
			foreach (var profile in HostProfile.Available)
				Assert.DoesNotThrow(profile.Validate, profile.Name);
		}

		[Test]
		public void FromNameRoundTripsAvailableProfiles()
		{
			foreach (var profile in HostProfile.Available)
			{
				Assert.That(HostProfile.FromName(profile.Name), Is.EqualTo(profile));
				Assert.That(HostProfile.FromName(profile.Name.ToUpperInvariant()), Is.EqualTo(profile));
			}
		}

		[Test]
		public void FromNameRejectsUnknownNames()
		{
			var e = Assert.Throws<ArgumentException>(() => HostProfile.FromName("Headless"));
			Assert.That(e.Message, Does.Contain("Interactive"));
		}

		[Test]
		public void ValidateRejectsClientWithoutWindow()
		{
			var profile = HostProfile.Interactive with { Presentation = PresentationPortion.None };
			Assert.Throws<HostPortionException>(profile.Validate);
		}

		[Test]
		public void ValidateRejectsClientWithSteppedClock()
		{
			var profile = HostProfile.Interactive with { Clock = ClockPortion.Stepped };
			Assert.Throws<HostPortionException>(profile.Validate);
		}

		[Test]
		public void WithCompositionKeepsOtherPortions()
		{
			var relay = HostProfile.Relay;
			Assert.That(relay.Runner, Is.EqualTo(RunnerPortion.Relay));
			Assert.That(relay.Clock, Is.EqualTo(ClockPortion.Realtime));
			Assert.That(relay with { Name = "Tooling", Clock = ClockPortion.Stepped, Runner = RunnerPortion.Tooling }, Is.EqualTo(HostProfile.Tooling));
		}

		[Test]
		public void ToolingHasNoDisplayAndSteppedTime()
		{
			var host = GameHost.Create(HostProfile.Tooling);
			Assert.That(host.Presentation, Is.InstanceOf<NoDisplayPresentation>());
			var clock = (SteppedClock)host.Clock;
			clock.Advance(40);
			clock.Advance(40);
			Assert.That(clock.Milliseconds, Is.EqualTo(80));
			Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-1));
		}

		[Test]
		public void HostCanOnlyBeCreatedOnce()
		{
			Assert.Throws<InvalidOperationException>(() => Game.InitializeHost(HostProfile.Relay));
			Assert.That(Game.Host.Profile, Is.EqualTo(HostProfile.Tooling));
		}

		[Test]
		public void RendererThrowsWithoutDisplay()
		{
			var e = Assert.Throws<HostPortionException>(() => _ = Game.Renderer);
			Assert.That(e.Profile, Is.EqualTo(HostProfile.Tooling));
		}

		[Test]
		public void RunTimeReadsTheHostClock()
		{
			Assert.That(Game.RunTime, Is.GreaterThanOrEqualTo(0));
			Assert.That(Game.Host.Clock, Is.InstanceOf<SteppedClock>());
		}
	}
}
