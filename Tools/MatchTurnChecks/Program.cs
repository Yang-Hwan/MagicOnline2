using System;
using Assets.Scripts.Often;
using Result = Assets.Scripts.Often.MultiplayerTurnClock.Result;

int checks = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    checks++;
}

foreach (int shooter in new[] { 0, 1 })
{
    var a = new MultiplayerTurnClock();
    var b = new MultiplayerTurnClock();
    var window = new MatchReturnWindow();
    var peer = new MatchReturnWindow();
    a.Begin(shooter, 30000);
    a.Open(1, shooter, 1000);
    b.Open(1, shooter, 1000); // Early opening, before the local presentation finishes.
    b.Begin(shooter, 30000);
    Check(a.ElapsedMs(6000) == 5000 && b.ElapsedMs(6000) == 5000, "Five seconds elapsed");
    Check(window.SetAway(true, 6000) && window.Remaining(6000) == 10, "Return limit starts at ten");
    Check(window.SetAway(true, 9000) && window.Departures == 1 && window.Remaining(9000) == 7,
        "Duplicate pause cannot reset the return window");
    Check(window.Remaining(15999) == 1 && window.SetAway(false, 15999), "Last allowed millisecond");
    a.Open(1, shooter, 15999); b.Open(1, shooter, 15999);
    Check(a.RemainingSeconds(16000) == 15 && b.RemainingSeconds(16000) == 15, "No rollback on resume");
    Check(b.ElapsedMs(6000) == 15000, "Old sample cannot refund time");
    Check(window.SetAway(true, 17000) && window.SetAway(false, 22000), "Second return allowed");
    Check(a.RemainingSeconds(22000) == 9 && b.RemainingSeconds(22000) == 9, "Repeated pause costs real time");
    Check(!window.SetAway(true, 23000) && window.Remaining(23000) == 0, "Third pause ends this match");
    Check(peer.Departures == 0 && peer.SetAway(true, 25000), "Other player has a separate allowance");
    Check(peer.Remaining(35000) == 0 && !peer.SetAway(false, 35000), "Exactly ten seconds is too late");
    Check(!peer.CanConfirmTimeout(35000) && peer.CanConfirmTimeout(35500), "Bounded delivery allowance");
    var delayed = new MatchReturnWindow();
    delayed.SetAway(true, 0);
    Check(!delayed.CanConfirmTimeout(10200) && delayed.SetAway(false, 9999) &&
          !delayed.CanConfirmTimeout(10500), "On-time return delivered after the deadline");

    // Turn expires first. The waiting peer can request timeout while the shooter is suspended.
    var late = new MatchReturnWindow();
    late.SetAway(true, 29000);
    Check(!b.Request(30999, false) && b.Request(31000, false) && !b.Request(31001, false), "One timeout request");
    Check(!a.Request(31000, true), "A release at the deadline is not accepted");
    foreach (var clock in new[]{b, a})
    {
        Check(clock.Resolve(1, 1-shooter, false, 31000) == Result.Expired, "Same expiry on both peers");
        clock.Begin(1-shooter, 35000);
        clock.Open(2, 1-shooter, 31030);
        Check(clock.Resolve(1, shooter, false, 31020) == Result.Ignored, "No second handover");
        Check(clock.Resolve(1, shooter, true, 30990) == Result.Ignored, "Ignore stale stroke");
        Check(clock.RemainingSeconds(34030) == 32, "Equipment duration retained on the next turn");
    }
    Check(late.Remaining(34030) == 5 && late.SetAway(false, 34030), "Return clock survives a turn change");
}

var race = new MultiplayerTurnClock();
race.Begin(1, 30000); race.Open(1, 1, -700);
Check(race.Resolve(1, 0, true, 10) == Result.Ignored, "Only the shooter releases");
Check(race.Resolve(1, 0, false, 29299) == Result.Ignored, "Premature timeout ignored");
Check(race.Request(29299, true) && !race.Request(29299, true), "One release request");
Check(race.Resolve(1, 1, true, 29299) == Result.Released && race.ReleaseMs == 29999, "Use send time, not arrival");
Check(race.Resolve(1, 0, false, 29300) == Result.Ignored, "Accepted shot beats a later timeout");
race.Begin(1, 30000); race.Open(2, 1, 40000);
Check(race.Resolve(2, 1, true, 70000) == Result.Expired, "Late queued release cannot play");
var wrap = new MultiplayerTurnClock();
wrap.Begin(0, 30000); wrap.Open(1, 0, int.MaxValue-999);
Check(wrap.ElapsedMs(int.MinValue+500) == 1500, "Photon timestamp wraps");
Check(new MatchReturnWindow().Departures == 0, "New match resets the count");

