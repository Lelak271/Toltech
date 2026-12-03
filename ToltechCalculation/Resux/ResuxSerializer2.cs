using System.IO;
using Toltech.App.Models;
using Toltech.App.Services;
using Toltech.Solver.Contracts;
using Toltech.App.ToltechCalculation.Resux.Services;
using Toltech.App.ToltechCalculation.Resux.DTO;

namespace Toltech.App.ToltechCalculation.Resux
{
    public class ResuxSerializer2
    {
        private readonly ResuxFileStore _store = new();
        private readonly ResultFileBuilder _builder = new(new NameResolver());

        /// <summary>Session partagée avec l'UI (ex. StackChainControl.Initialize).</summary>
        public ResultsSession Session { get; }

        public ResuxSerializer2()
        {
            Session = new ResultsSession(_store);
        }

        /// <summary>
        /// Construit le fichier de résultats, le sauvegarde sur disque
        /// et alimente la session. Retourne le chemin du fichier.
        /// </summary>
        public async Task<string> WriteResultsToFileV3Async(
            ComputeResult allResults, List<Requirements> reqCompute)
        {
            string name = Path.GetFileNameWithoutExtension(ModelManager.ModelActif);
            string path = Path.Combine(ModelManager.TemporaryToltechPath,
                                       $"ResultsUI_{name}_{DateTime.Now:yyyyMMdd_HHmmss}.resux");

            var dto = await _builder.BuildAsync(allResults, reqCompute);
            await _store.SaveAsync(dto, path);

            // L'UI lit le modèle en mémoire, sans relire le fichier
            Session.Set(ResuxMapper.ToModel(dto), path);
            return path;
        }

        /// <summary>Charge un fichier .resux existant dans la session.</summary>
        public bool LoadFile(string path) => Session.Load(path);
    }
}