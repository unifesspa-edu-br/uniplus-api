namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;

/// <summary>
/// A configuração da derivação de um dado num processo: o código do dado derivado e a
/// lista de regras que o resolvem. É a forma persistida da regra que o binding
/// <c>REGRA_DE_CALCULO:{codigoDoDado}</c> referencia.
/// </summary>
/// <remarks>
/// <para>
/// Só é editável antes da primeira publicação (processo em rascunho), como a coleta de dados.
/// </para>
/// <para>
/// A validação aqui é <b>estrutural</b> — forma das condições, unicidade da ordem das regras. A
/// validação <b>semântica</b> (o dado alvo é derivado com binding de regra; os dados citados e o
/// código contribuído pertencem ao vocabulário e ao domínio) depende de dados cross-módulo e é da
/// Application, no comando que define a regra.
/// </para>
/// </remarks>
public sealed class ConfiguracaoDerivacaoDado : EntityBase, IParteDoProcesso
{
    private readonly List<RegraDerivacaoConfigurada> _regras = [];

    public Guid ProcessoSeletivoId { get; private set; }

    /// <summary>Código do dado derivado que estas regras resolvem.</summary>
    public string CodigoDado { get; private set; } = string.Empty;

    public IReadOnlyList<RegraDerivacaoConfigurada> Regras => [.. OrdemDaConfiguracao.RegrasDoCalculo(_regras)];

