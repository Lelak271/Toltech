using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using Toltech.App.Models;
using Toltech.App.Services.Logging;
using Toltech.App.Services.Notification;
using Toltech.App.ToltechCalculation.Helpers;
using Toltech.App.Utilities;
using Toltech.App.Utilities.Result;
using Toltech.Solver.Contracts;

namespace Toltech.App.Services
{
    // Domain catch → ErrorCode.Unknown : valide si pas de besoin de distinguer les erreurs DB. TO DO Affiner plus tard si nécessaire .
    /// <summary>
    /// A clean business orchestration layer, independent from the UI,
    /// that centralizes business rules and returns results consumable by the ViewModel
    /// </summary>
    public class DomainService
    {
        protected IMessenger _messenger { get; }

        private readonly INotificationService _notificationService;
        private readonly ILoggerService _logger;

        private readonly DatabaseService _databaseService;
        private readonly MetaModelDatabaseService _dbModelService;
        private readonly ComputeValidationService _computeValidationService;
        public DomainService(
            DatabaseService databaseService,
            MetaModelDatabaseService dbModelService,
            ComputeValidationService computeValidationService,
            IMessenger messenger,
            ILoggerService loggerService
            )
        {
            _databaseService = databaseService;
            _dbModelService = dbModelService;
            _computeValidationService = computeValidationService;
            _messenger = messenger;
            _logger = loggerService;

            _notificationService = App.NotificationService;
        }

        #region Service ModelData

        public async Task<List<ModelData>> GetAllModelDataWrapper()
        {
            return await _databaseService.GetAllModelDataAsync();
        }


        // Contact par défaut : à l'origine, direction Z
        private static Contact DefaultContact(LinkageType type) => new(type, 0, 0, 0, 0, 0, 1);

        private static ModelData ToModelData(Contact c, int partId) => new()
        {
            Linkage = c.Type,
            CoordX = c.X,
            CoordY = c.Y,
            CoordZ = c.Z,
            CoordU = c.U,
            CoordV = c.V,
            CoordW = c.W,
            OriginePartId = 0,
            ExtremitePartId = partId,
            Active = true,
            Model = NewName(c.Type)
        };

        // Point d'entrée unique : validation + création + insertion
        private async Task<List<ModelData>> InsertContactsAsync(IEnumerable<Contact> contacts, int partId)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(partId);

            var datas = contacts.Select(c => ToModelData(c, partId)).ToList();
            await _databaseService.InsertRangeAsync(datas);
            return datas;
        }

        /// <summary>
        /// 
        /// </summary>
        public async Task<Result<ModelData>> CreateLinkageAsync(
            int idPartActif, LinkageType linkage = LinkageType.PointContact)
        {
            if (!ModelValidationHelper.CheckModelActif(false))
                return Result<ModelData>.Failure("No active model.", ErrorCode.NoActiveModel);

            if (!await _databaseService.PartExistsByIdAsync(idPartActif))
                return Result<ModelData>.Failure("Pas de pièce valide à la création.", ErrorCode.InvalidInput);

            try
            {
                var created = (await InsertContactsAsync([DefaultContact(linkage)], idPartActif)).Single();

                var data = new ModelData();
                data.LoadFromDb(created);

                _messenger.Send(DataChangedMessage.Single(CrudOperation.Added, created));
                _logger.LogInfo($"Created linkage '{data.Model}' successfully");

                return Result<ModelData>.Success(data);
            }
            catch (Exception ex)
            {
                _logger.LogError("CreateData failed", "", ex);
                return Result<ModelData>.Failure(
                    "Une erreur est survenue lors de la création de la donnée.", ErrorCode.Unknown);
            }
        }

        public Task<Result> DeleteDataAsync(ModelData data)
        {
            return DeleteDatasCoreAsync(new[] { data });
        }
        public Task<Result> DeleteDatasAsync(IEnumerable<ModelData> datas)
        {
            return DeleteDatasCoreAsync(datas);
        }

        private async Task<Result> DeleteDatasCoreAsync(IEnumerable<ModelData> datas)
        {
            try
            {
                var list = datas?.Where(d => d != null && d.Id > 0).ToList();

                if (list == null || list.Count == 0)
                    return Result.Failure("Aucune donnée valide à supprimer.", ErrorCode.Unknown);

                // 1. récupération des entités existantes en base
                var ids = list.Select(d => d.Id).ToList();

                var existingDatas = await _databaseService.GetModelDataByIdsAsync(ids);

                if (existingDatas == null || existingDatas.Count == 0)
                    return Result.Failure("Aucune correspondance trouvée en base de données.", ErrorCode.Unknown);

                // 2. suppression atomique
                await _databaseService.DeleteRangeAsync(existingDatas);

                _messenger.Send(DataChangedMessage.ManyIds(
                       CrudOperation.Deleted, ids));

                if (ids.Count > 1)
                {
                    _logger.LogInfo($"Deleted {ids.Count} linkages successfully");
                }
                else
                {
                    _logger.LogInfo($"Deleted linkage '{datas.First().Model}' successfully");
                }

                // 3. notification batch
                _ = _notificationService.ShowNotifAsync(
                    $"{ids.Count} donnée(s) supprimée(s) avec succès.",
                    false);

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("DeleteDataAsync failed", "", ex);
                return Result.Failure(
                    "Une erreur est survenue lors de la suppression des données.",
                    ErrorCode.Unknown);
            }
        }
        public async Task<Result> DeleteDatasByIdsAsync(int dataId)
        {
            return await DeleteDatasByIdsAsync(new[] { dataId });
        }
        public async Task<Result> DeleteDatasByIdsAsync(IEnumerable<int> dataIds)
        {
            try
            {
                // 1. Validation
                var ids = dataIds?
                    .Where(id => id > 0)
                    .Distinct()
                    .ToList();

                if (ids == null || ids.Count == 0)
                    return Result.Failure("Aucune donnée valide à supprimer.", ErrorCode.Unknown);

                // 2. Vérifier existence
                var existingDatas = await _databaseService.GetModelDataByIdsAsync(ids);

                if (existingDatas == null || existingDatas.Count == 0)
                    return Result.Failure("Aucune correspondance trouvée en base de données.", ErrorCode.NotFound);

                // Option : ne garder que ceux réellement présents
                var existingIds = existingDatas.Select(d => d.Id).ToList();

                // 3. Suppression (idéalement transactionnelle)
                await _databaseService.DeleteRangeAsync(existingDatas);

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("DeleteDatasByIdsAsync failed", "", ex);

                return Result.Failure(
                    "Une erreur est survenue lors de la suppression des données.",
                    ErrorCode.Unknown);
            }
        }

