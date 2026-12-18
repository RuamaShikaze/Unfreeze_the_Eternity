using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// A named point or region on a map: player spawn, enemy spawn, zone, objective, and so on.
    /// Slots reference stable cell ids, so moving a cell keeps the slot valid. Kind is an
    /// extensible string; see <see cref="MapSlotKinds"/> for conventions.
    /// </summary>
    public sealed class MapSlot
    {
        private readonly List<int> _cellIds;
        private ReadOnlyCollection<int> _view;

        internal MapSlot(string name, string kind, IEnumerable<int> cellIds, PropertyBag properties)
        {
            Name = name;
            Kind = kind;
            _cellIds = new List<int>(cellIds ?? Array.Empty<int>());
            _view = _cellIds.AsReadOnly();
            Properties = properties ?? new PropertyBag();
        }

        public string Name { get; private set; }

        public string Kind { get; internal set; }

        public IReadOnlyList<int> CellIds
        {
            get { return _view; }
        }

        public bool IsPoint
        {
            get { return _cellIds.Count == 1; }
        }

        public bool IsEmpty
        {
            get { return _cellIds.Count == 0; }
        }

        public bool ContainsCell(int cellId)
        {
            return _cellIds.Contains(cellId);
        }

        public PropertyBag Properties { get; }

        internal void Rename(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Slot name must be a non-empty string.", nameof(name));
            }
            Name = name;
        }

        internal void ReplaceCells(IEnumerable<int> cellIds)
        {
            _cellIds.Clear();
            _cellIds.AddRange(cellIds);
            _view = _cellIds.AsReadOnly();
        }

        public override string ToString()
        {
            return "Slot '" + Name + "' (" + Kind + ", " + _cellIds.Count + " cells)";
        }
    }
}
