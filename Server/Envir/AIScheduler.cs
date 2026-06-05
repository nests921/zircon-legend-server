using System.Collections.Generic;
using Library;
using Zircon.Server.Models;

namespace Server.Envir
{
    public sealed class AIScheduler
    {
        private int _tickCount;
        private static readonly Dictionary<AIFrequency, int> _intervals = new()
        {
            { AIFrequency.High, 1 },
            { AIFrequency.Medium, 3 },
            { AIFrequency.Low, 10 },
            { AIFrequency.Idle, 30 },
        };

        public bool ShouldProcess(MonsterObject monster)
        {
            AIFrequency freq = monster.MonsterInfo?.AIFrequency ?? AIFrequency.High;
            if (freq == AIFrequency.Idle && (monster.NearByPlayers == null || monster.NearByPlayers.Count == 0))
                return false;
            return _tickCount % _intervals[freq] == 0;
        }

        public void Tick() { _tickCount++; }
    }
}
