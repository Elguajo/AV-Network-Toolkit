using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Views
{
    public partial class AddProfileDialog : Wpf.Ui.Controls.FluentWindow
    {
        public IpProfile? Result { get; private set; }
        internal System.Func<IpProfile, bool>? Commit { get; set; }
        internal System.Func<string>? CommitError { get; set; }

        private DialogViewModel _vm;

        public AddProfileDialog()
        {
            _vm = new DialogViewModel();
            InitializeComponent();
            DataContext = _vm;
        }

        public AddProfileDialog(IpProfile existing) : this(existing, editing: true) { }

        internal AddProfileDialog(IpProfile existing, bool editing)
        {
            _vm = new DialogViewModel
            {
                Name         = existing.Name,
                IpAddress    = existing.IpAddress,
                SubnetMask   = existing.SubnetMask,
                Gateway      = existing.Gateway,
                PrimaryDns   = existing.PrimaryDns,
                SecondaryDns = existing.SecondaryDns,
                IsDhcp       = existing.IsDhcp
            };
            InitializeComponent();
            DataContext = _vm;
            if (editing)
            {
                Title = Loc.Get("AddProfile.TitleEdit", "Profil Düzenle");
                DialogTitleBar.Title = Title;
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!_vm.IsValid)
            {
                _vm.ShowRequiredErrors();
                NotificationService.Warning(
                    Loc.Get("Validation.FillCorrectly", "Lütfen zorunlu alanları doğru doldurun."),
                    Loc.Get("Notify.MissingInfo", "Eksik Bilgi"));
                return;
            }

            Result = new IpProfile
            {
                Name         = _vm.Name.Trim(),
                IpAddress    = _vm.IpAddress.Trim(),
                SubnetMask   = _vm.SubnetMask.Trim(),
                Gateway      = _vm.Gateway.Trim(),
                PrimaryDns   = _vm.PrimaryDns.Trim(),
                SecondaryDns = _vm.SecondaryDns.Trim(),
                IsDhcp       = _vm.IsDhcp
            };

            if (Commit != null && !Commit(Result))
            {
                _vm.SaveError = CommitError?.Invoke() is { Length: > 0 } message ? message : Loc.Get("Storage.SaveFailed");
                return;
            }
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
            => DialogResult = false;
    }

    // ── Dialog ViewModel ────────────────────────────────────────────
    internal class DialogViewModel : INotifyPropertyChanged, IDataErrorInfo
    {
        private string _saveError = "";
        public string SaveError { get => _saveError; set { _saveError = value; OnPropertyChanged(); } }
        private string _name         = "";
        private string _ipAddress    = "";
        private string _subnetMask   = "255.255.255.0";
        private string _gateway      = "";
        private string _primaryDns   = "";
        private string _secondaryDns = "";
        private bool   _isDhcp;

        // Empty required fields are not flagged until the user tries to save,
        // so the dialog does not open covered in red. Malformed input is flagged
        // as soon as it is typed.
        private bool   _showRequired;

        public void ShowRequiredErrors()
        {
            _showRequired = true;
            OnPropertyChanged(string.Empty);   // re-query every field's error
        }

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsValid)); }
        }
        public string IpAddress
        {
            get => _ipAddress;
            set { _ipAddress = value; FieldsChanged(); }
        }
        public string SubnetMask
        {
            get => _subnetMask;
            set { _subnetMask = value; FieldsChanged(); }
        }
        public string Gateway
        {
            get => _gateway;
            set { _gateway = value; FieldsChanged(); }
        }
        public string PrimaryDns
        {
            get => _primaryDns;
            set { _primaryDns = value; FieldsChanged(); }
        }
        public string SecondaryDns
        {
            get => _secondaryDns;
            set { _secondaryDns = value; FieldsChanged(); }
        }
        public bool IsDhcp
        {
            get => _isDhcp;
            set { _isDhcp = value; FieldsChanged(); }
        }
        public bool IsStatic
        {
            get => !_isDhcp;
            set => IsDhcp = !value;
        }

        public bool IsValid
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Name)) return false;
                return LocalProfileValidation.IsValid(Profile)
                    && this[nameof(SubnetMask)].Length == 0;
            }
        }

        public string Error => "";
        public string this[string col]
        {
            get
            {
                switch (col)
                {
                    case nameof(Name):
                        return string.IsNullOrWhiteSpace(Name) && _showRequired
                            ? Loc.Get("Validation.NameRequired", "İsim zorunludur.")
                            : "";
                    case nameof(IpAddress):
                        if (IsDhcp || (string.IsNullOrEmpty(IpAddress) && !_showRequired)) return "";
                        return LocalProfileValidation.Error(Profile, nameof(IpProfile.IpAddress));
                    case nameof(SubnetMask):
                        return LocalProfileValidation.Error(Profile, nameof(IpProfile.SubnetMask));
                    case nameof(Gateway):
                        return LocalProfileValidation.Error(Profile, nameof(IpProfile.Gateway));
                    case nameof(PrimaryDns):
                        return LocalProfileValidation.Error(Profile, nameof(IpProfile.PrimaryDns));
                    case nameof(SecondaryDns):
                        return LocalProfileValidation.Error(Profile, nameof(IpProfile.SecondaryDns));
                }
                return "";
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private IpProfile Profile => new() { IsDhcp = IsDhcp, IpAddress = IpAddress, SubnetMask = SubnetMask,
            Gateway = Gateway, PrimaryDns = PrimaryDns, SecondaryDns = SecondaryDns };
        // IP/mask/gateway and primary/secondary DNS errors depend on each other.
        private void FieldsChanged() => OnPropertyChanged(string.Empty);
        void OnPropertyChanged([CallerMemberName] string? n = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }
}