// Reproduce the 0-second race with different frame rates and both delivery orders.
// The observer gets to the deadline while the shooter waits for the RPC echo.
foreach (int shooter in new[] { 0, 1 })
foreach (int offset in new[] { -1, 0, 1 })
foreach (bool expiryFirst in new[] { false, true })
{
    var peers = new[] { new MultiplayerTurnClock(), new MultiplayerTurnClock() };
    int observer = 1 - shooter;
    const int deadline = 31000;
    for (int seat = 0; seat < 2; seat++)
    {
        var clock = peers[seat];
        clock.Begin(shooter, seat == shooter ? 30000 : 35000);
        clock.Open(1, shooter, 1000, 30000);
        clock.Open(1, shooter, 1020, 35000);
        Check(clock.DurationMs == 30000, "First ordered open fixes the same deadline");
    }
    Check(peers[shooter].Request(deadline - 1, true), "Release requested just before 0");
    Check(peers[observer].Request(deadline, false), "Observer requests timeout");
    bool accepted = !expiryFirst && offset < 0;
    foreach (var clock in peers)
    {
        Check(clock.RemainingSeconds(deadline + 150) == 1, "No zero or timeout cue before shared decision");
        bool shotFirst = !expiryFirst;
        Result first = shotFirst ? clock.Resolve(1, shooter, true, deadline + offset)
                                 : clock.Resolve(1, observer, false, deadline);
        Result second = shotFirst ? clock.Resolve(1, observer, false, deadline)
                                  : clock.Resolve(1, shooter, true, deadline + offset);
        Check(first == (accepted ? Result.Released : Result.Expired) && second == Result.Ignored,
            "Only one decision, including when the RPC is stamped later than the input");
        Check(!clock.ReleasePending && clock.StartShot(1) == accepted && !clock.StartShot(1),
            "An expired turn fires zero times and a valid turn fires once");
        Check(clock.RemainingSeconds(deadline + 250) == (accepted ? 1 : 0), "Only expiry displays zero");
        if (accepted)
        {
            Check(!clock.FinishShot(1, shooter, true, out _) && clock.ShotInProgress,
                "Shooter's foul waits for observer replay");
            Check(!clock.FinishShot(1, shooter, false, out _), "Repeated finish cannot override foul");
            Check(clock.FinishShot(1, observer, false, out bool change) && change && !clock.ShotInProgress,
                "Same foul handover on both clients");
        }
        Check(!clock.FinishShot(1, observer, true, out _), "An old finish cannot advance twice");
        clock.Begin(observer, 30000);
        clock.Open(2, observer, 32000);
        Check(!clock.StartShot(1) && !clock.FinishShot(1, shooter, true, out _) &&
            clock.Resolve(1, shooter, true, deadline - 1) == Result.Ignored, "Stale actions blocked on B's turn");
        Check(clock.Request(32500, true) && clock.Resolve(2, observer, true, 32500) == Result.Released &&
            clock.StartShot(2), "B can shoot after either handover");
        Check(!clock.FinishShot(2, shooter, true, out _) &&
            clock.FinishShot(2, observer, false, out bool handover) && !handover, "Scoring player keeps the turn");
    }
}

var retry = new MultiplayerTurnClock();
retry.Begin(0, 30000);
retry.Open(1, 0, 0);
Check(retry.Request(30000, false) && retry.Resolve(1, 0, false, 29999) == Result.Ignored,
    "Clock correction can stamp an early timeout");
Check(!retry.Request(30999, false) && retry.Request(31000, false) &&
    retry.Resolve(1, 0, false, 31000) == Result.Expired, "Retry resolves a rejected timeout without stalling at zero");
Console.WriteLine($"PASS {checks} multiplayer clock and return checks");
