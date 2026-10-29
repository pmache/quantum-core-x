namespace QuantumCore.Game.Skills;

public enum SkillUseResult
{
    Accepted,
    GlobalCooldown,
    SkillCooldown
}

/// <summary>
/// Tracks the global cooldown (GCD) and the per skill cooldowns of players.
/// A rejected attempt does not start any cooldown.
/// </summary>
public sealed class SkillCooldownTracker
{
    private sealed class State
    {
        public TimeSpan GlobalReadyAt;
        public readonly Dictionary<int, TimeSpan> SkillReadyAt = new();
    }

    // ponytail: entries are never removed, add a Remove(playerId) call on disconnect if sessions get long-lived
    private readonly Dictionary<uint, State> _states = new();

    public SkillUseResult TryUse(uint playerId, int skillId, TimeSpan now, TimeSpan globalCooldown,
        TimeSpan skillCooldown)
    {
        lock (_states)
        {
            if (!_states.TryGetValue(playerId, out var state))
            {
                state = new State();
                _states[playerId] = state;
            }

            if (now < state.GlobalReadyAt)
            {
                return SkillUseResult.GlobalCooldown;
            }

            if (state.SkillReadyAt.TryGetValue(skillId, out var readyAt) && now < readyAt)
            {
                return SkillUseResult.SkillCooldown;
            }

            state.GlobalReadyAt = now + globalCooldown;
            if (skillCooldown > TimeSpan.Zero)
            {
                state.SkillReadyAt[skillId] = now + skillCooldown;
            }

            return SkillUseResult.Accepted;
        }
    }
}
