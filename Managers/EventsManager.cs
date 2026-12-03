using Toltech.App.Models;
using static Toltech.App.Models.NodesDefinition;

namespace Toltech.App.Services
{

    public enum EventSource { Tree, Data, Req, Part, Model, Arrow }

    public enum CrudOperation { Added, Updated, Deleted, Move }

    #region Event TreeView
    // — event générique nœud modifié

    public sealed record NodeChangedMessage(
            NodeType Type,
            CrudOperation Operation,
            int LinkedOriginalId,
            string NewName,
            EventSource Source);

    public sealed record NodeDoubleClickedMessage(
            NodeType Type,
            int LinkedOriginalId,
            EventSource Source,
            int IdNode = 0);


    public sealed record NodeDragDropMessage(
        IReadOnlyList<NodesDefinition> RequirementSourceNodes,
        NodesDefinition? TargetNode);

    #endregion

    public sealed record ModelOpenedMessage(string Path);
    public sealed record PartChangedMessage(
            CrudOperation Operation,
            IReadOnlyList<int> PartIds,
            IReadOnlyList<Part>? Entities = null,
            EventSource Source = EventSource.Part)
    {
        public static PartChangedMessage Single(CrudOperation op, Part part)
            => new(op, new[] { part.Id }, new[] { part });

        public static PartChangedMessage SingleId(CrudOperation op, int id, EventSource sc = EventSource.Part)
            => new(op, new[] { id }, null, sc);

        // Plusieurs éléments (on a les entités)
        public static PartChangedMessage Many(CrudOperation op, IReadOnlyList<Part> parts)
            => new(op, parts.Select(p => p.Id).ToList(), parts);

        // Plusieurs éléments (ids seulement)
        public static PartChangedMessage Many(CrudOperation op, IReadOnlyList<int> partIds)
            => new(op, partIds);

    }
    public sealed record RequirementChangedMessage(
        CrudOperation Operation,
        IReadOnlyList<int> ReqIds,
        IReadOnlyList<Requirements>? Entities = null)
    {
        public static RequirementChangedMessage Single(CrudOperation op, Requirements req)
            => new(op, [req.Id_req], [req]);

        public static RequirementChangedMessage SingleId(CrudOperation op, int id)
            => new(op, [id]);

        public static RequirementChangedMessage Many(CrudOperation op, IReadOnlyList<Requirements> reqs)
            => new(op, reqs.Select(r => r.Id_req).ToArray(), reqs);

        public static RequirementChangedMessage ManyIds(CrudOperation op, IReadOnlyList<int> reqIds)
            => new(op, reqIds);
    }
    public sealed record DataChangedMessage(
        CrudOperation Operation,
        IReadOnlyList<int> DataIds,
        IReadOnlyList<ModelData>? Entities = null)
    {
        public static DataChangedMessage Single(CrudOperation op, ModelData data)
            => new(op, [data.Id], [data]);

        public static DataChangedMessage SingleId(CrudOperation op, int id)
            => new(op, [id]);

        public static DataChangedMessage Many(CrudOperation op, IReadOnlyList<ModelData> datas)
            => new(op, datas.Select(d => d.Id).ToArray(), datas);

        public static DataChangedMessage ManyIds(CrudOperation op, IReadOnlyList<int> dataIds)
            => new(op, dataIds);
    }
    public class ModelMetaChangedEvent
    {
        public Guid ModelId { get; set; }
        public int? PartCount { get; set; }
        public int? ReqCount { get; set; }
    }

    public sealed record ModelMetaChangedMessage(
    CrudOperation Operation,
    IReadOnlyList<Guid> ModelIds,
    IReadOnlyList<ModelMeta>? Entities = null)
    {
        public static ModelMetaChangedMessage Single(CrudOperation op, ModelMeta model)
            => new(op, [model.IdModel], [model]);

        public static ModelMetaChangedMessage SingleId(CrudOperation op, Guid id)
            => new(op, [id]);

    }

    public sealed record ModelCountsChangedMessage(Guid ModelId, int? PartCount, int? ReqCount);

    /// <summary>
    /// Pendant de NodeChangedEvent pour les modifications faites depuis la vue 3D
    /// (VSTWindow / V3DViewModel) sur une flèche, donc sur le ModelData qui lui est lié.
    ///
    /// Pour le moment cet event est seulement ENVOYÉ, via
    /// RaiseArrowChangedAsync(new ArrowChangedEvent { ... }).
    /// Personne ne l'écoute encore côté services : l'application au ModelData en base
    /// (SQLite) sera branchée dans un second temps, comme convenu.
    /// </summary>
    public class ArrowChangedEvent
    {
        /// <summary>Created / Updated / Deleted... même enum CrudOperation que pour NodeChangedEvent.</summary>
        public CrudOperation Operation { get; set; }

        /// <summary>Id du ModelData impacté (== ArrowVisual3D.LinkedOriginalId).</summary>
        public int? LinkedOriginalId { get; set; }

        /// <summary>
        /// Snapshot du ModelData après modification. Volontairement l'objet complet plutôt
        /// qu'un champ unique façon NodeChangedEvent.NewName : une flèche peut être modifiée
        /// sur plusieurs axes à la fois (position, vecteur, pièce liée...). Un futur listener
        /// pourra comparer avec l'existant en base pour ne persister que ce qui a changé.
        /// </summary>
        public ModelData NewValue { get; set; } // TODO: adapte au namespace réel de ModelData si besoin d'un using explicite

        /// <summary>TODO: ajoute le membre "Viewer3D" à ton enum EventSource existant (à côté de Tree, etc.).</summary>
        public EventSource Source { get; set; } = EventSource.Arrow;

        public static event Func<ArrowChangedEvent, Task> ArrowChanged;
    }

    /// <summary>
    /// Données de la tolérance choisie dans la fenêtre de sélection de la base de données.
    /// (Auparavant imbriquée dans SelectFloatingPanelDB.)
    /// </summary>
    public class ToleranceSelectedEventArgs : EventArgs
    {
        public string ToleranceName { get; set; } = string.Empty;
        public string ToleranceDescription { get; set; } = string.Empty;
        public string ToleranceValue { get; set; } = string.Empty;
        public int ToleranceID { get; set; }
    }



}
