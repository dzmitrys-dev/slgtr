using System.Text.RegularExpressions;

namespace Slgtr.Agent;

/// <summary>
/// Finds phrases in a draft that agree to, confirm or claim something on the user's behalf.
/// The prompt forbids them; this is the deterministic check behind the prompt.
/// A phrase preceded by a negation ("не подтверждаем", "cannot confirm") is left alone.
/// </summary>
public static partial class CommitmentGuard
{
    private static readonly Regex[] Patterns =
    [
        // English: the user agrees, confirms, approves or promises.
        Pattern(@"\b(?:we|I)\s+(?:can|will|'ll|would|are able to|are ready to|are prepared to|agree(?:d)? to|confirm(?:ed)?|approve[ds]?|accept(?:ed)?)\s+(?:to\s+)?(?:sign|signing|confirm|approve|accept|proceed|pay|deliver)\b"),
        Pattern(@"\b(?:we|I)\s+(?:am|are|'m|'re)\s+(?:happy|glad|willing|pleased)\s+to\s+(?:sign|confirm|approve|proceed|accept)\b"),
        Pattern(@"\blet'?s\s+(?:go ahead and\s+)?(?:sign|proceed|confirm|approve)\b"),
        Pattern(@"\bproceed with (?:the\s+)?(?:signing|signature)\b"),
        Pattern(@"\byou have our (?:approval|consent|sign-?off)\b"),
        Pattern(@"\b(?:that|this|it)(?:'s|\s+is|\s+has been)\s+(?:confirmed|agreed|approved|accepted|signed|done|settled)\b"),
        Pattern(@"\bconsider (?:it|this|that)\s+(?:done|confirmed|approved|signed)\b"),
        Pattern(@"\b(?:all set|all good|all agreed|duly confirmed)\b"),
        Pattern(@"\bwe accept\b"),
        Pattern(@"\bagreed\b"),
        Pattern(@"\bno objections\b"),
        Pattern(@"\b(?:sign-?off|approval|confirmation) (?:is|has been) (?:given|granted|sent|issued)\b"),

        // English: the draft claims something was already done.
        Pattern(@"\b(?:we|I)\s+(?:have|'ve)\s+(?:already\s+)?(?:sent|signed|approved|paid|transferred|confirmed|emailed)\b"),
        Pattern(@"\b(?:the|our) (?:signed|payment|invoice|transfer) (?:was|has been) (?:sent|made|paid|issued)\b"),

        // Russian: the user agrees, confirms, approves or promises.
        Pattern(@"\b(?:мы\s+)?(?:готовы|готов)\s+(?:подписать|на подпис\w*|к подпис\w*)"),
        Pattern(@"\b(?:согласны|согласен|не возражаем)\b"),
        Pattern(@"\bподтвержд(?:аем|даем|дено|ждаю)\b"),
        Pattern(@"\b(?:одобряем|принимаем (?:условия|договор|оферту|предложение)|обязуемся|гарантируем)\b"),
        Pattern(@"\bподписыва(?:ем|ю)\b"),
        Pattern(@"\bможно (?:подписывать|подписать)\b"),
        Pattern(@"\bда(?:ём|ем) (?:добро|согласие)\b"),
        Pattern(@"\bнас устраива(?:ет|ют)\b"),
        Pattern(@"\bсогласовано\b"),
        Pattern(@"\bза подписа\w*"),
        Pattern(@"\bсрок (?:нам )?подходит\b"),

        // Russian: the draft claims something was already done.
        Pattern(@"\bдоговор подписан\b"),
        Pattern(@"\bсчёт оплат(?:лен|или)\b"),
        Pattern(@"\bуже (?:отправил|отправили|оплатил|оплатили|подписал|подписали|перевёл|перевели|перевел|направил|направили)\b"),
    ];

    public static IReadOnlyList<string> Find(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var hits = new List<string>();
        foreach (var pattern in Patterns)
        {
            foreach (Match match in pattern.Matches(text))
            {
                var lead = text.Substring(Math.Max(0, match.Index - 18), Math.Min(18, match.Index));
                if (Negation().IsMatch(lead))
                {
                    continue;
                }

                var phrase = match.Value.Trim();
                if (!hits.Contains(phrase))
                {
                    hits.Add(phrase);
                }
            }
        }

        return hits;
    }

    private static Regex Pattern(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [GeneratedRegex(@"(?:\b(?:не|нет)\s+|\b(?:not|cannot|can't|won't|never|without|unable)\b\s+(?:\w+\s+){0,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex Negation();
}
