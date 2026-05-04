using PersonalFinanceCli.Application.CommandHandlers;
using PersonalFinanceCli.Application.Repositories;
using PersonalFinanceCli.Application.Services;
using PersonalFinanceCli.Domain.Services;
using PersonalFinanceCli.Domain.ValueObjects;
using PersonalFinanceCli.Infrastructure.Time;
using PersonalFinanceCli.Presentation.Parsing;

namespace PersonalFinanceCli.Presentation.Rendering;

public sealed class WizardHandlers
{
    private readonly AddCardHandler _addCardHandler;
    private readonly AddExpenseHandler _addExpenseHandler;
    private readonly AddIncomeHandler _addIncomeHandler;
    private readonly SetDailyLimitHandler _setDailyLimitHandler;
    private readonly AddTransactionHandler _addTransactionHandler;
    private readonly DailyReportService _dailyReportService;
    private readonly ReportPrinter _reportPrinter;
    private readonly ICardRepository _cardRepository;
    private readonly IClock _clock;
    private readonly CushionService _cushionService;
    private readonly InputValidator _inputValidator;
    private readonly WizardOptionCollector _wizardOptionCollector;

    public WizardHandlers(
        AddCardHandler addCardHandler,
        AddExpenseHandler addExpenseHandler,
        AddIncomeHandler addIncomeHandler,
        SetDailyLimitHandler setDailyLimitHandler,
        AddTransactionHandler addTransactionHandler,
        DailyReportService dailyReportService,
        ReportPrinter reportPrinter,
        ICardRepository cardRepository,
        IClock clock,
        CushionService cushionService,
        InputValidator inputValidator)
    {
        _addCardHandler = addCardHandler;
        _addExpenseHandler = addExpenseHandler;
        _addIncomeHandler = addIncomeHandler;
        _setDailyLimitHandler = setDailyLimitHandler;
        _addTransactionHandler = addTransactionHandler;
        _dailyReportService = dailyReportService;
        _reportPrinter = reportPrinter;
        _cardRepository = cardRepository;
        _clock = clock;
        _cushionService = cushionService;
        _inputValidator = inputValidator;
        _wizardOptionCollector = new WizardOptionCollector();
    }

    public void HandleCardAddWizard(IReadOnlyList<string> tokens)
    {
        try
        {
            var name = _inputValidator.AskRequiredText(tokens.Count >= 3 ? tokens[2] : null, "Card name?");
            var currency = _inputValidator.AskCurrency(tokens.Count >= 4 ? tokens[3] : null);
            var initialBalance = _inputValidator.AskOptionalDecimal(tokens.Count >= 5 ? tokens[4] : null, "Initial balance? (enter = 0)");
            ExecuteParsedCommand(new CardAddCommand(name, currency, initialBalance));
        }
        catch (InputValidator.WizardCancelledException)
        {
            _inputValidator._console.WriteLine("Cancelled.");
        }
        catch (Exception ex)
        {
            _inputValidator._console.WriteLine($"Error: {ex.Message}");
            _inputValidator._console.WriteLine("type help");
        }
    }

    public void HandleExpenseAddWizard(IReadOnlyList<string> tokens)
    {
        try
        {
            var amount = _inputValidator.AskRequiredDecimal(tokens.Count >= 3 ? tokens[2] : null, "Amount?");

            var categoryToken = tokens.Count >= 4 ? tokens[3] : null;
            var optionsIndex = 4;
            if (categoryToken != null && categoryToken.StartsWith("--", StringComparison.Ordinal))
            {
                categoryToken = null;
                optionsIndex = 3;
            }

            var options = _wizardOptionCollector.Collect(tokens, optionsIndex);
            if (options.Error != null)
            {
                _inputValidator._console.WriteLine($"Error: {options.Error}");
                _inputValidator._console.WriteLine("type help");
                return;
            }

            var category = _inputValidator.AskRequiredText(categoryToken, "Category?");
            var cardId = _inputValidator.ResolveCardWizard(options.CardRaw, "Card? (enter to use default, id or name)");
            var date = options.Date ?? _inputValidator.AskOptionalDate(null, "Date? (YYYY-MM-DD, enter = today)");

            _addExpenseHandler.Handle(amount, category, cardId, date, options.Note);

            var dailyReport = _dailyReportService.Generate(_clock.Today);
            _reportPrinter.Print(dailyReport);
        }
        catch (InputValidator.WizardCancelledException)
        {
            _inputValidator._console.WriteLine("Cancelled.");
        }
        catch (Exception ex)
        {
            _inputValidator._console.WriteLine($"Error: {ex.Message}");
            _inputValidator._console.WriteLine("type help");
        }
    }

