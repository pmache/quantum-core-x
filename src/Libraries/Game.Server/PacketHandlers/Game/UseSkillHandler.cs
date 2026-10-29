using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QuantumCore.API;
using QuantumCore.API.Packets;
using QuantumCore.API.PluginTypes;
using QuantumCore.Game.Extensions;
using QuantumCore.Game.Skills;

namespace QuantumCore.Game.PacketHandlers.Game;

public class UseSkillHandler : IGamePacketHandler<PlayerUseSkill>
{
    private readonly ILogger<UseSkillHandler> _logger;
    private readonly SkillCooldownTracker _cooldowns;
    private readonly CombatOptions _options;

    public UseSkillHandler(ILogger<UseSkillHandler> logger, SkillCooldownTracker cooldowns,
        IOptions<GameOptions> options)
    {
        _logger = logger;
        _cooldowns = cooldowns;
        _options = options.Value.Combat;
    }

    public Task ExecuteAsync(GamePacketContext<PlayerUseSkill> ctx, CancellationToken token = default)
    {
        var player = ctx.Connection.Player;
        if (player is null)
        {
            ctx.Connection.Close();
            return Task.CompletedTask;
        }

        var skillId = ctx.Packet.SkillId;
        _options.SkillCooldownMs.TryGetValue(skillId, out var skillCooldownMs);
        var result = _cooldowns.TryUse(player.Vid, skillId, ctx.Connection.Server.Clock.Elapsed,
            TimeSpan.FromMilliseconds(_options.GlobalCooldownMs), TimeSpan.FromMilliseconds(skillCooldownMs));

        switch (result)
        {
            case SkillUseResult.Accepted:
                // The skill effect itself is not implemented yet.
                _logger.LogDebug("Skill {SkillId} on target {TargetVid} accepted", skillId, ctx.Packet.TargetVid);
                player.SendChatInfo($"Skill {skillId} accepted");
                break;
            case SkillUseResult.GlobalCooldown:
                player.SendChatInfo($"Skill {skillId} rejected: global cooldown");
                break;
            case SkillUseResult.SkillCooldown:
                player.SendChatInfo($"Skill {skillId} rejected: skill cooldown");
                break;
        }

        return Task.CompletedTask;
    }
}
