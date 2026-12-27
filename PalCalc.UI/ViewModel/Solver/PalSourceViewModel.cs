using CommunityToolkit.Mvvm.ComponentModel;
using PalCalc.Model;
using PalCalc.UI.ViewModel.SaveSelection;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PalCalc.UI.ViewModel.Solver
{
    public partial class PalSourceViewModel : ObservableObject
    {
        private SaveGameViewModel sourceSave;

        public PalSourceViewModel(SaveGameViewModel sourceSave, List<IPalSourceTreeSelection> initialTreeSelections)
        {
            this.sourceSave = sourceSave;
            PlayerSources = new PalSourceTreeViewModel(sourceSave.CachedValue);

            if (initialTreeSelections != null)
                PlayerSources.Selections = initialTreeSelections;

            PropertyChangedEventManager.AddHandler(PlayerSources, OnTreeSelectionChanged, nameof(PlayerSources.Selections));
            PropertyChangedEventManager.AddHandler(sourceSave.Customizations, OnCustomPalsChanged, nameof(sourceSave.Customizations.CustomContainers));
        }

        private void OnTreeSelectionChanged(object sender, PropertyChangedEventArgs e)
        {
            PersistedSelectionIds = null;
            OnPropertyChanged(nameof(AvailablePals));
        }

        private void OnCustomPalsChanged(object sender, PropertyChangedEventArgs e) =>
            OnPropertyChanged(nameof(AvailablePals));

        public PalSourceTreeViewModel PlayerSources { get; private set; }

        internal Action PrepareRefresh(PalCalc.UI.Model.CachedSaveGame snapshot)
        {
            var ids = SerializedSelectionIds.ToList();
            var selections = ids.Select(id => IPalSourceTreeSelection.SingleFromId(snapshot,id)).OfType<IPalSourceTreeSelection>().ToList();
            var updated = new PalSourceTreeViewModel(snapshot) { Selections = selections };
            return () =>
            {
                PropertyChangedEventManager.RemoveHandler(PlayerSources, OnTreeSelectionChanged, nameof(PlayerSources.Selections));
                PlayerSources = updated;
                PropertyChangedEventManager.AddHandler(updated, OnTreeSelectionChanged, nameof(PlayerSources.Selections));
                PersistedSelectionIds = ids;
                OnPropertyChanged(nameof(PlayerSources));
                OnPropertyChanged(nameof(AvailablePals));
            };
        }

        // a separate copy with the same selections and filters, so that changing it doesn't change this one
        public PalSourceViewModel Copy() =>
            new PalSourceViewModel(sourceSave, PlayerSources.Selections.ToList())
            {
                IncludeBasePals = IncludeBasePals,
                IncludeCustomPals = IncludeCustomPals,
                IncludeCagedPals = IncludeCagedPals,
                IncludeGlobalStoragePals = IncludeGlobalStoragePals,
                IncludeExpeditionPals = IncludeExpeditionPals,
            };

        // Keep source IDs that cannot currently be resolved against cached save data. They are
        // authoritative user input and must survive a cache refresh or a later rewrite.
        internal List<string> PersistedSelectionIds { get; set; }

        internal IEnumerable<string> SerializedSelectionIds =>
            PersistedSelectionIds ?? PlayerSources.Selections.Select(selection => selection.SerializedId);

        [NotifyPropertyChangedFor(nameof(AvailablePals))]
        [ObservableProperty]
        private bool includeBasePals = true;

        [NotifyPropertyChangedFor(nameof(AvailablePals))]
        [ObservableProperty]
        private bool includeCustomPals = true;

        [NotifyPropertyChangedFor(nameof(AvailablePals))]
        [ObservableProperty]
        private bool includeCagedPals = true;

        [NotifyPropertyChangedFor(nameof(AvailablePals))]
        [ObservableProperty]
        private bool includeGlobalStoragePals = true;

        [NotifyPropertyChangedFor(nameof(AvailablePals))]
        [ObservableProperty]
        private bool includeExpeditionPals = true;

        public IEnumerable<PalInstance> AvailablePals => Meadow.Boot.Scope(this,sourceSave);
    }
}
