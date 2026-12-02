using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using FairFare.BLL.Calculators;
using FairFare.Domain.Entities;

namespace FairFare.UI.ViewModels;

/// <summary>
/// Стан вікна «Нова витрата». Сам нічого не рахує: розподіл суми і перевірки
/// виконують ExpenseShareCalculator та ExpenseBuilder із шару бізнес-логіки.
/// </summary>
public sealed class ExpenseWindowViewModel : INotifyPropertyChanged
{
    private readonly TripEvent _trip;
    private readonly ExpenseShareCalculator _shareCalculator;
    private readonly ExpenseBuilder _expenseBuilder;

    private string _description = string.Empty;
    private string _amount = string.Empty;
    private ParticipantOption? _selectedPayer;
    private string _errorMessage = string.Empty;
    private bool _isUpdatingPreview;

    public ExpenseWindowViewModel(TripEvent trip)
        : this(trip, new ExpenseShareCalculator())
    {
    }

    public ExpenseWindowViewModel(TripEvent trip, ExpenseShareCalculator shareCalculator)
    {
        _trip = trip ?? throw new ArgumentNullException(nameof(trip));
        _shareCalculator = shareCalculator ?? throw new ArgumentNullException(nameof(shareCalculator));
        _expenseBuilder = new ExpenseBuilder(_shareCalculator);

        foreach (var participant in trip.Participants)
        {
            Payers.Add(new ParticipantOption(participant.Id, participant.Name));

            var row = new SplitRow(participant.Id, participant.Name) { IsIncluded = true };
            row.PropertyChanged += OnSplitRowChanged;
            SplitRows.Add(row);
        }

        CreateExpenseCommand = new RelayCommand(CreateExpense);
        SplitEquallyCommand = new RelayCommand(SplitEqually);

        UpdatePreview();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Вікно підписується на подію і закривається, коли витрату створено (скасування — кнопка з IsCancel).
    /// </summary>
    public event Action<bool>? CloseRequested;

    public ObservableCollection<ParticipantOption> Payers { get; } = new();
    public ObservableCollection<SplitRow> SplitRows { get; } = new();

    public ICommand CreateExpenseCommand { get; }
    public ICommand SplitEquallyCommand { get; }

    /// <summary>
    /// Витрата, створена після натискання «Створити витрату»; null, поки її немає.
    /// </summary>
    public Expense? CreatedExpense { get; private set; }

    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    public string Amount
    {
        get => _amount;
        set
        {
            if (SetProperty(ref _amount, value))
            {
                UpdatePreview();
            }
        }
    }

    public ParticipantOption? SelectedPayer
    {
        get => _selectedPayer;
        set
        {
            if (SetProperty(ref _selectedPayer, value))
            {
                OnPropertyChanged(nameof(HasPayer));
            }
        }
    }

    public bool HasPayer => SelectedPayer is not null;

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    private void SplitEqually()
    {
        var included = SplitRows.Where(row => row.IsIncluded).ToList();
        if (included.Count == 0)
        {
            ErrorMessage = "Оберіть хоча б одного учасника, між якими ділити витрату.";
            return;
        }

        // Ті самі правила округлення, що й для грошей: 100% на трьох = 33.34 + 33.33 + 33.33.
        var percentages = _shareCalculator.SplitEqually(100m, included.Select(row => row.ParticipantId));

        _isUpdatingPreview = true;
        foreach (var row in SplitRows)
        {
            var share = percentages.FirstOrDefault(p => p.DebtorId == row.ParticipantId);
            row.Percent = share is null ? string.Empty : share.Amount.ToString("0.##", CultureInfo.CurrentCulture);
        }

        _isUpdatingPreview = false;
        ErrorMessage = string.Empty;
        UpdatePreview();
    }

    private void CreateExpense()
    {
        if (string.IsNullOrWhiteSpace(Description))
        {
            ErrorMessage = "Введіть опис витрати.";
            return;
        }

        if (SelectedPayer is null)
        {
            ErrorMessage = "Оберіть, хто платив.";
            return;
        }

        if (!TryParseDecimal(Amount, out var total))
        {
            ErrorMessage = "Сума має бути числом, наприклад 250 або 99.90.";
            return;
        }

        try
        {
            var shares = CalculateShares(total, out var inputError);
            if (shares is null)
            {
                ErrorMessage = inputError;
                return;
            }

            CreatedExpense = _expenseBuilder.AddExpense(_trip, Description, total, SelectedPayer.ParticipantId, shares);
        }
        catch (ArgumentException ex)
        {
            // Без технічного хвоста " (Parameter 'percentages')", який .NET додає до повідомлення.
            ErrorMessage = ex.ParamName is null ? ex.Message : ex.Message.Replace($" (Parameter '{ex.ParamName}')", string.Empty);
            return;
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
            return;
        }

        ErrorMessage = string.Empty;
        CloseRequested?.Invoke(true);
    }

    /// <summary>
    /// Якщо відсотки не заповнені — сума ділиться порівну між обраними учасниками;
    /// якщо заповнені — за відсотками. Повертає null і текст помилки, якщо введення некоректне.
    /// </summary>
    private IReadOnlyList<ShareAmount>? CalculateShares(decimal total, out string error)
    {
        error = string.Empty;
        var included = SplitRows.Where(row => row.IsIncluded).ToList();

        if (included.Count == 0)
        {
            error = "Оберіть хоча б одного учасника, між якими ділити витрату.";
            return null;
        }

        if (included.All(row => string.IsNullOrWhiteSpace(row.Percent)))
        {
            return _shareCalculator.SplitEqually(total, included.Select(row => row.ParticipantId));
        }

        var percentages = new List<KeyValuePair<Guid, decimal>>();
        foreach (var row in included)
        {
            if (!TryParseDecimal(row.Percent, out var percent))
            {
                error = $"Вкажіть відсоток для учасника «{row.Name}» або натисніть «Поділити порівну».";
                return null;
            }

            percentages.Add(new KeyValuePair<Guid, decimal>(row.ParticipantId, percent));
        }

        return _shareCalculator.SplitByPercentages(total, percentages);
    }

    private void OnSplitRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is SplitRow row && e.PropertyName == nameof(SplitRow.IsIncluded) && !row.IsIncluded)
        {
            row.Percent = string.Empty;
        }

