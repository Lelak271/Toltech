using System.Collections.ObjectModel;
using Toltech.App.Services;

namespace Toltech.App.Utilities
{
    public static class ObservableCollectionSyncExtensions
    {
        /// <summary>
        /// Applique un changement CRUD sur une collection.
        /// Compatible avec différents types d'identifiants (int, Guid, string...).
        /// </summary>
        public static void ApplyChange<T, TId>(
            this IList<T> collection,
            CrudOperation operation,
            IReadOnlyList<TId> ids,
            IReadOnlyList<T>? entities,
            Func<T, TId> getId,
            Action<T, T>? updateInPlace = null,
            Func<T, int>? getInsertIndex = null,
            Action<T>? afterUpdate = null,
            Action<T>? afterInsert = null)
        {
            ArgumentNullException.ThrowIfNull(collection);
            ArgumentNullException.ThrowIfNull(getId);

            switch (operation)
            {
                case CrudOperation.Deleted:

                    foreach (var id in ids)
                    {
                        var index = IndexOfId(collection, id, getId);

                        if (index >= 0)
                            collection.RemoveAt(index);
                    }

                    break;

                case CrudOperation.Added:
                case CrudOperation.Updated:

                    if (entities is null)
                        break;

                    foreach (var entity in entities)
                    {
                        var index = IndexOfId(collection, getId(entity), getId);

                        if (index < 0)
                        {
                            var insertAt = getInsertIndex?.Invoke(entity) ?? collection.Count;
                            collection.Insert(insertAt, entity);
                            afterInsert?.Invoke(entity);
                            continue;
                        }

                        var existing = collection[index];

                        if (!ReferenceEquals(existing, entity))
                        {
                            if (updateInPlace is not null)
                                updateInPlace(existing, entity);
                            else
                                collection[index] = entity;
                        }

                        afterUpdate?.Invoke(collection[index]);
                    }

                    break;
            }
        }

        /// <summary>
        /// Recherche un élément à partir de son identifiant.
        /// Compatible avec tous les types d'identifiants.
        /// </summary>
        private static int IndexOfId<T, TId>(
            IList<T> collection,
            TId id,
            Func<T, TId> getId)
        {
            var comparer = EqualityComparer<TId>.Default;

            for (var i = 0; i < collection.Count; i++)
            {
                if (comparer.Equals(getId(collection[i]), id))
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// Aligne une ObservableCollection sur une liste source.
        /// </summary>
        public static void SyncWith<T>(
            this ObservableCollection<T> target,
            IReadOnlyList<T> source)
            where T : class
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentNullException.ThrowIfNull(source);

            for (var i = 0; i < source.Count; i++)
            {
                var item = source[i];
                var current = target.IndexOf(item);

                if (current == -1)
                    target.Insert(i, item);
                else if (current != i)
                    target.Move(current, i);
            }

            var keep = new HashSet<T>(source);

            for (var i = target.Count - 1; i >= 0; i--)
            {
                if (!keep.Contains(target[i]))
                    target.RemoveAt(i);
            }
        }
    }
}