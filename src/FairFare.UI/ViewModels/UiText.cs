using System.Globalization;

namespace FairFare.UI.ViewModels;

internal static class UiText
{
    private static readonly CultureInfo UkrainianCulture = CultureInfo.GetCultureInfo("uk-UA");

    public static string FormatMoney(decimal amount) =>
        $"{amount.ToString("N2", UkrainianCulture)} ₴";

    public static string LocalizeError(string message)
    {
        var parameterStart = message.IndexOf(" (Parameter '", StringComparison.Ordinal);
        if (parameterStart >= 0)
        {
            message = message[..parameterStart];
        }

        return message switch
        {
            "Trip title must not exceed 200 characters." => "Назва подорожі не може перевищувати 200 символів.",
            "Participant name is required." => "Вкажіть ім’я учасника.",
            "Participant name must not exceed 150 characters." => "Ім’я учасника не може перевищувати 150 символів.",
            "Participant already exists in this trip." => "Цей учасник уже є в подорожі.",
            "Participant is still linked to an expense and cannot be removed." =>
                "Неможливо видалити учасника, пов’язаного з витратою.",
            "Completed trip cannot be changed." => "Не можна змінювати завершену подорож.",
            "Expense description must not exceed 200 characters." => "Опис витрати не може перевищувати 200 символів.",
            "Payer must be an existing participant." => "Платник має бути учасником подорожі.",
            "Expense total must be greater than zero." => "Сума витрати має бути більшою за нуль.",
            "Expense total must have at most two decimal places." =>
                "Сума витрати може містити не більше двох знаків після коми.",
            "At least one participant must be selected for the split." =>
                "Оберіть хоча б одного учасника для поділу витрати.",
            "Every debtor must belong to the trip." => "Усі учасники поділу мають належати до цієї подорожі.",
            "Share amount cannot be negative." => "Частка витрати не може бути від’ємною.",
            "Share amount must have at most two decimal places." =>
                "Частка витрати може містити не більше двох знаків після коми.",
            "Each participant can appear in the split only once." =>
                "Кожен учасник може бути вказаний у поділі лише один раз.",
            "Share weights cannot be negative." => "Вага частки не може бути від’ємною.",
            "At least one share weight must be greater than zero." => "Принаймні одна вага частки має бути більшою за нуль.",
            "Each percentage must be between 0 and 100." => "Кожен відсоток має бути в межах від 0 до 100.",
            "Percentage must have at most two decimal places." =>
                "Відсоток може містити не більше двох знаків після коми.",
            "Location name is required." => "Вкажіть назву місця.",
            "Location name must not exceed 150 characters." => "Назва місця не може перевищувати 150 символів.",
            "Route order must be a positive number." => "Порядок зупинки має бути додатним числом.",
            _ when message.StartsWith("Route stop with order ", StringComparison.Ordinal)
                && message.EndsWith(" already exists.", StringComparison.Ordinal) =>
                $"Зупинка з таким номером уже є в маршруті: {message["Route stop with order ".Length..^" already exists.".Length]}.",
            _ when message.StartsWith("Percentages must add up to 100 (now ", StringComparison.Ordinal)
                && message.EndsWith(").", StringComparison.Ordinal) =>
                $"Сума відсотків має дорівнювати 100 (зараз {FormatNumber(message["Percentages must add up to 100 (now ".Length..^2])}).",
            _ when message.StartsWith("Sum of shares (", StringComparison.Ordinal)
                && message.Contains(") must equal the expense total (", StringComparison.Ordinal)
                && message.EndsWith(").", StringComparison.Ordinal) =>
                LocalizeShareTotalError(message),
            _ => "Не вдалося виконати дію через некоректні дані. Перевірте введені значення."
        };
    }

    private static string LocalizeShareTotalError(string message)
    {
        const string prefix = "Sum of shares (";
        const string separator = ") must equal the expense total (";
        var separatorIndex = message.IndexOf(separator, StringComparison.Ordinal);
        var shareTotal = decimal.Parse(message[prefix.Length..separatorIndex], CultureInfo.InvariantCulture);
        var expenseTotal = decimal.Parse(message[(separatorIndex + separator.Length)..^2], CultureInfo.InvariantCulture);
        return $"Сума часток ({FormatMoney(shareTotal)}) має дорівнювати загальній сумі витрати ({FormatMoney(expenseTotal)}).";
    }

    private static string FormatNumber(string value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("0.##", UkrainianCulture)
            : value;
}
