using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Zircon.Server.Models;

namespace Server.Envir
{
    public sealed class DirtyVisionTracker
    {
        private readonly Dictionary<PlayerObject, uint> _lastHash = new();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasChanged(PlayerObject player, List<MapObject> visible)
        {
            uint hash = 0;
            for (int i = 0; i < visible.Count; i++)
                hash = ((hash << 5) + hash) ^ visible[i].ObjectID;

            if (_lastHash.TryGetValue(player, out uint old) && old == hash)
                return false;

            _lastHash[player] = hash;
            return true;
        }
    }
}
