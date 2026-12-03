using CommunityToolkit.Mvvm.Messaging;

namespace Toltech.App.Services
{
    public class MetaModelSyncService : IDisposable
    {
        private readonly MetaModelDatabaseService _metaDb;
        private readonly DatabaseService _databaseService;
        private readonly IMessenger _messenger;

        public MetaModelSyncService(
            MetaModelDatabaseService metaDb,
            DatabaseService databaseService,
            IMessenger messenger)
        {
            _metaDb = metaDb;
            _databaseService = databaseService;
            _messenger = messenger;

            // Enregistrement des messages.
            _messenger.Register<MetaModelSyncService, PartChangedMessage>(
                this,
                static (r, m) => r.OnDataChangedAsync(m.Operation, isPart: true));

            _messenger.Register<MetaModelSyncService, RequirementChangedMessage>(
                this,
                static (r, m) => r.OnDataChangedAsync(m.Operation, isPart: false));
        }

        // ── Synchronisation des données ────────────────────────────────

        private async Task OnDataChangedAsync(CrudOperation operation, bool isPart)
        {
            // Les modifications simples ne nécessitent pas de synchronisation
            // des compteurs.
            if (operation == CrudOperation.Updated)
                return;

            await RefreshCountsAsync(isPart);
        }

        private async Task RefreshCountsAsync(bool updatePartCount)
        {
            Guid idModel = await _databaseService.GetModelIdAsync();

            // Récupération des deux compteurs.
            int partCount = await _databaseService.GetPartsCountAsync();
            int requirementCount = await _databaseService.GetNumberReqAsync();

            // Mise à jour du compteur concerné.
            if (updatePartCount)
            {
                await _metaDb.UpdatePartCountAsync(idModel, partCount);
            }
            else
            {
                await _metaDb.UpdateRequirementCountAsync(idModel, requirementCount);
            }

            // Notification des ViewModels concernés.
            _messenger.Send(
                new ModelCountsChangedMessage(
                    idModel,
                    partCount,
                    requirementCount));
        }

        public void Dispose()
        {
            _messenger.UnregisterAll(this);
        }
    }
}
