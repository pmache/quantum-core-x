using AwesomeAssertions;
using QuantumCore.Game.Skills;

namespace Game.Tests;

public class SkillCooldownTrackerTests
{
    private static readonly TimeSpan Gcd = TimeSpan.FromMilliseconds(1500);
    private static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);

    [Fact]
    public void SecondSkillInsideGcdIsRejected()
    {
        var tracker = new SkillCooldownTracker();
        tracker.TryUse(1, 10, Ms(0), Gcd, TimeSpan.Zero).Should().Be(SkillUseResult.Accepted);
        tracker.TryUse(1, 11, Ms(1000), Gcd, TimeSpan.Zero).Should().Be(SkillUseResult.GlobalCooldown);
    }

    [Fact]
    public void SkillAfterGcdIsAccepted()
    {
        var tracker = new SkillCooldownTracker();
        tracker.TryUse(1, 10, Ms(0), Gcd, TimeSpan.Zero);
        tracker.TryUse(1, 11, Ms(1500), Gcd, TimeSpan.Zero).Should().Be(SkillUseResult.Accepted);
    }

    [Fact]
    public void RejectedAttemptDoesNotExtendGcd()
    {
        var tracker = new SkillCooldownTracker();
        tracker.TryUse(1, 10, Ms(0), Gcd, TimeSpan.Zero);
        tracker.TryUse(1, 11, Ms(1400), Gcd, TimeSpan.Zero).Should().Be(SkillUseResult.GlobalCooldown);
        tracker.TryUse(1, 11, Ms(1500), Gcd, TimeSpan.Zero).Should().Be(SkillUseResult.Accepted);
    }

    [Fact]
    public void SameSkillStaysOnItsOwnCooldownAfterGcd()
    {
        var tracker = new SkillCooldownTracker();
        var cooldown = Ms(5000);
        tracker.TryUse(1, 10, Ms(0), Gcd, cooldown);
        tracker.TryUse(1, 10, Ms(2000), Gcd, cooldown).Should().Be(SkillUseResult.SkillCooldown);
        tracker.TryUse(1, 11, Ms(2000), Gcd, TimeSpan.Zero).Should().Be(SkillUseResult.Accepted);
        tracker.TryUse(1, 10, Ms(5000), Gcd, cooldown).Should().Be(SkillUseResult.Accepted);
    }

    [Fact]
    public void PlayersHaveSeparateCooldowns()
    {
        var tracker = new SkillCooldownTracker();
        tracker.TryUse(1, 10, Ms(0), Gcd, TimeSpan.Zero);
        tracker.TryUse(2, 10, Ms(100), Gcd, TimeSpan.Zero).Should().Be(SkillUseResult.Accepted);
    }

    [Fact]
    public void ZeroGcdDisablesIt()
    {
        var tracker = new SkillCooldownTracker();
        tracker.TryUse(1, 10, Ms(0), TimeSpan.Zero, TimeSpan.Zero);
        tracker.TryUse(1, 11, Ms(0), TimeSpan.Zero, TimeSpan.Zero).Should().Be(SkillUseResult.Accepted);
    }
}