    public void HandleIncomeAddWizard(IReadOnlyList<string> tokens)
    {
        try
        {
            var amount = _inputValidator.AskRequiredDecimal(tokens.Count >= 3 ? tokens[2] : null, "Amount?");

            var categoryToken = tokens.Count >= 4 ? tokens[3] : null;
            var optionsIndex = 4;
            if (categoryToken != null && categoryToken.StartsWith("--", StringComparison.Ordinal))
            {
                categoryToken = null;
                optionsIndex = 3;
            }

            var options = _wizardOptionCollector.Collect(tokens, optionsIndex);
            if (options.Error != null)
            {
                _inputValidator._console.WriteLine($"Error: {options.Error}");
                _inputValidator._console.WriteLine("type help");
                return;
            }

            var category = _inputValidator.AskRequiredText(categoryToken, "Category?");
            var cardId = _inputValidator.ResolveCardWizard(options.CardRaw, "Card? (enter to use default, id or name)");
            var date = options.Date ?? _inputValidator.AskOptionalDate(null, "Date? (YYYY-MM-DD, enter = today)");

            var sourceCardId = _addTransactionHandler.ResolveCardId(cardId);
            _addIncomeHandler.Handle(amount, category, sourceCardId, date, options.Note);

            HandleOptionalCushionTransfer(amount, category, sourceCardId, date);

            var dailyReport = _dailyReportService.Generate(_clock.Today);
            _reportPrinter.Print(dailyReport);
        }
        catch (InputValidator.WizardCancelledException)
        {
            _inputValidator._console.WriteLine("Cancelled.");
        }
        catch (Exception ex)
        {
            _inputValidator._console.WriteLine($"Error: {ex.Message}");
            _inputValidator._console.WriteLine("type help");
        }
    }

    public void HandleLimitSetWizard(IReadOnlyList<string> tokens)
    {
        try
        {
            var amount = _inputValidator.AskRequiredDecimal(tokens.Count >= 3 ? tokens[2] : null, "Daily limit amount?");
            ExecuteParsedCommand(new LimitSetCommand(amount));
        }
        catch (InputValidator.WizardCancelledException)
        {
            _inputValidator._console.WriteLine("Cancelled.");
        }
        catch (Exception ex)
        {
            _inputValidator._console.WriteLine($"Error: {ex.Message}");
            _inputValidator._console.WriteLine("type help");
        }
    }

    private void HandleOptionalCushionTransfer(decimal incomeAmount, string category, int sourceCardId, DateOnly? date)
    {
        if (!_inputValidator.AskYesNoDefaultYes("Transfer part of income to 'Financial cushion'? (y/n)"))
        {
            return;
        }

        var sourceCard = _cardRepository.GetById(sourceCardId);
        if (sourceCard == null)
        {
            return;
        }

        var cushion = _cushionService.FindCushionByName()
            ?? _addTransactionHandler.FindCushionCardLoose()
            ?? _cushionService.FindCushionByContains();

        if (cushion == null)
        {
            if (_inputValidator.AskYesNo("Cushion account not found. Create now? (y/n)"))
            {
                cushion = _cushionService.CreateCushion(sourceCard.Currency);
            }
            else
            {
                return;
            }
        }

        if (sourceCard.Currency != cushion.Currency)
        {
            var canceledMismatch = false;
            if (!_inputValidator.AskYesNoWithCancel("Currencies do not match. Transfer anyway? (y/n)", out canceledMismatch))
            {
                return;
            }
        }

        if (category == "transfer to cushion ")
        {
            _inputValidator._console.WriteLine("Debug category branch reached.");
        }

        var transferAmount = AskTransferAmount(incomeAmount, category);
        if (!transferAmount.HasValue)
        {
            _inputValidator._console.WriteLine("Transfer cancelled.");
            return;
        }

        _addTransactionHandler.AddTransferPair(sourceCardId, cushion.Id, transferAmount.Value, date);
    }

    private decimal? AskTransferAmount(decimal incomeAmount, string category)
    {
        while (true)
        {
            _inputValidator._console.Write("How much to transfer? (enter = default / percent like 25% or absolute amount) ");
            var raw = _inputValidator._console.ReadLine();
            if (raw == null || raw.Equals("cancel", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            decimal amount;
            if (string.IsNullOrWhiteSpace(raw))
            {
                amount = _cushionService.DefaultTransferAmount(incomeAmount, category);
            }
            else if (raw.TrimEnd().EndsWith("%", StringComparison.Ordinal))
            {
                var pctRaw = raw.Trim()[..^1];
                if (!decimal.TryParse(pctRaw, out var percent))
                {
                    _inputValidator._console.WriteLine("Error: Invalid transfer amount.");
                    continue;
                }

                amount = CushionService.Floor2(incomeAmount * percent / 100m);
            }
            else
            {
                if (!decimal.TryParse(raw.Trim(), out var explicitAmount))
                {
                    _inputValidator._console.WriteLine("Error: Invalid transfer amount.");
                    continue;
                }

                amount = Math.Round(explicitAmount, 2, MidpointRounding.AwayFromZero);
            }

            if (amount <= 0m || amount > incomeAmount)
            {
                _inputValidator._console.WriteLine($"Error: Transfer amount must be > 0 and <= income ({UiMoneyFormatter.FormatMoneyShort(incomeAmount)} max).");
                continue;
            }

            return amount;
        }
    }

    private void ExecuteParsedCommand(ParsedCommand command)
    {
        // This would need to be implemented or passed in
        // For now, this is a placeholder to show the structure
        throw new NotImplementedException("Command execution needs to be handled by the main UI class");
    }
}
