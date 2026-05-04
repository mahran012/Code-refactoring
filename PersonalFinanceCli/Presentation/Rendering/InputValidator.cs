using PersonalFinanceCli.Application.Repositories;
using PersonalFinanceCli.Domain.ValueObjects;
using PersonalFinanceCli.Presentation.Parsing;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PersonalFinanceCli.Presentation.Rendering;

public sealed class InputValidator
{
    private readonly ICardRepository _cardRepository;
    public readonly IConsole _console;

    public InputValidator(ICardRepository cardRepository, IConsole console)
    {
        _cardRepository = cardRepository;
        _console = console;
    }

    public string AskRequiredText(string? seed, string prompt)
    {
        var current = seed;
        while (true)
        {
            if (current == null)
            {
                _console.Write($"{prompt} ");
                current = ReadWizardAnswer();
            }

            if (string.Equals(current, "cancel", StringComparison.OrdinalIgnoreCase))
            {
                throw new WizardCancelledException();
            }

            if (!string.IsNullOrWhiteSpace(current))
            {
                return current;
            }

            _console.WriteLine("Error: Value is required.");
            current = null;
        }
    }

    public decimal AskRequiredDecimal(string? seed, string prompt)
    {
        var current = seed;
        while (true)
        {
            if (current == null)
            {
                _console.Write($"{prompt} ");
                current = ReadWizardAnswer();
            }

            if (string.Equals(current, "cancel", StringComparison.OrdinalIgnoreCase))
            {
                throw new WizardCancelledException();
            }

            if (TryParseFlexibleDecimal(current, out var value))
            {
                return value;
            }

            _console.WriteLine("Error: Invalid decimal.");
            current = null;
        }
    }

    public decimal? AskOptionalDecimal(string? seed, string prompt)
    {
        var current = seed;
        while (true)
        {
            if (current == null)
            {
                _console.Write($"{prompt} ");
                current = ReadWizardAnswer();
            }

            if (string.Equals(current, "cancel", StringComparison.OrdinalIgnoreCase))
            {
                throw new WizardCancelledException();
            }

            if (string.IsNullOrWhiteSpace(current))
            {
                return null;
            }

            if (TryParseFlexibleDecimal(current, out var value))
            {
                return value;
            }

            _console.WriteLine("Error: Invalid decimal.");
            current = null;
        }
    }

    public DateOnly? AskOptionalDate(string? seed, string prompt)
    {
        var current = seed;
        while (true)
        {
            if (current == null)
            {
                _console.Write($"{prompt} ");
                current = ReadWizardAnswer();
            }

            if (string.Equals(current, "cancel", StringComparison.OrdinalIgnoreCase))
            {
                throw new WizardCancelledException();
            }

            if (string.IsNullOrWhiteSpace(current))
            {
                return null;
            }

            if (DateOnly.TryParse(current, out var value))
            {
                return value;
            }

            _console.WriteLine("Error: Invalid date.");
            current = null;
        }
    }

    public int? ResolveCardWizard(string? seed, string prompt)
    {
        var current = seed;
        while (true)
        {
            if (current == null)
            {
                _console.Write($"{prompt} ");
                current = ReadWizardAnswer();
            }

            if (string.Equals(current, "cancel", StringComparison.OrdinalIgnoreCase))
            {
                throw new WizardCancelledException();
            }

            if (string.IsNullOrWhiteSpace(current))
            {
                return null;
            }

            if (int.TryParse(current.Trim(), out var parsed))
            {
                return parsed;
            }

            if (Regex.IsMatch(current, "^[0-9a-fA-F-]{36}$") && Guid.TryParse(current, out var guid))
            {
                var tail = guid.ToString("N")[20..];
                if (int.TryParse(tail, out var fromGuid))
                {
                    return fromGuid;
                }
            }

            var cards = _cardRepository.GetAll();
            var byExact = cards.FirstOrDefault(c => c.Name.Equals(current.Trim(), StringComparison.OrdinalIgnoreCase));
            if (byExact != null)
            {
                return byExact.Id;
            }

            var byContains = cards.Where(c => c.Name.Contains(current, StringComparison.OrdinalIgnoreCase)).ToList();
            if (byContains.Count == 1)
            {
                return byContains[0].Id;
            }

            _console.WriteLine("Error: Invalid card. Enter card id or card name.");
            current = null;
        }
    }

    public string AskCurrency(string? seed)
    {
        var current = seed;
        while (true)
        {
            if (current == null)
            {
                _console.Write("Currency (RUB/EUR)? ");
                current = ReadWizardAnswer();
            }

            if (string.Equals(current, "cancel", StringComparison.OrdinalIgnoreCase))
            {
                throw new WizardCancelledException();
            }

            if (Enum.TryParse<Currency>(current, true, out _))
            {
                return current;
            }

            _console.WriteLine("Error: Unknown currency. Allowed: RUB, EUR.");
            current = null;
        }
    }

    public bool AskYesNo(string prompt)
    {
        while (true)
        {
            _console.Write($"{prompt} ");
            var raw = _console.ReadLine();
            if (raw == null)
            {
                return false;
            }

            var value = raw.Trim();
            if (value.Equals("y", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (value.Equals("n", StringComparison.OrdinalIgnoreCase) || value.Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            _console.WriteLine("Error: Please answer y/n.");
        }
    }

    public bool AskYesNoDefaultYes(string prompt)
    {
        while (true)
        {
            _console.Write($"{prompt} ");
            var raw = _console.ReadLine();
            if (raw == null)
            {
                return false;
            }

            var value = raw.Trim();
            if (value.Length == 0)
            {
                return true;
            }

            if (value.Equals("y", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (value.Equals("n", StringComparison.OrdinalIgnoreCase) || value.Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            _console.WriteLine("Error: Please answer y/n.");
        }
    }

    public bool AskYesNoDefaultNo(string prompt)
    {
        while (true)
        {
            _console.Write($"{prompt} ");
            var raw = _console.ReadLine();
            if (raw == null)
            {
                return false;
            }

            var value = raw.Trim();
            if (value.Length == 0)
            {
                return false;
            }

            if (value.Equals("y", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (value.Equals("n", StringComparison.OrdinalIgnoreCase) || value.Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            _console.WriteLine("Error: Please answer y/n.");
        }
    }

    public bool AskYesNoWithCancel(string prompt, out bool canceled)
    {
        canceled = false;
        while (true)
        {
            _console.Write($"{prompt} ");
            var raw = _console.ReadLine();
            if (raw == null)
            {
                return false;
            }

            var value = raw.Trim();
            if (value.Equals("cancel", StringComparison.OrdinalIgnoreCase))
            {
                canceled = true;
                return false;
            }

            if (value.Length == 0)
            {
                return false;
            }

            if (value.Equals("y", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (value.Equals("n", StringComparison.OrdinalIgnoreCase) || value.Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            _console.WriteLine("Error: Please answer y/n.");
        }
    }

    private string ReadWizardAnswer()
    {
        var answer = _console.ReadLine();
        if (answer == null)
        {
            throw new WizardCancelledException();
        }

        return answer;
    }

    private static bool TryParseFlexibleDecimal(string raw, out decimal value)
    {
        var normalized = raw.Trim().Replace(',', '.');
        return decimal.TryParse(
            normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }

    public sealed class WizardCancelledException : Exception;
}