        /// <summary>
        /// Supprime une part et ses données associées.
        /// </summary>
        public async Task<Result<PartWithDatasResult>> DeletePartWithDatasByIdAsync(int idPart)
        {
            var result = await DeletePartsWithDatasByIdsCoreAsync(new List<int> { idPart });
            if (result.IsFailure) return Result<PartWithDatasResult>.Failure(result.Error);


            var single = result.Value.FirstOrDefault();

            return single is not null
                ? Result<PartWithDatasResult>.Success(single)
                : Result<PartWithDatasResult>.Failure("Part introuvable.", ErrorCode.NotFound);
        }

        /// <summary>
        /// Supprime une collection de parts et leurs données associées en une seule transaction.
        /// Retourne les données de chaque part avant suppression.
        /// </summary>
        public async Task<Result<IReadOnlyList<PartWithDatasResult>>> DeletePartsWithDatasByIdsAsync(
            IReadOnlyList<int> idParts)
        {
            return await DeletePartsWithDatasByIdsCoreAsync(idParts);
        }

        /// <summary>
        /// Supprime une collection de parts et leurs données associées en une seule transaction.
        /// Retourne les données de chaque part avant suppression.
        /// </summary>
        private async Task<Result<IReadOnlyList<PartWithDatasResult>>> DeletePartsWithDatasByIdsCoreAsync(
            IReadOnlyList<int> idParts)
        {
            try
            {
                if (!ModelValidationHelper.CheckModelActif(false))
                    return Result<IReadOnlyList<PartWithDatasResult>>.Failure(
                        "No active model.", ErrorCode.NoActiveModel);

                if (idParts is null || !idParts.Any())
                    return Result<IReadOnlyList<PartWithDatasResult>>.Failure(
                        "Aucun id fourni.", ErrorCode.InvalidInput);

                // 1. Charger les données AVANT suppression
                var results = new List<PartWithDatasResult>();
                foreach (var id in idParts)
                {
                    Part part = await _databaseService.GetPartByIdAsync(id);

                    List<ModelData> datas = await _databaseService.GetModelDataByPartIdAsync(id);
                    results.Add(new PartWithDatasResult
                    {
                        Part = part,
                        Datas = datas ?? new List<ModelData>()
                    });
                }

                // 2. Suppression atomique
                await _databaseService.DeletePartsWithDatasRangeAsync(idParts.ToList());

                if (idParts.Count > 1)
                {
                    _logger.LogInfo($"Deleted {idParts.Count} parts successfully");
                }
                else
                {
                    _logger.LogInfo(
                        $"Deleted part '{results.First().Part.NamePart}' - Id: {results.First().Part.Id} successfully");
                }

                _messenger.Send(PartChangedMessage.Many(
                    CrudOperation.Deleted, idParts));

                List<int> dataIds = results
                    .SelectMany(r => r.Datas)
                    .Select(d => d.Id)
                    .ToList();

                _messenger.Send(
                    DataChangedMessage.ManyIds(
                        CrudOperation.Deleted,
                        dataIds));

                // 3. Notification
                var label = idParts.Count == 1
                    ? $"Données supprimées pour la pièce {idParts[0]}."
                    : $"{idParts.Count} pièces supprimées.";

                _ = _notificationService.ShowNotifAsync(label, false);

                return Result<IReadOnlyList<PartWithDatasResult>>.Success(results);
            }
            catch (Exception ex)
            {
                _logger.LogError("DeletePartsWithDatasByIds failed", "", ex);
                return Result<IReadOnlyList<PartWithDatasResult>>.Failure(
                    "Une erreur est survenue lors de la suppression.", ErrorCode.Unknown);
            }
        }


        public async Task<Result<string?>> GetPartNameByIdAsync(int idPart)
        {
            try
            {
                if (idPart <= 0)
                    return Result<string?>.Failure("ID de pièce invalide.", ErrorCode.Unknown);

                var partName = await _databaseService.GetPartNameByID(idPart);
                return Result<string?>.Success(partName);
            }
            catch (Exception ex)
            {
                _logger.LogError("GetPartNameById failed", "", ex);
                return Result<string?>.Failure("Une erreur est survenue lors de la récupération du nom de la pièce.", ErrorCode.Unknown);
            }
        }

        public async Task<Result> UpdateModelDataAsync(List<ModelData> toSave)
        {
            foreach (var d in toSave)
                d.MarkSaving();

            try
            {
                var renamed = await ResolveUniqueNamesAsync(toSave, _databaseService.NumberOfNameDataAsync);

                foreach (var (original, resolved) in renamed)
                    _logger.LogInfo($"Contact renommé : \"{original}\" → \"{resolved}\"");

                await _databaseService.UpdateRangeAsync(toSave);

                foreach (var d in toSave)
                {
                    d.ClearDirty();
                    d.ClearSaving();
                }

                _messenger.Send(DataChangedMessage.Many(
                    CrudOperation.Updated, toSave));

                if (toSave.Count > 1)
                {
                    _logger.LogInfo($"Updated of {toSave.Count} linkages");
                }
                else
                {
                    _logger.LogInfo(
                        $"Updated of linkage '{toSave.First().Model}' successfully");
                }

                return Result.Success();


            }
            catch (Exception ex)
            {
                foreach (var d in toSave.Where(d => d.IsSaving))
                {
                    d.MarkOutOfSync();
                    d.ClearSaving();
                }

                _logger.LogError("SaveModelData failed", "", ex);
                return Result.Failure("Une erreur est survenue lors de la sauvegarde des données.", ErrorCode.Unknown);
            }
        }

        public async Task<Result> UpdateModelDataNameAsync(int dataId, string newName)
        {
            try
            {
                // Validation ID
                if (dataId <= 0)
                    return Result.Failure("ID invalide.", ErrorCode.Unknown);

                // Validation nom
                if (string.IsNullOrWhiteSpace(newName))
                    return Result.Failure("Nom invalide.", ErrorCode.Unknown);

                // Récupération entité
                var data = await _databaseService.GetModelDataByIdAsync(dataId);

                if (data == null)
                    return Result.Failure("Donnée introuvable.", ErrorCode.NotFound);

                // Mise à jour
                data.Model = newName.Trim();

                var renamed = await ResolveUniqueNamesAsync(data, _databaseService.NumberOfNameDataAsync);

                foreach (var (original, resolved) in renamed)
                    _logger.LogInfo($"Contact renommé : \"{original}\" → \"{resolved}\"");

                await _databaseService.UpdateAsync(data);

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("UpdateModelDataNameAsync failed", "", ex);

                return Result.Failure(
                    "Erreur lors de la mise à jour de la donnée.",
                    ErrorCode.Unknown);
            }
        }

        public async Task<Result<List<ModelData>>> LoadPartDataAsync(int partId)
        {
            try
            {
                var data = await _databaseService.GetModelDataByPartIdAsync(partId);
                return Result<List<ModelData>>.Success(data);
            }
            catch (Exception ex)
            {
                _logger.LogError("LoadPartData failed", "", ex);
                return Result<List<ModelData>>.Failure("Une erreur est survenue lors du chargement des données de la pièce.", ErrorCode.Unknown);
            }
        }