    /// <summary>
    /// Códigos dos dados citados nos predicados <c>quando</c> de todas as regras, sem repetição — a
    /// lista de dependências da derivação. Recomputada dos citados, nunca persistida (§927), e usada
    /// como aresta de <see cref="Enums.MotivoDaDependencia.CalculaDado"/> no grafo conjunto (§928, §6).
    /// </summary>
    public IReadOnlyCollection<string> DadosCitados =>
        [.. _regras
            .SelectMany(static r => r.Condicoes)
            .Select(static c => c.Dado)
            .Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// Derivado booleano: nenhuma regra contribui código, e a ativa torna o derivado verdadeiro
    /// (ADR-0136). A forma recusa a configuração que mistura regras com e sem código.
    /// </summary>
    public bool Booleano => _regras.TrueForAll(static r => r.Contribui is null);

    /// <summary>Pares (dado derivado, código contribuído) das regras que contribuem código.</summary>
    public IEnumerable<(string Dado, string Valor)> CodigosContribuidos =>
        _regras.Where(static r => r.Contribui is not null).Select(r => (CodigoDado, r.Contribui!));

    private ConfiguracaoDerivacaoDado() { }

    /// <summary>
    /// Acumula toda violação independente em vez de retornar na primeira (ADR-0125) — código do
    /// dado, presença de regras e unicidade de ordem não dependem uns dos outros. A mensagem de
    /// ordem duplicada não ecoa mais a ordem nem o código do dado (ADR-0023).
    /// </summary>
    public static Result<ConfiguracaoDerivacaoDado> Criar(
        string codigoDado,
        IReadOnlyList<RegraDerivacaoConfigurada>? regras)
    {
        IReadOnlyList<RegraDerivacaoConfigurada> lista = regras ?? [];
        List<FieldError> erros = ValidarFormaBasica(codigoDado, [.. lista.Select(static r => (r.Ordem, r.Contribui))]);
        if (erros.Count > 0)
        {
            return Result<ConfiguracaoDerivacaoDado>.ValidationFailure(erros);
        }

        ConfiguracaoDerivacaoDado config = new() { CodigoDado = codigoDado };
        config.AdicionarRegras(lista);
        return Result<ConfiguracaoDerivacaoDado>.Success(config);
    }

    private void AdicionarRegras(IEnumerable<RegraDerivacaoConfigurada> regras)
    {
        foreach (RegraDerivacaoConfigurada regra in regras)
        {
            regra.VincularConfiguracao(Id);
            _regras.Add(regra);
        }
    }

    /// <summary>
    /// Código do dado, presença de regras, unicidade de ordem e regras com e sem código misturadas
    /// não dependem do vocabulário cross-módulo nem das regras já resolvidas — só do código cru e
    /// das ordens e contribuições brutas do payload. Existe separada para o handler poder
    /// confirmar a forma de TODAS as configurações numa primeira passada, antes de resolver o
    /// catálogo (mesmo padrão de <c>FormaDoItem.ValidarFormaBasica</c>).
    /// </summary>
    public static List<FieldError> ValidarFormaBasica(
        string? codigoDado,
        IReadOnlyCollection<(int? Ordem, string? Contribui)>? regrasBrutas) =>
    [
        .. RecusaDoCodigo(codigoDado),
        .. RecusaDaPresencaDasRegras(regrasBrutas),
        .. regrasBrutas is null ? [] : RecusasDaCoerenciaDasRegras(regrasBrutas),
    ];

    private static FieldError[] RecusaDoCodigo(string? codigoDado) =>
        string.IsNullOrWhiteSpace(codigoDado)
            ? [new("codigoDado", new DomainError(
                ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoObrigatorio,
                "O código do dado derivado é obrigatório."))]
            : [];

    private static FieldError[] RecusaDaPresencaDasRegras(IReadOnlyCollection<(int? Ordem, string? Contribui)>? regrasBrutas) =>
        regrasBrutas switch
        {
            null => [new("regras", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe as regras da derivação do dado."))],
            { Count: 0 } => [new("regras", new DomainError(
                ConfiguracaoDerivacaoDadoErrorCodes.SemRegras,
                "A derivação de um dado precisa de ao menos uma regra."))],
            _ => [],
        };

    private static List<FieldError> RecusasDaCoerenciaDasRegras(IReadOnlyCollection<(int? Ordem, string? Contribui)> regrasBrutas) =>
    [
        .. RecusaDaOrdemRepetida(regrasBrutas),
        .. RecusaDeRegrasComESemCodigo(regrasBrutas),
    ];

    // A ordem ausente já é recusada na regra; a repetição se lê sobre as ordens informadas.
    private static FieldError[] RecusaDaOrdemRepetida(IReadOnlyCollection<(int? Ordem, string? Contribui)> regrasBrutas)
    {
        int[] ordens = [.. regrasBrutas.Where(static r => r.Ordem is not null).Select(static r => r.Ordem!.Value)];
        return ordens.Distinct().Count() != ordens.Length
            ? [new("regras", new DomainError(
                ConfiguracaoDerivacaoDadoErrorCodes.OrdemRegraDuplicada,
                "A ordem de uma regra é usada por mais de uma regra na mesma derivação."))]
            : [];
    }

    private static FieldError[] RecusaDeRegrasComESemCodigo(IReadOnlyCollection<(int? Ordem, string? Contribui)> regrasBrutas) =>
        regrasBrutas.Any(static r => r.Contribui is null) && regrasBrutas.Any(static r => r.Contribui is not null)
            ? [new("regras", new DomainError(
                ConfiguracaoDerivacaoDadoErrorCodes.RegrasComESemCodigo,
                "As regras de uma derivação contribuem código todas, no derivado categórico, ou nenhuma, no derivado booleano."))]
            : [];

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) =>
        ProcessoSeletivoId = processoSeletivoId;

    /// <summary>
    /// Reconstrói o VO <see cref="DerivacaoDoDado"/> que o motor consome, contra o domínio de
    /// valores do dado — que, para um dado de escopo-processo como <c>MODALIDADE</c>, é o conjunto
    /// de modalidades ofertadas pelo processo, e não uma lista global do catálogo. O domínio é dado
    /// pelo chamador; a reconstrução valida a coerência (dependências, auto-referência, código
    /// contribuído no domínio) e devolve <see cref="Result{T}"/> — nunca lança. O derivado booleano
    /// não contribui código, e o domínio não se aplica a ele.
    /// </summary>
    public Result<DerivacaoDoDado> ParaDerivacaoDoDado(IReadOnlyCollection<string> dominioContribui)
    {
        ArgumentNullException.ThrowIfNull(dominioContribui);

        Result<IReadOnlyList<RegraDerivacao>> resultado = ConverterRegras();
        if (resultado.IsFailure)
        {
            return Result<DerivacaoDoDado>.Failure(resultado.Error!);
        }

        IReadOnlyList<RegraDerivacao> regras = resultado.Value!;
        IReadOnlyCollection<string> dependencias = [.. regras.SelectMany(static r => r.DadosCitados).Distinct(StringComparer.Ordinal)];
        return Booleano
            ? DerivacaoDoDado.CriarBooleana(CodigoDado, regras, dependencias)
            : DerivacaoDoDado.Criar(CodigoDado, regras, dependencias, dominioContribui);
    }

    private Result<IReadOnlyList<RegraDerivacao>> ConverterRegras()
    {
        List<RegraDerivacao> regras = [];
        foreach (RegraDerivacaoConfigurada regra in Regras)
        {
            Result<RegraDerivacao> resultado = regra.ParaRegraDerivacao();
            if (resultado.IsFailure)
            {
                return Result<IReadOnlyList<RegraDerivacao>>.Failure(resultado.Error!);
            }

            regras.Add(resultado.Value!);
        }

        return Result<IReadOnlyList<RegraDerivacao>>.Success(regras);
    }
}

/// <summary>Códigos de erro de <see cref="ConfiguracaoDerivacaoDado"/>.</summary>
public static class ConfiguracaoDerivacaoDadoErrorCodes
{
    public const string CodigoDadoObrigatorio = "ConfiguracaoDerivacaoDado.CodigoDadoObrigatorio";
    public const string SemRegras = "ConfiguracaoDerivacaoDado.SemRegras";
    public const string OrdemRegraDuplicada = "ConfiguracaoDerivacaoDado.OrdemRegraDuplicada";
    public const string RegrasComESemCodigo = "ConfiguracaoDerivacaoDado.RegrasComESemCodigo";
    public const string CodigoDadoDuplicado = "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado";
    public const string DadoDesconhecido = "ConfiguracaoDerivacaoDado.DadoDesconhecido";
}
