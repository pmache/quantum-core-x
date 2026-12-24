using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QuantumCore.API;
using QuantumCore.API.Packets;
using QuantumCore.API.PluginTypes;
using QuantumCore.Game.Extensions;
using QuantumCore.Game.Skills;
using QuantumCore.API.Game.Types.Entities;
using QuantumCore.API.Game.World;
using QuantumCore.Game.Extensions;
using QuantumCore.Game.World.Entities;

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
        _options.Skills.TryGetValue(skillId, out var definition);
        if (definition is not null && player is PlayerEntity owner &&
            (skillId - 1) / 4 != (int)owner.Player.PlayerClass.GetClass())
        {
            player.SendChatInfo("Ta umiejętność należy do innej klasy.");
            return Task.CompletedTask;
        }

        if (!_options.SkillCooldownMs.TryGetValue(skillId, out var skillCooldownMs))
        {
            skillCooldownMs = definition?.CooldownMs ?? 0;
        }

        var result = _cooldowns.TryUse(player.Vid, skillId, ctx.Connection.Server.Clock.Elapsed,
            TimeSpan.FromMilliseconds(_options.GlobalCooldownMs), TimeSpan.FromMilliseconds(skillCooldownMs));

        switch (result)
        {
            case SkillUseResult.Accepted:
                _logger.LogDebug("Skill {SkillId} on target {TargetVid} accepted", skillId, ctx.Packet.TargetVid);
                if (definition is null)
                {
                    player.SendChatInfo($"Skill {skillId} accepted (no effect)");
                    break;
                }

                if (definition.HealPercent > 0 && player is PlayerEntity healer)
                {
                    Heal(healer, definition.HealPercent);
                    break;
                }

                var hits = player is PlayerEntity caster ? ApplyDamage(caster, definition, ctx.Packet.TargetVid) : 0;
                player.SendChatInfo($"Umiejetnosc {skillId}: trafiono celow: {hits}");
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

    private static void Heal(PlayerEntity player, int percent)
    {
        var maxHp = player.GetPoint(EPoint.MAX_HP);
        player.Health = Math.Min((long)maxHp, player.Health + (long)maxHp * percent / 100);
        player.SendPoints();
        player.SendChatInfo($"Wyleczono {percent}% zdrowia.");
    }

    private static int ApplyDamage(PlayerEntity player, SkillDefinition skill, int targetVid)
    {
        var hits = 0;
        if (skill.Radius > 0)
        {
            foreach (var entity in player.NearbyEntities.ToArray())
            {
                if (entity.Type == EEntityType.MONSTER && !entity.Dead && Distance(player, entity) <= skill.Radius)
                {
                    player.SkillAttack(entity, skill.PowerPercent);
                    hits++;
                }
            }

            return hits;
        }

        var target = player.Map?.GetEntity((uint)targetVid);
        if (target is not null && target.Type == EEntityType.MONSTER && !target.Dead &&
            Distance(player, target) <= skill.Range)
        {
            player.SkillAttack(target, skill.PowerPercent);
            hits++;
        }

        return hits;
    }

    private static double Distance(PlayerEntity a, IEntity b)
    {
        double dx = a.PositionX - b.PositionX, dy = a.PositionY - b.PositionY;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
