namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A sequência legal de remanejamento das cotas reservadas de um
/// <see cref="ProcessoSeletivo"/> (cascata de remanejamento de cotas, UNI-REQ-0056) — a outra
/// metade da flag <see cref="Enums.RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento"/>
/// de <see cref="ModalidadeSelecionada"/>, que sozinha não diz qual é a sequência.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Uma cascata por processo</strong> (não por oferta de curso): a ordem
/// legal não muda de curso para curso, e modelá-la por oferta permitiria duas
/// ofertas do mesmo certame com ordens legais diferentes — estado que a lei não
/// admite. A cobertura (cascata de remanejamento de cotas, UNI-REQ-0056), essa sim, é validada por oferta, em
/// <c>CoberturaDaCascata.CausasDaCascata</c>.
/// </para>
/// <para>
/// A forma da cascata de remanejamento de cotas (UNI-REQ-0056) é validada aqui, na borda — ordens únicas/contíguas
/// por origem, sem destino repetido, limites de tamanho. O <em>conteúdo</em>
/// (vínculo com a regra versionada da cascata de remanejamento de cotas, UNI-REQ-0056 — o payload bate com o <c>declaracao_da_regra</c> da regra
/// referenciada) é responsabilidade do handler da Application, que resolve a
/// regra no catálogo antes de montar esta entidade.
/// </para>
/// </remarks>
public sealed class ConfiguracaoCascataRemanejamento : EntityBase, IParteDoProcesso
{
    /// <summary>Alinhado a <c>ConfiguracaoCascataRemanejamentoConfiguration</c> (varchar(60)).</summary>
    public const int FallbackMaxLength = 60;

    private const int MaxOrigens = 8;
    private const int MaxDestinos = 56;

    public Guid ProcessoSeletivoId { get; private set; }
    public ReferenciaRegra Regra { get; private set; } = null!;
    public string FallbackCodigo { get; private set; } = string.Empty;

    private readonly List<DestinoRemanejamento> _destinos = [];
    public IReadOnlyList<DestinoRemanejamento> Destinos => [.. OrdemDaConfiguracao.DestinosDaCascata(_destinos)];

    private ConfiguracaoCascataRemanejamento() { }

    /// <summary>
    /// Acumula toda violação independente em vez de retornar na primeira (ADR-0125) — as
    /// checagens de forma (fallback, limites de origens/destinos) e as de coerência por
    /// origem (ordem duplicada/não contígua, destino repetido) não dependem umas das
    /// outras; um payload que viola várias ao mesmo tempo reporta todas no mesmo lote. As
    /// mensagens não ecoam o código da origem (ADR-0023) — o chamador já sabe qual origem
    /// enviou, porque o <c>field</c> do erro é <c>"destinos"</c> em todos os casos aqui:
    /// nenhuma dessas violações é de um único item da lista (são cruzadas entre itens), então
    /// não há um índice único para apontar.
    /// </summary>
    public static Result<ConfiguracaoCascataRemanejamento> Criar(
        ReferenciaRegra regra, string fallbackCodigo, IReadOnlyList<DestinoRemanejamento> destinos)
    {
        ArgumentNullException.ThrowIfNull(regra);

        List<FieldError> erros = ValidarForma(fallbackCodigo, destinos);
        if (erros.Count > 0)
        {
            return Result<ConfiguracaoCascataRemanejamento>.ValidationFailure(erros);
        }

        ConfiguracaoCascataRemanejamento cascata = new() { Regra = regra, FallbackCodigo = fallbackCodigo };
        cascata.VincularDestinos(destinos);
        return Result<ConfiguracaoCascataRemanejamento>.Success(cascata);
    }

    private void VincularDestinos(IReadOnlyList<DestinoRemanejamento> destinos)
    {
        foreach (DestinoRemanejamento destino in destinos)
        {
            destino.VincularCascata(Id);
            _destinos.Add(destino);
        }
    }

    /// <summary>
    /// A validação de forma não depende da regra resolvida no catálogo — só de
    /// <paramref name="fallbackCodigo"/> e dos itens já parseados. Existe separada de
    /// <see cref="Criar"/> (que a chama internamente) para o handler poder confirmá-la
    /// **antes** de consultar o <c>regras_do_catalogo</c> (achado de revisão, ADR-0125 ponto 5:
    /// validação sempre precede I/O) — mesmo padrão já usado em <c>Campus.ValidarAtualizacao</c>/
    /// <c>Campus.Atualizar</c>.
    /// </summary>
    public static List<FieldError> ValidarForma(string fallbackCodigo, IReadOnlyList<DestinoRemanejamento> destinos)
    {
        ArgumentNullException.ThrowIfNull(destinos);

        List<FieldError> erros = [];
        ValidarFallback(fallbackCodigo, erros);

        HashSet<string> origens = destinos.Select(d => d.ModalidadeOrigemCodigo).ToHashSet(StringComparer.Ordinal);
        ValidarLimites(destinos.Count, origens.Count, erros);

        foreach (string origem in origens)
        {
            ValidarOrigem(origem, destinos, erros);
        }

        return erros;
    }

