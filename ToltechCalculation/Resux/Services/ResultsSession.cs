using Toltech.App.ToltechCalculation.Resux.Models; 

namespace Toltech.App.ToltechCalculation.Resux.Services
{
    public sealed class ResultsSession
    {
        private readonly ResuxFileStore _store;
        public ResultsSession(ResuxFileStore store) => _store = store;

        public ResultSet? Current { get; private set; }
        public string? CurrentPath { get; private set; }

        // --- Alimentation ------------------------------------------------------
        public void Set(ResultSet set, string? path = null)
        {
            Current = set;
            CurrentPath = path;
        }

        public bool Load(string path)
        {
            var dto = _store.Load(path);
            if (dto is null) return false;
            Set(ResuxMapper.ToModel(dto), path);
            return true;
        }

        // --- Requêtes pour l'UI ------------------------------------------------
        // (ex-ExtractReqHeaders)
        public IReadOnlyList<(int IdReq, string Name)> GetReqHeaders()
            => Current?.Requirements.Select(r => (r.IdReq, r.NameReq)).ToList()
               ?? new List<(int, string)>();

        // (ex-GetAllReqIdsFromFile)
        public bool HasReq(int idReq)
            => Current?.Requirements.Any(r => r.IdReq == idReq) ?? false;

        public HashSet<int> GetAllReqIds()
            => Current?.Requirements.Select(r => r.IdReq).ToHashSet() ?? new();

        // (ex-ExtractMetadataFromFile)
        public ResultFileMetadata? GetMetadata() => Current?.Metadata;

        // (ex-ReadValueFromFile)
        public double? GetValue(int idReq, ReqValue key)
        {
            var r = Find(idReq);
            return r is null ? null : key switch
            {
                ReqValue.CoordU => r.CoordU,
                ReqValue.CoordV => r.CoordV,
                ReqValue.CoordW => r.CoordW,
                ReqValue.TargetWC => r.TargetWC,
                ReqValue.TargetSTAT => r.TargetSTAT,
                _ => null,
            };
        }
      
        /// <summary>
        /// Détail des calculs d'une exigence.
        /// Possibilité de modifier la direction de l'exigence, sinon prise de la valeur par défaut. 
        /// </summary>
        /// <param name="idReq"></param>
        /// <param name="u"></param>
        /// <param name="v"></param>
        /// <param name="w"></param>
        /// <returns></returns>
        public ResultsForReq? GetDetail(int idReq, double u = 0, double v = 0, double w = 0)
        {
            var r = Find(idReq);
            return r is null ? null : InfluenceCalculator.ForDirection(r, u, v, w);
        }

        private ResultsForReq? Find(int idReq)
            => Current?.Requirements.FirstOrDefault(r => r.IdReq == idReq);
    }
}
