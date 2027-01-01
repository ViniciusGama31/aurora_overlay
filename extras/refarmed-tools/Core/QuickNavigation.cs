using System.Globalization;

namespace Refarmed.Tools;

/// <summary>Referência navegável. Não guarda uma ação, um valor do jogo nem texto de eventos secretos.</summary>
public sealed record QuickDestination(string Id, string Title, string Group, string Keywords = "")
{
    public override string ToString() => $"{Title}  ·  {Group}";
}

/// <summary>
/// A busca usa os mesmos identificadores do painel. As palavras adicionais e os rótulos podem
/// mudar sem quebrar um retorno, uma tecla configurada ou um favorito.
/// </summary>
public sealed class QuickCatalog
{
    private static readonly CompareInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    private readonly Dictionary<string, QuickDestination> entries;

    public QuickCatalog(IEnumerable<QuickDestination> destinations) =>
        entries = destinations.ToDictionary(x => x.Id, StringComparer.Ordinal);

    public QuickDestination? Resolve(string id) => entries.GetValueOrDefault(id);

    /// <summary>Todos os termos devem casar. Priorizar o título literal e, depois, prefixos e sinônimos.</summary>
    public QuickDestination[] Search(string text, string? group = null)
    {
        string query = text.Trim();
        string[] terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        bool Contains(string field, string term) => Portuguese.IndexOf(field, term, Options) >= 0;
        int Rank(QuickDestination item) => Portuguese.Compare(item.Title, query, Options) == 0 ? 0 :
            Portuguese.IsPrefix(item.Title, query, Options) ? 1 : Contains(item.Title, query) ? 2 : 3;
        var matches = entries.Values.Where(item => group == null || group == item.Group);
        if (terms.Length == 0) return matches.ToArray();
        return matches.Where(item => terms.All(term =>
                Contains(item.Title, term) || Contains(item.Group, term) || Contains(item.Keywords, term)))
            .OrderBy(Rank).ToArray();
    }
}

/// <summary>Estado de consulta sem referência aos controles ou à instância de jogo anterior.</summary>
public sealed record QuickVisit(string Id, string Query = "", string? Filter = null, string? Selection = null,
    double Offset = 0, double InnerOffset = 0, bool FavoritesOnly = false, int Page = 0)
{
    /// <summary>A lista pode ter mudado. Nunca selecione outro objeto no lugar do anterior.</summary>
    public QuickVisit Limit(IEnumerable<string> ids, double maximumOffset)
    {
        bool removed = Selection is not null && !ids.Contains(Selection);
        return this with
        {
            Selection = removed ? null : Selection,
            InnerOffset = removed || !double.IsFinite(InnerOffset) ? 0 : Math.Clamp(InnerOffset, 0, Math.Max(0, maximumOffset))
        };
    }
}

/// <summary>Voltar guarda a origem. Recentes guarda apenas IDs. Nenhum dos dois guarda comandos.</summary>
public sealed class QuickNavigation
{
    private readonly List<QuickVisit> previous = [];
    private readonly List<string> recent = [];
    public IReadOnlyList<string> Recent => recent;
    public bool CanGoBack => previous.Count > 0;

    public void Enter(string id, QuickVisit? origin, bool remember)
    {
        if (origin is not null && origin.Id != id && (previous.Count == 0 || previous[^1] != origin))
        {
            if (previous.Count == 50) previous.RemoveAt(0);
            previous.Add(origin);
        }
        if (!remember) return;
        recent.Remove(id);
        recent.Insert(0, id);
        if (recent.Count > 12) recent.RemoveAt(12);
    }

    public QuickVisit? Back()
    {
        if (previous.Count == 0) return null;
        var destination = previous[^1];
        previous.RemoveAt(previous.Count - 1);
        return destination;
    }

    public void Reset()
    {
        previous.Clear();
        recent.Clear();
    }
}

/// <summary>
/// O estado desejado é fixado ao desenhar o botão. Um pedido repetido não alterna o efeito.
/// Uma leitura ausente só permite interromper um efeito que já pertence àquela sessão.
/// </summary>
public enum EffectDecision { Invalid, NoChange, Start, Stop }

public static class QuickEffects
{
    public static EffectDecision Decide(bool sameSession, bool readable, bool active, bool requested)
    {
        if (!sameSession) return EffectDecision.Invalid;
        if (requested == active) return EffectDecision.NoChange;
        if (!requested) return EffectDecision.Stop;
        return readable ? EffectDecision.Start : EffectDecision.Invalid;
    }
}