    private static void ValidarOrigem(
        string origem, IReadOnlyList<DestinoRemanejamento> destinos, List<FieldError> erros)
    {
        List<DestinoRemanejamento> daOrigem = [.. destinos
            .Where(d => string.Equals(d.ModalidadeOrigemCodigo, origem, StringComparison.Ordinal))
            .OrderBy(d => d.Ordem)];
        List<int> ordens = [.. daOrigem.Select(d => d.Ordem)];
        ValidarOrdensDuplicadas(ordens, erros);
        ValidarSequenciaContigua(ordens, erros);
        ValidarDestinosRepetidos(daOrigem, erros);
    }

    private static void ValidarOrdensDuplicadas(List<int> ordens, List<FieldError> erros)
    {
        if (ordens.Distinct().Count() != ordens.Count)
        {
            erros.Add(new("destinos", new DomainError(
                "ConfiguracaoCascataRemanejamento.OrdemDuplicadaNaOrigem",
                "Uma origem tem mais de um destino na mesma posição de ordem.")));
        }
    }

    private static void ValidarSequenciaContigua(List<int> ordens, List<FieldError> erros)
    {
        for (int indice = 0; indice < ordens.Count; indice++)
        {
            if (ordens[indice] != indice + 1)
            {
                erros.Add(new("destinos", new DomainError(
                    "ConfiguracaoCascataRemanejamento.OrdemNaoContigua",
                    "Uma origem tem uma sequência de ordens não contígua a partir de 1.")));
                break;
            }
        }
    }

    private static void ValidarDestinosRepetidos(List<DestinoRemanejamento> destinos, List<FieldError> erros)
    {
        List<string> codigos = [.. destinos.Select(d => d.ModalidadeDestinoCodigo)];
        if (codigos.Distinct(StringComparer.Ordinal).Count() != codigos.Count)
        {
            erros.Add(new("destinos", new DomainError(
                "ConfiguracaoCascataRemanejamento.DestinoDuplicado",
                "Uma origem repete o mesmo destino mais de uma vez.")));
        }
    }

    /// <summary>
    /// Fallback e limites de contagem não dependem de os itens terem passado por
    /// <see cref="DestinoRemanejamento.Criar"/> — só do código de fallback cru e da
    /// contagem/origens dos itens do payload, malformados ou não. Quando algum item falha
    /// individualmente, o chamador (o handler) não tem uma <see cref="IReadOnlyList{T}"/> de
    /// <see cref="DestinoRemanejamento"/> válida para passar a <see cref="Criar"/> — mas essas
    /// violações continuam detectáveis e não podem desaparecer do lote só porque outro item
    /// também falhou (achado de revisão).
    /// </summary>
    public static List<FieldError> ValidarFallbackELimitesIndependentesDeItens(
        string? fallbackCodigo, int totalDestinos, IEnumerable<string?> origensCodigosBrutos)
    {
        ArgumentNullException.ThrowIfNull(origensCodigosBrutos);

        List<FieldError> erros = [];
        ValidarFallback(fallbackCodigo, erros);

        int totalOrigens = origensCodigosBrutos
            .Where(codigo => !string.IsNullOrWhiteSpace(codigo))
            .Distinct(StringComparer.Ordinal)
            .Count();
        ValidarLimites(totalDestinos, totalOrigens, erros);

        return erros;
    }

    private static void ValidarFallback(string? fallbackCodigo, List<FieldError> erros)
    {
        if (string.IsNullOrWhiteSpace(fallbackCodigo) || fallbackCodigo.Length > FallbackMaxLength || !FormatoDoCodigo.TemFormatoValido(fallbackCodigo))
        {
            erros.Add(new("fallbackCodigo", new DomainError(
                "ConfiguracaoCascataRemanejamento.FallbackObrigatorio",
                $"Informe o código do destino final com até {FallbackMaxLength} caracteres, começando com letra maiúscula e usando letras maiúsculas, números ou sublinhados isolados.")));
        }
    }

    private static void ValidarLimites(int totalDestinos, int totalOrigens, List<FieldError> erros)
    {
        ValidarPresencaDeDestinos(totalDestinos, erros);
        ValidarQuantidadeDeOrigens(totalOrigens, erros);
        ValidarQuantidadeDeDestinos(totalDestinos, erros);
    }

    private static void ValidarPresencaDeDestinos(int total, List<FieldError> erros)
    {
        if (total == 0)
        {
            erros.Add(new("destinos", new DomainError(
                "ConfiguracaoCascataRemanejamento.SemDestinos",
                "A ordem de remanejamento precisa de ao menos um destino.")));
        }
    }

    private static void ValidarQuantidadeDeOrigens(int total, List<FieldError> erros)
    {
        if (total > MaxOrigens)
        {
            erros.Add(new("destinos", new DomainError(
                "ConfiguracaoCascataRemanejamento.ExcedeLimiteDeOrigens",
                $"A ordem de remanejamento não pode declarar mais de {MaxOrigens} origens.")));
        }
    }

    private static void ValidarQuantidadeDeDestinos(int total, List<FieldError> erros)
    {
        if (total > MaxDestinos)
        {
            erros.Add(new("destinos", new DomainError(
                "ConfiguracaoCascataRemanejamento.ExcedeLimiteDeDestinos",
                $"A ordem de remanejamento não pode declarar mais de {MaxDestinos} destinos.")));
        }
    }

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) =>
        ProcessoSeletivoId = processoSeletivoId;
}
