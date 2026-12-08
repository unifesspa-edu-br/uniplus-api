namespace Unifesspa.UniPlus.Regras.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A regra de derivação completa de um dado: a lista de regras <c>{quando, contribui}</c> mais a
/// lista <b>explícita</b> de dados dependentes. É o dado de estrutura fechada que o
/// binding <c>REGRA_DE_CALCULO:</c> referencia.
/// </summary>
/// <remarks>
/// <para>
/// As dependências declaradas são <b>exatamente</b> a união dos dados citados nos predicados das
/// regras — nem mais, nem menos. Uma dependência a mais bloquearia o motor por um dado que nenhuma
/// regra usa; uma a menos deixaria de fazer o motor esperar por um dado que uma regra de dado cita.
/// Por isso a factory recusa os dois desvios.
/// </para>
/// <para>
/// Todo código contribuído tem de pertencer ao domínio do dado, informado no cadastro. Um código
/// desconhecido é recusado aqui — não há alias, e um código fora do domínio congelado daquela
/// configuração nunca é traduzido.
/// </para>
/// </remarks>
public sealed record DerivacaoDoDado
{
    private readonly HashSet<string> _dependencias;

    private DerivacaoDoDado(string codigoDado, IReadOnlyList<RegraDerivacao> regras, HashSet<string> dependencias, bool booleano)
    {
        CodigoDado = codigoDado;
        Regras = regras;
        _dependencias = dependencias;
        Booleano = booleano;
    }

    /// <summary>
    /// O derivado é booleano: verdadeiro se alguma regra ativa, falso se nenhuma (ADR-0136). O
    /// categórico é a união dos códigos contribuídos.
    /// </summary>
    public bool Booleano { get; }

    /// <summary>Código do dado derivado que estas regras resolvem.</summary>
    public string CodigoDado { get; }

    public IReadOnlyList<RegraDerivacao> Regras { get; }

    /// <summary>União exata dos dados citados pelas regras — a lista que o motor espera resolver.</summary>
    public IReadOnlyCollection<string> DependenciasDeclaradas => _dependencias;

    internal static string? Violacao(string? codigoDado) =>
        string.IsNullOrWhiteSpace(codigoDado) ? "Uma derivação do formulário não tem o código do dado." : null;

    /// <summary>
    /// Cria a regra de derivação de um dado validando a coerência estrutural.
    /// </summary>
    /// <param name="codigoDado">O dado derivado que estas regras resolvem.</param>
    /// <param name="regras">A lista de regras — pelo menos uma.</param>
    /// <param name="dependenciasDeclaradas">A lista explícita de dados dependentes.</param>
    /// <param name="dominioDoDado">
    /// Os códigos de valor válidos do domínio do dado; cada <see cref="RegraDerivacao.Contribui"/>
    /// precisa pertencer a ele.
    /// </param>
    public static Result<DerivacaoDoDado> Criar(
        string codigoDado,
        IReadOnlyList<RegraDerivacao> regras,
        IReadOnlyCollection<string> dependenciasDeclaradas,
        IReadOnlyCollection<string> dominioDoDado)
    {
        ArgumentNullException.ThrowIfNull(codigoDado);
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(dependenciasDeclaradas);
        ArgumentNullException.ThrowIfNull(dominioDoDado);
        ExigirCodigo(codigoDado);
        List<FieldError> recusas = RecusasForaDoDominio(codigoDado, regras, dominioDoDado);
        return CriarComEstrutura(codigoDado, regras, dependenciasDeclaradas, booleano: false, recusas);
    }

    /// <summary>
    /// Cria a derivação de um dado booleano: as regras não contribuem código, e a ativa torna o
    /// derivado verdadeiro.
    /// </summary>
    public static Result<DerivacaoDoDado> CriarBooleana(
        string codigoDado,
        IReadOnlyList<RegraDerivacao> regras,
        IReadOnlyCollection<string> dependenciasDeclaradas)
    {
        ArgumentNullException.ThrowIfNull(codigoDado);
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(dependenciasDeclaradas);
        ExigirCodigo(codigoDado);
        List<FieldError> recusas = RecusasDeContribuicaoNaBooleana(codigoDado, regras);
        return CriarComEstrutura(codigoDado, regras, dependenciasDeclaradas, booleano: true, recusas);
    }

    private static void ExigirCodigo(string codigoDado)
    {
        if (Violacao(codigoDado) is { } violacao)
        {
            throw new ArgumentException(violacao, nameof(codigoDado));
        }
    }

    private static List<FieldError> RecusasForaDoDominio(
        string codigoDado, IReadOnlyList<RegraDerivacao> regras, IReadOnlyCollection<string> dominioDoDado)
    {
        HashSet<string> dominio = new(dominioDoDado, StringComparer.Ordinal);
        List<FieldError> recusas = [];
        for (int i = 0; i < regras.Count; i++)
        {
            if (RecusaDeContribuicaoForaDoDominio(codigoDado, regras[i].Contribui, dominio) is { } recusa)
            {
                recusas.Add(new($"[{i}].contribui", recusa));
            }
        }

        return recusas;
    }