        public async Task<Result<IEnumerable<ModelData>>> LoadSortedDataAsync(List<ModelData> dataList, int partId)
        {
            try
            {
                var data = await _databaseService.GetDatasSortedByNodeOrder(dataList, partId);
                return Result<IEnumerable<ModelData>>.Success(data);
            }
            catch (Exception ex)
            {
                _logger.LogError("LoadSortedData failed", "", ex);
                return Result<IEnumerable<ModelData>>.Failure("Une erreur est survenue lors du chargement des données triées.", ErrorCode.Unknown);
            }
        }

        public async Task<Result<List<ModelData>>> SortDatasAsync(List<ModelData> datas, int partId)
        {
            try
            {
                var data = await _databaseService.GetDatasSortedByNodeOrder(datas, partId);
                return Result<List<ModelData>>.Success(data.ToList());
            }
            catch (Exception ex)
            {
                _logger.LogError("SortDatas failed", "", ex);
                return Result<List<ModelData>>.Failure("Une erreur est survenue lors du tri des données.", ErrorCode.Unknown);
            }
        }
        public async Task<Result<ValidationResult>> CheckIsoPartAsync(int? selectedPartId)
        {
            try
            {
                if (!ModelValidationHelper.CheckModelActif(false))
                    return Result<ValidationResult>.Failure("No active model.", ErrorCode.NoActiveModel);

                if (!selectedPartId.HasValue)
                    return Result<ValidationResult>.Failure("Aucune pièce sélectionnée.", ErrorCode.Unknown);


                // 1. récupération part
                Part partActif = await _databaseService.GetPartByIdAsync(selectedPartId.Value);

                _logger.LogInfo($"Computing isostatic constraint for part '{partActif.NamePart}'");

                if (partActif == null)
                    return Result<ValidationResult>.Failure("Pièce introuvable.", ErrorCode.Unknown);

                // 2. validation métier ISO
                var inverse = await _computeValidationService.ValidationPart(partActif);
                return Result<ValidationResult>.Success(inverse);
            }
            catch (Exception ex)
            {
                _logger.LogError("CheckIsoPart failed", "", ex);
                return Result<ValidationResult>.Failure("Une erreur est survenue lors de la vérification ISO de la pièce.", ErrorCode.Unknown);
            }
        }

        public async Task<Result<Part?>> GetFixedPartAsync()
        {
            try
            {
                var part = await _databaseService.GetFixedPartAsync();
                return Result<Part?>.Success(part);
            }
            catch (Exception ex)
            {
                _logger.LogError("GetFixedPart failed", "", ex);
                return Result<Part?>.Failure("Une erreur est survenue lors de la récupération du Part fixé.", ErrorCode.Unknown);
            }

        }

        public async Task ToggleActiveModelDataByIdAsync(int modelDataId)
        {
            try
            {
                if (modelDataId <= 0)
                    return;

                var data = await _databaseService.GetModelDataByIdAsync(modelDataId);

                if (data == null)
                    return;

                data.Active = !data.Active;

                await _databaseService.UpdateAsync(data);
            }
            catch (Exception ex)
            {
                _logger.LogError("ToggleActiveModelDataByIdAsync failed", "", ex);
                throw;
            }
        }

        public Task<Result<PartWithDatasResult>> CreatePartAndIsoTemplateAsync(
            string nomPiece, LinkagesTemplate template) =>
             CreatePartWithTemplateAsync(nomPiece, template);
      

        #region Helper Methods for template Isostatic models

        private async Task<Result<PartWithDatasResult>> CreatePartWithTemplateAsync(
                 string nomPiece, LinkagesTemplate template)
        {
            try
            {
                if (!ModelValidationHelper.CheckModelActif(false))
                    return Result<PartWithDatasResult>.Failure("No active model.", ErrorCode.NoActiveModel);

                if (NameValidationHelper.NamingValidation(nomPiece).IsFailure)
                    return Result<PartWithDatasResult>.Failure("Nom de pièce invalide.", ErrorCode.Unknown);

                if (await _databaseService.IsNamePartExisteAsync(nomPiece))
                    return Result<PartWithDatasResult>.Failure("Le nom de la pièce existe déjà dans la base.", ErrorCode.Unknown);

                var newPart = await InsertPartAsync(nomPiece);
                var datas = await InsertIsostaticAsync(template, newPart.Id);

                _messenger.Send(DataChangedMessage.Many(CrudOperation.Added, datas));
                _ = _notificationService.ShowNotifAsync($"Pièce \"{nomPiece}\" ajoutée avec succès !", false);

                return Result<PartWithDatasResult>.Success(new PartWithDatasResult
                {
                    Part = newPart,
                    Datas = datas
                });
            }
            catch (Exception ex)
            {
                _logger.LogError($"CreatePartWithTemplate failed ({template})", "", ex);
                return Result<PartWithDatasResult>.Failure(
                    "Une erreur est survenue lors de la création de la pièce et des données.", ErrorCode.Unknown);
            }
        }

        private async Task<List<ModelData>> InsertIsostaticAsync(LinkagesTemplate template, int partId)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(partId);

