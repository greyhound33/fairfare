using System.Collections.ObjectModel;
using System.Text;
using System.Windows.Input;
using FairFare.BLL.Interfaces;
using FairFare.Domain.Entities;
using FairFare.Domain.Interfaces;

namespace FairFare.UI.ViewModels;

public sealed class ExpensesViewModel : ViewModelBase
{
    private readonly IFinancialService _financialService;
    private readonly Func<TripEvent> _getTrip;
    private readonly Func<bool> _saveAndRefresh;
    private readonly Action<string> _setError;
    private readonly Action _clearError;
    private readonly Action _openExpenseWindow;
    private readonly IAppLogger _logger;

    private string _expenseDescription = "Вечеря";
    private string _expenseAmount = "120";
    private string? _selectedPayer;
    private string _expenseSummary = string.Empty;

    public ObservableCollection<string> Payers { get; } = new();
    public ObservableCollection<SplitParticipantItem> SplitParticipants { get; } = new();

    public string ExpenseDescription { get => _expenseDescription; set => SetProperty(ref _expenseDescription, value); }
    public string ExpenseAmount { get => _expenseAmount; set => SetProperty(ref _expenseAmount, value); }
    public string? SelectedPayer { get => _selectedPayer; set => SetProperty(ref _selectedPayer, value); }
    public string ExpenseSummary { get => _expenseSummary; private set => SetProperty(ref _expenseSummary, value); }

    public ICommand AddExpenseCommand { get; }
    public ICommand OpenExpenseWindowCommand { get; }

    public ExpensesViewModel(
        IFinancialService financialService,
        Func<TripEvent> getTrip,
        Func<bool> saveAndRefresh,
        Action<string> setError,
        Action clearError,
        Action openExpenseWindow,
        IAppLogger logger)
    {
        _financialService = financialService;
        _getTrip = getTrip;
        _saveAndRefresh = saveAndRefresh;
        _setError = setError;
        _clearError = clearError;
        _openExpenseWindow = openExpenseWindow;
        _logger = logger;

        AddExpenseCommand = new RelayCommand(AddExpense);
        OpenExpenseWindowCommand = new RelayCommand(_openExpenseWindow);
    }

    public void Refresh(TripEvent trip)
    {
        var previousPayer = SelectedPayer;
        var previousSelections = SplitParticipants.ToDictionary(item => item.ParticipantId, item => item.IsSelected);

        Payers.Clear();
        SplitParticipants.Clear();

        foreach (var participant in trip.Participants)
        {
            Payers.Add(participant.Name);
            SplitParticipants.Add(new SplitParticipantItem
            {
                ParticipantId = participant.Id,
                Name = participant.Name,
                IsSelected = previousSelections.TryGetValue(participant.Id, out var wasSelected) ? wasSelected : true
            });
        }

        SelectedPayer = previousPayer is not null && Payers.Contains(previousPayer)
            ? previousPayer
            : Payers.FirstOrDefault();

        ExpenseSummary = BuildExpenseSummary(trip);
    }

    private static string BuildExpenseSummary(TripEvent trip)
    {
        if (trip.Expenses.Count == 0)
        {
            return "Витрат поки немає.";
        }

        var builder = new StringBuilder();
        foreach (var expense in trip.Expenses)
        {
            var payer = trip.Participants.Single(p => p.Id == expense.PayerId).Name;
            var debtors = expense.Shares
                .Select(share => trip.Participants.FirstOrDefault(p => p.Id == share.DebtorId)?.Name)
                .Where(name => name is not null);
            builder.AppendLine($"{expense.Description}: {UiText.FormatMoney(expense.TotalAmount)} — платник: {payer} (поділ: {string.Join(", ", debtors)})");
        }

        return builder.ToString();
    }

    private void AddExpense()
    {
        var trip = _getTrip();
        if (trip.Participants.Count == 0)
        {
            _setError("Додайте хоча б одного учасника, перш ніж створювати витрату.");
            return;
        }

        var description = ExpenseDescription.Trim();
        if (string.IsNullOrWhiteSpace(description))
        {
            _setError("Вкажіть опис витрати.");
            return;
        }

        if (!decimal.TryParse(ExpenseAmount, out var amount))
        {
            _setError("Сума витрати має бути числом.");
            return;
        }

        var payerName = SelectedPayer;
        if (string.IsNullOrWhiteSpace(payerName))
        {
            _setError("Оберіть платника.");
            return;
        }

        var payer = trip.Participants.Single(participant => participant.Name == payerName);
        var debtorIds = SplitParticipants
            .Where(item => item.IsSelected)
            .Select(item => item.ParticipantId)
            .ToList();

        try
        {
            _financialService.AddExpense(trip, description, amount, payer.Id, debtorIds);
            _clearError();
            _saveAndRefresh();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            _logger.Warn($"AddExpense validation failed: {ex.Message}");
            _setError(UiText.LocalizeError(ex.Message));
        }
    }

    public sealed class SplitParticipantItem : ViewModelBase
    {
        private bool _isSelected = true;

        public Guid ParticipantId { get; init; }
        public string Name { get; init; } = string.Empty;

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }
}