    public static DomainError? RecusaDeContribuicaoForaDoDominio(
        string codigoDado, string? contribui, IReadOnlySet<string> dominioDoDado)
    {
        ArgumentNullException.ThrowIfNull(dominioDoDado);
        return contribui is null || !dominioDoDado.Contains(contribui)
            ? new DomainError(DerivacaoDoDadoErrorCodes.ContribuiForaDoDominio,
                $"A regra que contribui '{contribui}' cita um código fora do domínio de '{codigoDado}'.")
            : null;
    }

    private static List<FieldError> RecusasDeContribuicaoNaBooleana(string codigoDado, IReadOnlyList<RegraDerivacao> regras) =>
    [
        .. regras.Select((regra, i) => (regra, i)).Where(static item => item.regra.Contribui is not null)
            .Select(item => new FieldError($"[{item.i}].contribui", new DomainError(
                DerivacaoDoDadoErrorCodes.ContribuiForaDoDominio,
                $"A derivação booleana de '{codigoDado}' não contribui código: a regra ativa torna o derivado verdadeiro."))),
    ];

    private static Result<DerivacaoDoDado> CriarComEstrutura(
        string codigoDado, IReadOnlyList<RegraDerivacao> regras, IReadOnlyCollection<string> dependenciasDeclaradas,
        bool booleano, List<FieldError> recusas)
    {
        if (regras.Count == 0)
        {
            return Falha(DerivacaoDoDadoErrorCodes.SemRegras, $"A derivação de '{codigoDado}' precisa de ao menos uma regra.");
        }

        HashSet<string> citados = new(regras.SelectMany(static r => r.DadosCitados), StringComparer.Ordinal);
        HashSet<string> declarados = new(dependenciasDeclaradas, StringComparer.Ordinal);
        recusas.AddRange(RecusaDeAutorreferencia(codigoDado.Trim(), citados)?.Errors ?? []);
        recusas.AddRange(RecusaDependenciasIncoerentes(codigoDado, citados, declarados)?.Errors ?? []);
        return recusas.Count > 0
            ? Result<DerivacaoDoDado>.ValidationFailure(recusas)
            : Result<DerivacaoDoDado>.Success(new DerivacaoDoDado(codigoDado.Trim(), [.. regras], declarados, booleano));
    }

    // Auto-referência: uma regra que cita o próprio dado derivado exigiria que ele já estivesse
    // resolvido para ser computado — o gate do motor o manteria indeterminado para sempre, ou o
    // decidiria por um valor pré-computado obsoleto. É recusada no cadastro.
    public static Result<DerivacaoDoDado>? RecusaDeAutorreferencia(string codigoNormalizado, IEnumerable<string> citados) =>
        citados.Contains(codigoNormalizado, StringComparer.Ordinal)
            ? Falha(
                DerivacaoDoDadoErrorCodes.DerivacaoAutorreferente,
                $"A derivação de '{codigoNormalizado}' cita o próprio dado — um derivado não pode depender de si mesmo.")
            : null;

    private static Result<DerivacaoDoDado>? RecusaDependenciasIncoerentes(string codigoDado, HashSet<string> citados, HashSet<string> declarados) =>
        citados.SetEquals(declarados)
            ? null
            : Falha(
                DerivacaoDoDadoErrorCodes.DependenciasIncoerentes,
                $"As dependências declaradas de '{codigoDado}' devem ser exatamente os dados citados ({DetalheDasDependencias(citados, declarados)}).");

    private static string DetalheDasDependencias(HashSet<string> citados, HashSet<string> declarados)
    {
        IEnumerable<string> naoDeclarados = citados.Except(declarados, StringComparer.Ordinal);
        IEnumerable<string> naoCitados = declarados.Except(citados, StringComparer.Ordinal);
        return string.Join("; ", new[]
        {
            naoDeclarados.Any() ? $"citados mas não declarados: {string.Join(", ", naoDeclarados.Order(StringComparer.Ordinal))}" : null,
            naoCitados.Any() ? $"declarados mas não citados: {string.Join(", ", naoCitados.Order(StringComparer.Ordinal))}" : null,
        }.Where(static s => s is not null));
    }

    private static Result<DerivacaoDoDado> Falha(string codigo, string mensagem) =>
        Result<DerivacaoDoDado>.Failure(new DomainError(codigo, mensagem));
}

/// <summary>Códigos de erro de <see cref="DerivacaoDoDado"/>.</summary>
public static class DerivacaoDoDadoErrorCodes
{
    public const string SemRegras = "RegrasDerivacaoDado.SemRegras";
    public const string ContribuiForaDoDominio = "RegrasDerivacaoDado.ContribuiForaDoDominio";
    public const string DependenciasIncoerentes = "RegrasDerivacaoDado.DependenciasIncoerentes";
    public const string DerivacaoAutorreferente = "RegrasDerivacaoDado.DerivacaoAutorreferente";
}