            var datas = CreateIsostatic(template, partId);
            await _databaseService.InsertRangeAsync(datas);
            return datas;
        }

        public enum LinkagesTemplate
        {
            PlaneLinePoint,
            PlaneCentringLocating,
            SixContacts,
            DoubleLA,
            Encastrement
        }

        private readonly record struct Contact(
            LinkageType Type, int X, int Y, int Z, int U, int V, int W);

        private static readonly Dictionary<LinkagesTemplate, Contact[]> Templates = new()
        {
            [LinkagesTemplate.PlaneLinePoint] = new[]
            {
                  new Contact(LinkageType.PlanarContact,  0, 0, 0,  0, 0, 1),
                 new Contact(LinkageType.LinearContact,   0, 0, 0,  0, 1, 0),
                 new Contact(LinkageType.PointContact,   0,  0, 0,  1, 0, 0),
             },
            [LinkagesTemplate.PlaneCentringLocating] = new[]
            {
                  new Contact(LinkageType.PlanarContact,  0, 0, 0,  0, 0, 1),
                 new Contact(LinkageType.AnnularContact,    0, 0, 0,  0, 1, 0),
                 new Contact(LinkageType.PointContact,   0,  0, 0,  1, 0, 0),
             },
            [LinkagesTemplate.SixContacts] = new[]
            {
                  new Contact(LinkageType.PointContact,  0, 0, 0,  0, 0, 1),
                 new Contact(LinkageType.PointContact,    0, 0, 0,  0, 1, 0),
                 new Contact(LinkageType.PointContact,   0,  0, 0,  1, 0, 0),
                  new Contact(LinkageType.PointContact,  100, 0, 0,  0, 1, 0),
                 new Contact(LinkageType.PointContact,    0, 100, 0,  0, 0, 1),
                 new Contact(LinkageType.PointContact,   100,  0, 0,  0, 0, 1),
             },
            [LinkagesTemplate.DoubleLA] = new[]
            {
                  new Contact(LinkageType.AnnularContact,  -100, -100, 0,  0, 0, 1),
                 new Contact(LinkageType.AnnularContact,   100, -100, 0,  0, 1, 0),
                 new Contact(LinkageType.PointContact,   -100,    0, 0,  1, 0, 0),
                 new Contact(LinkageType.PointContact,   -100,    0, 0,  1, 0, 0),
             },

            [LinkagesTemplate.Encastrement] = new[]
            {
              new Contact(LinkageType.FixedContact, 0, 0, 0, 0, 0, 1),
            },
        };

        private static string NewName(LinkageType type)
        {
            string prefix = type switch
            {
                LinkageType.PointContact => "PO",
                LinkageType.LinearContact => "LINE",
                LinkageType.AnnularContact => "ANN",
                LinkageType.PlanarContact => "PLA",
                LinkageType.RevoluteContact => "REV",
                LinkageType.PrismaticContact => "PRI",
                LinkageType.CylindricalContact => "CYL",
                LinkageType.SphericalContact => "SPH",
                LinkageType.FixedContact => "FIX",
                LinkageType.Requirement => "REQ",
                _ => "LNK"
            };

            return $"{prefix}_{Guid.NewGuid().ToString("N")[..6]}";
        }

        private static List<ModelData> CreateIsostatic(LinkagesTemplate template, int partId) =>
            Templates[template].Select(c => new ModelData
            {
                Linkage = c.Type,
                CoordX = c.X,
                CoordY = c.Y,
                CoordZ = c.Z,
                CoordU = c.U,
                CoordV = c.V,
                CoordW = c.W,
                OriginePartId = 0,
                ExtremitePartId = partId,
                Active = true,
                Model = NewName(c.Type)
            }).ToList();

        #endregion

        #endregion

        #region Service Requirements
        public async Task<Result<Requirements?>> CreateRequirementAsync()
        {
            string nomRequirement = $"Req_{Guid.NewGuid().ToString("N")[..6]}";

            try
            {
                if (!ModelValidationHelper.CheckModelActif(false))
                    return Result<Requirements?>.Failure("No active model.", ErrorCode.NoActiveModel);

                if (NameValidationHelper.NamingValidation(nomRequirement).IsFailure)
                    return Result<Requirements?>.Failure("Nom du requirement invalide", ErrorCode.InvalidInput);

                // 1. vérification doublon
                if (await _databaseService.NameReqExisteAsync(nomRequirement))
                {
                    _ = _notificationService.ShowNotifAsync(
                        $"L'exigence \"{nomRequirement}\" existe déjà.",
                        true);

                    return Result<Requirements?>.Failure("Nom d'exigence déjà similaire", ErrorCode.InvalidInput);
                }

                var newRequirement = new Requirements
                {
                    NameReq = nomRequirement,
                    PartReq1Id = 0,
                    PartReq2Id = 0,
                    Description1 = "",
                    Description2 = "",
                    tol1 = 0,
                    tol2 = 0,
                    CoordX = 0,
                    CoordY = 0,
                    CoordZ = 0,
                    CoordU = 1, // Vecteur direction par défaut
                    CoordV = 0,
                    CoordW = 0,
                    IsActive = true,
                };

                // 2. création DB
                await _databaseService.InsertAsync(newRequirement);

                // 3. mapping métier → UI model
                var uiModel = new Requirements();
                uiModel.LoadFromDb(newRequirement);

                _messenger.Send(RequirementChangedMessage.Single(
                     CrudOperation.Added, uiModel));


                // 4. notification
                _ = _notificationService.ShowNotifAsync($"Exigence \"{nomRequirement}\" ajoutée avec succès !", false);

                _logger.LogInfo($"Creation of requirement '{nomRequirement}' completed successfully");

                return Result<Requirements?>.Success(uiModel);
            }
            catch (Exception ex)
            {
                _logger.LogError("CreateRequirement failed", "", ex);

                _ = _notificationService.ShowNotifAsync(
                    $"Erreur lors de la création de \"{nomRequirement}\".",
                    true);

                return Result<Requirements?>.Failure("Erreur innatentu lors de la création de l'exigence", ErrorCode.Unknown);
            }
        }
        public async Task<Result<List<Requirements>>> LoadAllRequirementsAsync()
        {
            try
            {
                var modelsFromDb = await _databaseService.GetAllRequirementsAsync();

                var result = modelsFromDb
                    .Select(dbModel =>
                    {
                        var uiModel = new Requirements();
                        uiModel.LoadFromDb(dbModel);
                        return uiModel;
                    })
                    .ToList();

                return Result<List<Requirements>>.Success(result); ;
            }
            catch (Exception ex)
            {
                _logger.LogError("LoadAllRequirements failed", "", ex);
                return Result<List<Requirements>>.Failure("Erreur lors du chargement des exigences.", ErrorCode.Unknown); ;
            }
        }

        public async Task<Result> SaveRequirementsAsync(List<Requirements> toSave)
        {
            foreach (var req in toSave)
                req.MarkSaving();

            try
            {
                var renamed = await ResolveUniqueNamesAsync(toSave, _databaseService.NumberOfReqAsync);

                foreach (var (original, resolved) in renamed)
                    _logger.LogWarning($"Requirement renommé : \"{original}\" → \"{resolved}\"");

                await _databaseService.UpdateRangeAsync(toSave);

                foreach (var req in toSave)
                {
                    req.ClearDirty();
                    req.ClearSaving();
                }

                _messenger.Send(RequirementChangedMessage.Many(
                    CrudOperation.Updated, toSave));

                if (toSave.Count == 1)
                {
                    _logger.LogInfo($"Updated of requirement '{toSave.First().NameReq}' completed successfully");
                }
                else
                {
                    _logger.LogInfo($"Updated of {toSave.Count} requirements completed successfully");
                }

                return Result.Success();
            }
            catch (Exception ex)
            {
                foreach (var req in toSave.Where(r => r.IsSaving))
                    req.ClearSaving();

                _logger.LogError("SaveRequirements failed", "", ex);
                return Result.Failure("Erreur lors de la sauvegarde des exigences.", ErrorCode.Unknown);
            }
        }

        public async Task<Result> UpdateRequirementNameAsync(int? requirementId, string newName)
        {
            try
            {
                if (!requirementId.HasValue || requirementId.Value <= 0)
                    return Result.Failure("ID de requirement invalide.", ErrorCode.Unknown);

                if (string.IsNullOrWhiteSpace(newName))
                    return Result.Failure("Nom invalide.", ErrorCode.Unknown);

                var requirement = await _databaseService.GetReqsByIdAsync(requirementId.Value);

                if (requirement == null)
                    return Result.Failure("Requirement introuvable.", ErrorCode.NotFound);

                string oldName = requirement.NameReq;
                requirement.NameReq = newName.Trim();

                var renamed = await ResolveUniqueNamesAsync(requirement, _databaseService.NumberOfReqAsync);

                foreach (var (original, resolved) in renamed)
                    _logger.LogInfo($"Requirement renommé : \"{original}\" → \"{resolved}\"");

                await _databaseService.UpdateAsync(requirement);

                _logger.LogInfo($"Update of requirement name from '{oldName}' to '{newName}' completed successfully");

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("UpdateRequirementNameAsync failed", "", ex);

                return Result.Failure(
                    "Erreur lors de la mise à jour du requirement.",
                    ErrorCode.Unknown);
            }
        }

        public Task<Result> DeleteRequirementAsync(Requirements req)
        {
            return DeleteRequirementCoreAsync(new[] { req });
        }

        private async Task<Result> DeleteRequirementCoreAsync(IEnumerable<Requirements> reqs)
        {
            try
            {
                var list = reqs?.Where(r => r != null).ToList();

                if (list == null || list.Count == 0)
                    return Result.Failure("Exigence invalide.", ErrorCode.InvalidInput);

                await _databaseService.DeleteRangeAsync(list);

                _messenger.Send(RequirementChangedMessage.Many(
                    CrudOperation.Deleted, reqs.ToList()));

                if (list.Count == 1)
                {
                    _logger.LogInfo($"Deletion of requirement '{list.First().NameReq}' completed successfully");
                }
                else
                {
                    _logger.LogInfo($"Deletion of {list.Count} requirements completed successfully");
                }

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    $"Delete requirement failed ({reqs?.Count() ?? 0} items)",
                    "",
                    ex);

                return Result.Failure(
                    "Erreur lors de la suppression de l'exigence.",
                    ErrorCode.Unknown);
            }
        }

        public async Task<Result> ToggleActiveRequirementByIdAsync(int? idReq)
        {
            try
            {
                if (!idReq.HasValue || idReq.Value <= 0)
                    return Result.Failure("ID de l'exigence invalide.", ErrorCode.InvalidInput);

                // 1. récupération métier
                var req = await _databaseService.GetReqsByIdAsync(idReq.Value);

                if (req == null)
                    return Result.Failure("Exigence introuvable.", ErrorCode.NotFound);

                // 2. règle métier
                req.IsActive = !req.IsActive;

                await _databaseService.UpdateAsync(req);

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("ToggleActiveRequirementByIdAsync failed", "", ex);

                return Result.Failure(
                    "Une erreur est survenue lors de la modification de l'exigence.",
                    ErrorCode.Unknown);
            }
        }

        public async Task<Result> DeleteRequirementByIdAsync(int? idReq)
        {
            var req = await _databaseService.GetReqsByIdAsync(idReq);

            if (req == null)
                return Result.Failure("Exigence introuvable.", ErrorCode.NotFound);

            return await DeleteRequirementCoreAsync(new[] { req });
        }

        /// <summary>
        /// Wrapper
        /// </summary>
        public async Task<Result<Requirements>> GetReqByIdAsync(int? idReq)
        {
            try
            {
                if (!idReq.HasValue || idReq.Value <= 0)
                    return Result<Requirements>.Failure("ID de l'exigence invalide.", ErrorCode.InvalidInput);

                var requirement = await _databaseService.GetReqsByIdAsync(idReq.Value);

                return Result<Requirements>.Success(requirement);
            }
            catch (Exception ex)
            {
                _logger.LogError("GetRequirementNameById failed", "", ex);
                return Result<Requirements>.Failure("Une erreur est survenue lors de la récupération du nom de l'exigence.", ErrorCode.Unknown);
            }
        }

        #region Helper Requirements

        #endregion

        #endregion

        #region Service Model

        /// <summary>
        /// Notification d'ouverture de model pour rafraichir l'UI par le EventManager
        /// </summary>
        /// <param name="path"></param>
        /// <returns></returns>
        private async Task NotifyModelOpen(string path)
        {
            _messenger.Send(new ModelOpenedMessage(path));
        }
        public async Task<Result> CreateModelAsync(string modelName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(modelName))
                    return Result.Failure("Le nom du modèle est invalide.");

                if (NameValidationHelper.NamingValidation(modelName).IsFailure)
                    return Result.Failure("Le nom du modèle est invalide.");

                // 1. Construction du chemin
                string modelPath = Path.Combine(
                    ModelManager.AppDataPath,
                    modelName + ".tolx");

                // 2. Vérification existence
                if (File.Exists(modelPath))
                {
                    return Result.Failure("Le modèle existe déjà à l'emplacement par défaut.");
                }

                // 3. Définir modèle actif
                ModelManager.ModelActif = modelPath;

                // 1. création physique
                await _databaseService.CreateDatabaseAsync(modelPath);

                // 2. ouverture
                await _databaseService.Open(modelPath);

                // 4. enregistrement global
                var modelId = await RegisterModelAsync(modelName, modelPath);

                await NotifyModelOpen(modelPath);

                // 7. Notification
                _ = _notificationService.ShowNotifAsync(
                    $"Modèle '{modelName}' créé avec succès",
                    false);

                _logger.LogInfo($"Model '{modelName}' created successfully");

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("CreateModel failed", "", ex);
                return Result.Failure("Une erreur est survenue lors de la création du modèle.", ErrorCode.Unknown);
            }
        }

        public async Task<Result> OpenModelAsync(string selectedFile)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(selectedFile))
                    return Result.Failure("Le fichier sélectionné est invalide.");

                // 1. Notification
                _ = _notificationService.ShowNotifAsync(
                    $"Modèle '{System.IO.Path.GetFileNameWithoutExtension(selectedFile)}' ouvert",
                    false);

                // 2. Mise à jour modèle actif
                ModelManager.ModelActif = selectedFile;

                // 3. Switch DB (IMPORTANT : instance existante)
                await _databaseService.Open(selectedFile);

                _logger.LogInfo($"Model '{Path.GetFileName(selectedFile)}' open");

                await NotifyModelOpen(selectedFile);

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("OpenModel failed", "", ex);
                return Result.Failure("Une erreur est survenue lors de l'ouverture du modèle.");
            }
        }

        public async Task<Result> DeleteModelAsync(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                    return Result.Failure("Le chemin du modèle est invalide.");

                // 1. Si modèle actif → fermer la DB
                if (path == ModelManager.ModelActif)
                {
                    await _databaseService.CloseConnection();
                }

                // 2. Suppression avec retry (verrou fichier)
                var deleted = false;
                for (int i = 0; i < 5; i++)
                {
                    try
                    {
                        File.Delete(path);
                        deleted = true;
                        break;
                    }
                    catch (IOException)
                    {
                        await Task.Delay(100);
                    }
                }

                if (!deleted)
                    return Result.Failure(
                        "Le fichier est verrouillé par une autre application.",
                        ErrorCode.FileLocked);

                // 3. Suppression meta
                await DeleteMetaModelAsync(path);

                // 4. Réouvrir DB par défaut (temp/template)
                await _databaseService.Open();

                await NotifyModelOpen("");

                // 5. Notification
                _ = _notificationService.ShowNotifAsync($"Modèle '{System.IO.Path.GetFileNameWithoutExtension(path)}' supprimé", false);

                return Result.Success();
            }
            catch (UnauthorizedAccessException)
            {
                return Result.Failure(
                    "Accès refusé : permissions insuffisantes pour supprimer ce fichier.",
                    ErrorCode.Unauthorized);
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to delete model", "", ex);
                return Result.Failure("Une erreur est survenue lors de la suppression du modèle.", ErrorCode.Unknown);
            }
        }

        public async Task<Result> DuplicateModelAsync(string sourcePath, string destinationFolder)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(destinationFolder))
                    return Result.Failure("Le chemin source ou le dossier de destination est invalide.", ErrorCode.InvalidPath);

                if (!File.Exists(sourcePath))
                    return Result.Failure("Le fichier source n'existe pas.", ErrorCode.NotFound);

                string fileName = Path.GetFileNameWithoutExtension(sourcePath);
                string extension = Path.GetExtension(sourcePath);

                string newFilePath = Path.Combine(destinationFolder, fileName + "_copy" + extension);

                int counter = 2;

                // Boucle tant que le fichier existe
                while (File.Exists(newFilePath))
                {
                    newFilePath = Path.Combine(
                        destinationFolder,
                        $"{fileName}_copy_{counter}{extension}"
                    );

                    counter++;
                }

                // 1. duplication fichier
                File.Copy(sourcePath, newFilePath, overwrite: false);

                _logger.LogInfo($"Successfully duplicated {fileName}", "");

                // 2. mise à jour modèle actif
                ModelManager.ModelActif = newFilePath;

                // 3. enregistrement meta
                await RegisterModelAsync(fileName, newFilePath);

                // 4. ouverture DB modèle
                await _databaseService.Open(newFilePath);
                await NotifyModelOpen(newFilePath);
                // 5. notification
                _ = _notificationService.ShowNotifAsync(
                    "Modèle dupliqué avec succès",
                    false);


                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to duplicate model", "", ex);
                return Result.Failure("Une erreur est survenue lors de la duplication du modèle.", ErrorCode.Unknown);
            }
        }

        private async Task DeleteMetaModelAsync(string fullPath)
        {
            try
            {
                var exists = await MetaModelDatabaseService.ActiveInstance.IsExistModelDBAsync(fullPath);
                if (!exists)
                    return;

                await MetaModelDatabaseService.ActiveInstance.DeleteModelFromMetaDbAsync(fullPath);
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to delete Meta model", "", ex);
            }
        }

        /// <summary>
        /// Crée un ID unique pour le model et le lié a la DB global
        /// </summary>
        /// <param name="modelId"></param>
        /// <param name="nameModel"></param>
        /// <param name="modelPath"></param>
        /// <returns></returns>
        public async Task<Result<Guid>> RegisterModelAsync(string nameModel, string modelPath)
        {
            try
            {
                Guid modelId = Guid.NewGuid();

                if (modelPath == null)
                    modelPath = ModelManager.ModelActif;

                if (string.IsNullOrEmpty(modelPath) || !File.Exists(modelPath))
                {
                    return Result<Guid>.Failure("Invalid model path.", ErrorCode.Unknown);
                }

                if ((await IsExistModelRegisterAsync(modelPath)).IsSuccess)
                    return Result<Guid>.Success(modelId);

                if (NameValidationHelper.NamingValidation(nameModel).IsFailure)
                {
                    return Result<Guid>.Failure("Invalid model name.", ErrorCode.Unknown);
                }

                // Fermer la connexion base de données si ouverte (en tâche de fond)
                await Task.Run(() => _databaseService.CloseConnection());

                // 4. enregistrement global
                await _databaseService.InitializeModelAsync(modelId, nameModel, modelPath);
                await MetaModelDatabaseService.ActiveInstance.RegisterModelAsync(modelId, modelPath, "");

                await NotifyModelOpen(modelPath);

                return Result<Guid>.Success(modelId);

            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure("Error during model registration.", ErrorCode.Unknown);
            }
        }

        public async Task<Result> IsExistModelRegisterAsync(String modelPath)
        {
            var IsExist = await MetaModelDatabaseService.ActiveInstance.IsExistModelDBAsync(modelPath);
            if (IsExist)
            {
                return Result.Success();
            }
            return Result.Failure("Model not found.", ErrorCode.None);
        }

        public async Task<Result> SaveModelAsync(ModelMeta meta)
        {
            try
            {
                if (meta == null)
                    return Result.Failure("Invalid model state.", ErrorCode.Unknown);
                if (!meta.IsDirty || meta.IsSaving)
                    return Result.Success();

                meta.MarkSaving();

                // 3. règle métier
                meta.LastModified = DateTime.Now;

                // 4. update meta DB
                await _dbModelService.UpdateModelMetaAsync(meta);

                // 5. commit état UI
                meta.ClearDirty();
                meta.ClearSaving();
                _logger.LogInfo($"Model '{meta.NameData}' saved successfully");

                _messenger.Send(ModelMetaChangedMessage.Single(CrudOperation.Updated, meta));

                return Result.Success();
            }
            catch (Exception ex)
            {
                meta.MarkOutOfSync();
                meta.ClearSaving();

                _logger.LogError("Failed to save model", "", ex);
                return Result.Failure("Error during save operation.", ErrorCode.Unknown);
            }
        }

        public async Task<Result<List<ModelMeta>>> LoadModelsAsync()
        {
            try
            {
                var modelsFromDb = await _dbModelService.GetAllModelsAsync();

                var models = modelsFromDb
                             .Select(dbModel =>
                             {
                                 var uiModel = new ModelMeta();
                                 uiModel.LoadFromDb(dbModel);
                                 return uiModel;
                             })
                             .ToList();

                return Result<List<ModelMeta>>.Success(models);
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to load models", "", ex);
                return Result<List<ModelMeta>>.Failure(
                    "Impossible de charger les modèles.",
                    ErrorCode.DatabaseError);
            }
        }

        #endregion

        #region Service Part

        /// <summary>
        /// Create new Parts (batch insertion).
        /// </summary>
        /// <param name="newParts">Parts to insert.</param>
        /// <returns>List of inserted Part IDs.</returns>
        private async Task<List<int>> InsertPartsCoreAsync(List<Part> newParts)
        {
            if (newParts == null || newParts.Count == 0)
                return new List<int>();

            // Resolve unique names for each Part.
            foreach (var part in newParts)
            {
                await ResolveUniqueNamesAsync(
                    part,
                    _databaseService.NumberOfNamePartAsync);
            }

            // Insert all Parts into the database.
            await _databaseService.InsertRangeAsync(newParts);

            // Collect inserted IDs.
            List<int> partIds = newParts
                .Select(p => p.Id)
                .ToList();

            // Notify subscribers.
            _messenger.Send(
                PartChangedMessage.Many(
                    CrudOperation.Added,
                    newParts));

            return partIds;
        }

        public async Task<List<int>> InsertPartsAsync(List<Part> newParts)
        {
            var partIds = await InsertPartsCoreAsync(newParts);
            return partIds;
        }

        /// <summary>
        /// Create a new Part.
        /// </summary>
        public async Task<int> InsertPartAsync(Part newPart)
        {
            newPart ??= CreateDefaultPart("");

            List<int> partIds = await InsertPartsCoreAsync(new List<Part> { newPart });

            return partIds.First();
        }

        /// <summary>
        /// Delete multiple Parts and their associated data
        /// </summary>
        /// <param name="parts"></param>
        /// <returns>
        /// A <see cref="Result"/> indicating whether the operation succeeded or failed.
        /// </returns>
        public async Task<Result> DeletePartsAsync(IEnumerable<Part> parts)
        {
            try
            {
                if (!ModelValidationHelper.CheckModelActif(false))
                    return Result.Failure("No active model.", ErrorCode.NoActiveModel);

                var partList = parts?.ToList();

                if (partList == null || partList.Count == 0)
                    return Result.Success();

                var ids = partList.Select(p => p.Id).ToList();

                // Suppression atomique
                await _databaseService.DeletePartsWithDatasRangeAsync(ids);

                // Notification (batch)
                _ = _notificationService.ShowNotifAsync(
                    $"{ids.Count} pièce(s) supprimée(s).",
                    false);

                // Events métier






                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to delete parts asynchronously", "", ex);
                return Result.Failure(
                    "Une erreur est survenue lors de la suppression des pièces.",
                    ErrorCode.Unknown);
            }
        }

        /// <summary>
        /// Update one Part
        /// </summary>
        public async Task<Result> UpdatePartsAsync(Part part)
        {
            return await UpdatePartsAsync(new[] { part });
        }

        public async Task<Result<List<Part>>> UpdateFixedPartAsync(Part part)
        {
            try
            {
                if (part == null)
                    return Result<List<Part>>.Failure("Part is null. Impossible d'enregistrer la pièce fixe.", ErrorCode.Unknown);

                var result = await _databaseService.SetFixedPartAsync(part);

                _messenger.Send(PartChangedMessage.Many(
                    CrudOperation.Updated,
                    result.ToList()));

                _logger.LogInfo($"Update of fixed part in {part.NamePart} completed successfully");

                return Result<List<Part>>.Success(result);
            }
            catch (Exception ex)
            {
                _logger.LogError("UpdateFixedPart failed", "", ex);
                return Result<List<Part>>.Failure("Error UpdateFixedPartAsync", ErrorCode.Unknown);
            }
        }

        /// <summary>
        /// Update multiple Parts
        /// </summary>
        /// <param name="parts"></param>
        /// <returns>
        /// A <see cref="Result"/> indicating whether the operation succeeded or failed.
        /// </returns>
        public async Task<Result> UpdatePartsAsync(IEnumerable<Part> parts)
        {
            var list = parts?.Where(p => p != null).ToList() ?? new List<Part>();
            if (list.Count == 0)
                return Result.Success();

            try
            {
                // --- Validation métier (exemple : unicité des noms) ---
                var renamed = await ResolveUniqueNamesAsync(list, _databaseService.NumberOfNamePartAsync);

                foreach (var (original, resolved) in renamed)
                    _logger.LogInfo($"Part renamed: \"{original}\" → \"{resolved}\"");

                // --- Séparation insert / update ---
                var toInsert = list.Where(p => p.Id == 0).ToList();
                var toUpdate = list.Where(p => p.Id != 0).ToList();

                // --- Transaction unique ---
                await _databaseService.SavePartsRangeAsync(toUpdate, toInsert);

                // Reset uniquement après succès global
                foreach (var part in parts)
                    part.ClearDirty();

                _messenger.Send(PartChangedMessage.Many(
                    CrudOperation.Updated, parts.ToList()));

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to save parts ", "", ex);
                return Result.Failure("Erreur lors de la sauvegarde.", ErrorCode.Unknown);
            }
        }

        public async Task<Result> UpdatePartNameAsync(int partId, string newName)
        {
            try
            {
                if (partId <= 0)
                    return Result.Failure("ID de pièce invalide.", ErrorCode.Unknown);

                if (string.IsNullOrWhiteSpace(newName))
                    return Result.Failure("Nom invalide.", ErrorCode.Unknown);

                var part = await _databaseService.GetPartByIdAsync(partId);

                if (part == null)
                    return Result.Failure("Pièce introuvable.", ErrorCode.NotFound);

                part.NamePart = newName.Trim();

                await _databaseService.UpdateAsync(part);

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to update part name", "", ex);

                return Result.Failure(
                    "Erreur lors de la mise à jour de la pièce.",
                    ErrorCode.Unknown);
            }
        }

        public async Task<Result> SetActivePartByIdAsync(int idPart)
        {
            try
            {
                if (idPart <= 0)
                    return Result.Failure("ID de pièce invalide.", ErrorCode.Unknown);

                var partResult = await GetPartByIdAsync(idPart);

                if (!partResult.IsSuccess || partResult.Value == null)
                    return Result.Failure("Pièce introuvable.", ErrorCode.NotFound);

                await SetActivePartAsync(partResult.Value);

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to reverse active part by ID", "", ex);

                return Result.Failure(
                    "Erreur lors de la modification de l'état actif.",
                    ErrorCode.Unknown);
            }
        }

        #region Wrapper DB
        public async Task<Result<List<Part>>> GetAllPartsAsync()
        {
            try
            {
                var parts = await _databaseService.GetAllPartsAsync();
                return parts == null ? Result<List<Part>>.Failure("Erreur lors du chargement des pièces.", ErrorCode.NotFound) : Result<List<Part>>.Success(parts);
            }
            catch (Exception ex)
            {
                _logger.LogError("GetAllPartsAsync failed", "", ex);
                return Result<List<Part>>.Failure("Erreur lors du chargement des pièces.", ErrorCode.Unknown);
            }
        }
        public async Task<Result> SetActivePartAsync(Part part)
        {
            try
            {
                await _databaseService.SetActivePart_PartAsync(part);

                _messenger.Send(PartChangedMessage.Single(
                        CrudOperation.Updated, part));

                _logger.LogInfo($"Fixed part changed to '{part.NamePart}' - ID: {part.Id}");
                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to set active part", "", ex);
                return Result.Failure("Erreur lors de la mise à jour de la pièce active.", ErrorCode.Unknown);
            }
        }
        public async Task<Result<Part>> GetPartByIdAsync(int idPart)
        {
            try
            {
                var part = await _databaseService.GetPartByIdAsync(idPart);
                return Result<Part>.Success(part);
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to set active part", "", ex);
                return Result<Part>.Failure("Erreur lors de la récupération de la pièce.", ErrorCode.Unknown);
            }
        }
        #endregion

        #region Helper Parts

        /// <summary>
        /// Insertion de nouvelle pièce avec nom par défaut.
        /// Sans syncronisation des tables car fonction utiliser en parralele de la création 
        /// des contacts => pas de surcharge de syncronisation
        /// </summary>
        private async Task<Part> InsertPartAsync(string nameNewPart)
        {
            Part newPart = CreateDefaultPart(nameNewPart);
            await InsertPartAsync(newPart);
            _logger.LogInfo($"Created part '{nameNewPart}' - Id: {newPart.Id} successfully");
            return newPart;
        }

        private Part CreateDefaultPart(string nameNewPart = "")
        {
            if (nameNewPart == "") nameNewPart = "Nouvelle Pièce";
            return new Part
            {
                NamePart = nameNewPart,
                MasseVol = 0.0,
                Comment = "",
                IsActive = true,
                ImagePart = null
            };
        }

        /// <summary>
        /// Construit un dictionnaire associant l'identifiant de chaque pièce à son image.
        /// Les pièces sans image sont ignorées.
        /// </summary>
        /// <returns>Dictionnaire associant l'ID de la pièce à son image.</returns>
        public async Task<Dictionary<int, BitmapImage>> GetPartImagesAsync()
        {
            var parts = await _databaseService.GetAllPartsAsync();

            var images = new Dictionary<int, BitmapImage>();

            foreach (var part in parts)
            {
                // Ignore les pièces sans image.
                if (part.ImagePart == null || part.ImagePart.Length == 0)
                    continue;

                using var stream = new MemoryStream(part.ImagePart);

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();

                images[part.Id] = image;
            }

            return images;
        }

        #endregion

        #endregion

        #region Service Tolerance 

        // Récupère toutes les tolérances.
        public Task<List<Tolerance>> GetTolerancesAsync()
        {
            return _databaseService.GetTolerancesAsync();
        }
        // Récupère toutes les tolérances.
        public Task<Tolerance> GetToleranceByIdAsync(int id)
        {
            return _databaseService.GetTolerancesByIdAsync(id);
        }

        // Insère une nouvelle tolérance.
        public Task InsertToleranceAsync(Tolerance tolerance)
        {
            return _databaseService.InsertToleranceAsync(tolerance);
        }

        public async Task<Result> UpdateTolerancesAsync(IEnumerable<Tolerance> tolerances)
        {
            var list = tolerances?.Where(t => t != null).ToList() ?? new List<Tolerance>();
            if (list.Count == 0)
                return Result.Success();

            try
            {
                // --- Validation métier (à adapter : unicité du nom, Tol >= 0, etc.) ---
                // Exemple si les noms de tolérances doivent être uniques :
                // var renamed = await ResolveUniqueNamesAsync(list, _databaseService.NumberOfNameToleranceAsync);

                // --- Séparation insert / update ---
                var toUpdate = list.Where(t => t.Id != 0).ToList();

                // --- Transaction unique ---
                await _databaseService.UpdateRangeAsync(toUpdate);

                // Reset uniquement après succès global
                foreach (var tolerance in list)
                    tolerance.ClearDirty();

                return Result.Success();
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to save tolerances ", "", ex);
                return Result.Failure("Erreur lors de la sauvegarde.", ErrorCode.Unknown);
            }
        }
        public async Task<Result> UpdateToleranceAsync(Tolerance tolerance) =>
                        await UpdateTolerancesAsync(new[] { tolerance });

        // Supprime une tolérance.
        public Task DeleteToleranceAsync(Tolerance tolerance)
        {
            return _databaseService.DeleteToleranceAsync(tolerance);
        }


        #endregion

        #region Visualization 3D 

        public async Task<Result<List<ModelData>>> GetActivePartsModelDataAsync()
        {
            try
            {
                // Récupère toutes les pièces du modèle.
                var parts = await _databaseService.GetAllPartsAsync();

                // Vérifie l'état actif de chaque pièce.
                var activePartIds = new List<int>();
                Part? FixPart = await _databaseService.GetFixedPartAsync();

                foreach (var part in parts)
                {
                    // Récupère l'état IsActive depuis la base de données.
                    bool isActive = await _databaseService.GetIsActivePartAsync(part);

                    // Conserve uniquement les IDs des pièces actives.
                    if (isActive & !part.IsFixed)
                    {
                        activePartIds.Add(part.Id);
                    }
                }

                // Aucun part active : inutile d'interroger la base pour les ModelData.
                if (activePartIds.Count == 0)
                    return Result<List<ModelData>>.Success(new List<ModelData>());

                // Récupère les ModelData correspondant uniquement aux pièces actives.
                var existingDatas = await _databaseService.GetModelDataByPartIdsAsync(activePartIds);

                return Result<List<ModelData>>.Success(existingDatas);
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to get active parts model data asynchronously", "", ex);
                return Result<List<ModelData>>.Failure("Erreur lors du chargement des données du modèle.", ErrorCode.Unknown);
            }
        }

        public async Task<Result<List<Requirements>>> GetAllRequirementsAsync()
        {
            try
            {
                var requirements = await _databaseService.GetAllRequirementsAsync();
                return Result<List<Requirements>>.Success(requirements);
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to get all requirements", "", ex);
                return Result<List<Requirements>>.Failure("Erreur lors du chargement des données du modèle.", ErrorCode.Unknown);
            }
        }

        #endregion

        #region Helper

        /// <summary>
        /// Résout les noms en doublon dans <paramref name="toSave"/> en ajoutant un incrément.
        /// Vérifie à la fois la DB et les doublons internes à la liste.
        /// Ex: "Req" → "Req (1)", "Req (2)"...
        /// </summary>
        /// <param name="toSave">Liste d'entités à résoudre.</param>
        /// <param name="nameExistsAsync">Délégué vérifiant l'existence du nom en DB.</param>
        /// <returns>Noms modifiés — vide si aucun changement.</returns>
        private async Task<Dictionary<string, string>> ResolveUniqueNamesAsync<T>(
            List<T> toSave,
            Func<T, Task<bool>> nameExistsAsync)
            where T : INameResolvable
        {
            var resolvedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var renamedMap = new Dictionary<string, string>(); // baseName → candidate

            foreach (var entity in toSave)
            {
                var baseName = entity.Name;
                var candidate = baseName;
                int increment = 1;

                while (resolvedNames.Contains(candidate) || await nameExistsAsync(entity))
                {
                    candidate = $"{baseName} ({increment++})";
                    entity.Name = candidate; // ← mettre à jour avant le prochain check
                }

                if (candidate != baseName)
                    renamedMap[baseName] = candidate;

                resolvedNames.Add(candidate);
            }

            return renamedMap;
        }

        // Surcharge unitaire
        private async Task<Dictionary<string, string>> ResolveUniqueNamesAsync<T>(
            T toSave,
            Func<T, Task<bool>> nameExistsAsync)
            where T : INameResolvable
            => await ResolveUniqueNamesAsync(new List<T> { toSave }, nameExistsAsync);

        #endregion

    }
}