        if (e.PropertyName is nameof(SplitRow.IsIncluded) or nameof(SplitRow.Percent))
        {
            UpdatePreview();
        }
    }

    /// <summary>
    /// Показує біля кожного учасника, скільки він заплатить, коли введені дані вже коректні.
    /// </summary>
    private void UpdatePreview()
    {
        if (_isUpdatingPreview)
        {
            return;
        }

        _isUpdatingPreview = true;
        try
        {
            IReadOnlyList<ShareAmount>? shares = null;
            if (TryParseDecimal(Amount, out var total))
            {
                try
                {
                    shares = CalculateShares(total, out _);
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
                {
                    shares = null;
                }
            }

            foreach (var row in SplitRows)
            {
                var share = shares?.FirstOrDefault(s => s.DebtorId == row.ParticipantId);
                row.AmountPreview = share is null ? string.Empty : share.Amount.ToString("N2", CultureInfo.CurrentCulture) + " ₴";
            }
        }
        finally
        {
            _isUpdatingPreview = false;
        }
    }

    /// <summary>
    /// Приймає і крапку, і кому як десятковий роздільник.
    /// </summary>
    private static bool TryParseDecimal(string? text, out decimal value)
    {
        var normalized = (text ?? string.Empty).Trim().Replace(" ", string.Empty).Replace(',', '.');
        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public sealed record ParticipantOption(Guid ParticipantId, string Name);

    /// <summary>
    /// Рядок блоку «Поділити між»: чи бере учасник участь у витраті, його відсоток і сума.
    /// </summary>
    public sealed class SplitRow : INotifyPropertyChanged
    {
        private bool _isIncluded;
        private string _percent = string.Empty;
        private string _amountPreview = string.Empty;

        public SplitRow(Guid participantId, string name)
        {
            ParticipantId = participantId;
            Name = name;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public Guid ParticipantId { get; }
        public string Name { get; }

        public bool IsIncluded
        {
            get => _isIncluded;
            set => Set(ref _isIncluded, value);
        }

        public string Percent
        {
            get => _percent;
            set => Set(ref _percent, value);
        }

        public string AmountPreview
        {
            get => _amountPreview;
            set => Set(ref _amountPreview, value);
        }

        private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    private sealed class RelayCommand(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute();
    }
}
