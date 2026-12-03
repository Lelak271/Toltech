using System.Collections;
using System.Collections.Generic;
using Toltech.App.Models;

namespace Toltech.App.Utilities
{
    /// <summary>
    /// Trie des <see cref="Requirements"/> selon un ordre d'identifiants prédéfini
    /// (ex. ordre de l'arbre). Les éléments absents de la liste vont en fin de collection,
    /// triés par id pour un résultat déterministe.
    /// </summary>
    public sealed class RequirementIdOrderComparer : IComparer
    {
        private readonly Dictionary<int, int> _rank;

        /// <param name="orderedIds">Ids dans l'ordre voulu. Une source ordonnée (List, tableau) est attendue, pas un HashSet.</param>
        public RequirementIdOrderComparer(IEnumerable<int>? orderedIds)
        {
            _rank = new Dictionary<int, int>();
            if (orderedIds is null)
                return;

            var position = 0;
            foreach (var id in orderedIds)
                _rank.TryAdd(id, position++);   // TryAdd : en cas de doublon, la première position gagne
        }

        public int Compare(object? x, object? y)
        {
            if (x is not Requirements r1 || y is not Requirements r2)
                return 0;

            var rank1 = _rank.TryGetValue(r1.Id_req, out var a) ? a : int.MaxValue;
            var rank2 = _rank.TryGetValue(r2.Id_req, out var b) ? b : int.MaxValue;

            var byRank = rank1.CompareTo(rank2);
            return byRank != 0 ? byRank : r1.Id_req.CompareTo(r2.Id_req);   // départage stable
        }
    }
}