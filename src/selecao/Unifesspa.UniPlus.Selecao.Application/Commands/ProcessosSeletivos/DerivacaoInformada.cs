namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Services;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A derivação de um dado do pedido, conferida com as recusas acumuladas (ADR-0125), em três grupos que
/// saem nesta ordem: a forma (da configuração e de cada regra), a semântica (o dado alvo e o predicado de cada
/// regra, contra o vocabulário e a oferta do processo) e a coerência das regras com o domínio do dado.
/// Cada grupo corta só o que depende da parte recusada; a configuração com recusa não é gravada. Os campos vêm relativos à
/// configuração: <c>codigoDado</c>, <c>regras</c> e <c>regras[i]</c> com o campo da regra.
/// </summary>
internal sealed class DerivacaoInformada
{
    private readonly ConfiguracaoDerivacaoInput _entrada;
    private readonly List<RegraDeDerivacaoInformada> _regras;
    private readonly string? _dadoAlvo;
    private readonly List<FieldError> _recusasDeForma;

    private DerivacaoInformada(ConfiguracaoDerivacaoInput entrada)
    {
        _entrada = entrada;
        _regras = [.. (entrada.Regras ?? []).Select(RegraDeDerivacaoInformada.De)];
        _recusasDeForma = [.. ConfiguracaoDerivacaoDado.ValidarFormaBasica(
            entrada.CodigoDado, entrada.Regras is null ? null : [.. entrada.Regras.Select(static r => (r.Ordem, r.Contribui))])];
        bool daOferta = entrada.CodigoDado is { } codigo && CalculadosPelaOfertaDeVagas.Dados.Contains(codigo);
        if (daOferta)
        {
            _recusasDeForma.Add(new("codigoDado", DerivacoesDaOferta.RecusaDeConfiguracao()));
        }

        _dadoAlvo = !string.IsNullOrWhiteSpace(entrada.CodigoDado) && !daOferta ? entrada.CodigoDado : null;
        _recusasDeForma.AddRange(_regras.SelectMany(static (regra, i) => regra.RecusasDeForma.Select(erro => erro.NoCaminhoDe($"regras[{i}]"))));
    }

    public static DerivacaoInformada De(ConfiguracaoDerivacaoInput entrada)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        return new DerivacaoInformada(entrada);
    }

    /// <summary>
    /// Confere a derivação contra o vocabulário do candidato e a oferta do processo, e a monta quando nada foi
    /// recusado.
    /// </summary>
    public ResolucaoDaDerivacao Resolver(ContextoDoCatalogo contexto, IReadOnlySet<string> universo)
    {
        DadoCandidatoView? alvo = ConferirDadoAlvo(contexto.Dados, out List<FieldError> recusasDoAlvo);
        List<FieldError> semantica = [.. recusasDoAlvo, .. RecusasDoPredicadoDasRegras(contexto, universo)];
        return alvo is null
            ? new(_recusasDeForma, semantica, [], null, null, Vinculos(null))
            : ResolverComDadoAlvo(_dadoAlvo!, alvo, semantica, contexto.DominiosDinamicos);
    }

    private ResolucaoDaDerivacao ResolverComDadoAlvo(string codigo, DadoCandidatoView alvo,
        List<FieldError> semantica, IReadOnlyDictionary<string, DominioDeValores> dominios)
    {
        List<FieldError> coerencia = RecusasDeCoerencia(codigo, alvo, dominios);
        if (_recusasDeForma.Count > 0 || semantica.Count > 0 || coerencia.Count > 0)
        {
            return new(_recusasDeForma, semantica, coerencia, null, codigo, Vinculos(codigo));
        }

        Result<ConfiguracaoDerivacaoDado> montada = Montar(codigo);
        return new(_recusasDeForma, semantica,
            [.. montada.Errors.Select(static erro => erro.NoCaminhoDoItem("regras"))], montada.Value, codigo, Vinculos(codigo));
    }

    private VinculosDeDados Vinculos(string? codigo) => VinculosDeDados.De(
        codigo is null ? [] : [codigo],
        _regras.SelectMany(static r => r.Comparacoes),
        codigo is null ? [] : _regras.Where(static r => !string.IsNullOrWhiteSpace(r.Contribui)).Select(r => (codigo, r.Contribui!)));

    // O domínio do dado no catálogo decide a forma das regras, inclusive na fonte que o servidor não enumera: inferir
    // o booleano só das regras deixaria um categórico sem código virar booleano. Todo código contribuído pertence aos
    // valores que o dado tem no processo, pela fonte (ADR-0136); o valor desativado do catálogo pertence ao domínio e
    // é recusado adiante, como vínculo novo, e a fonte que o servidor não enumera (Geo) não tem conferência aqui.
    private List<FieldError> RecusasDeCoerencia(string codigo, DadoCandidatoView alvo, IReadOnlyDictionary<string, DominioDeValores> dominios)
    {
        bool booleano = alvo.DominioValor == TipoDoDado.SimOuNao;
        List<FieldError> recusas = [];
        if (_regras.Count > 0 && (booleano ? _regras.Any(static r => !string.IsNullOrWhiteSpace(r.Contribui)) : _regras.All(static r => r.Contribui is null)))
        {
            recusas.Add(new("regras", RecusaDeContribuicaoIncoerente(booleano)));
        }

        if (VocabularioDeDados.DominioDeContribuicao(alvo, dominios) is { } valores)
        {
            recusas.AddRange(RecusasNoDominio(codigo, booleano, valores));
        }

        return recusas;
    }

    private List<FieldError> RecusasNoDominio(string codigo, bool booleano, IReadOnlyCollection<string> valores)
    {
        HashSet<string> dominio = new(valores, StringComparer.Ordinal);
        List<FieldError> recusas = [];
        for (int i = 0; i < _regras.Count; i++)
        {
            if (!booleano && !string.IsNullOrWhiteSpace(_regras[i].Contribui)
                && DerivacaoDoDado.RecusaDeContribuicaoForaDoDominio(codigo, _regras[i].Contribui, dominio) is { } recusa)
            {
                recusas.Add(new($"regras[{i}].contribui", recusa));
            }
        }

        recusas.AddRange((DerivacaoDoDado.RecusaDeAutorreferencia(codigo.Trim(), _regras.SelectMany(static r => r.DadosCitados))?.Errors ?? [])
            .Select(static e => e.NoCaminhoDoItem("regras")));
        return recusas;
    }

    // O alvo tem de existir e ser derivado com o binding da própria regra de derivação
    // (REGRA_DE_CALCULO:{codigo}); um dado declarado, ou derivado por outro mecanismo, não tem regras configuráveis.
    private DadoCandidatoView? ConferirDadoAlvo(IReadOnlyDictionary<string, DadoCandidatoView> catalogo, out List<FieldError> recusas)
    {
        recusas = [];
        if (_dadoAlvo is null)
        {
            return null;
        }

        if (!catalogo.TryGetValue(_dadoAlvo, out DadoCandidatoView? alvo))
        {
            recusas.Add(new("codigoDado", new DomainError(DerivabilidadeDeDado.DadoDesconhecido,
                "O dado não pertence ao vocabulário de dados do candidato.")));
            return null;
        }

        return ConferirDerivabilidade(alvo, recusas);
    }

    private static DadoCandidatoView? ConferirDerivabilidade(DadoCandidatoView alvo, List<FieldError> recusas)
    {
        if (DerivabilidadeDeDado.EhAlvoDeDerivacao(alvo))
        {
            return alvo;
        }

        recusas.Add(new("codigoDado", new DomainError(DerivabilidadeDeDado.DadoNaoDerivavel,
            "O dado não é um alvo de derivação — só um dado categórico ou booleano "
            + "derivado com binding de regra de derivação pode ter regras configuradas.")));
        return null;
    }

    private IEnumerable<FieldError> RecusasDoPredicadoDasRegras(ContextoDoCatalogo contexto, IReadOnlySet<string> universo) =>
        _regras.SelectMany((regra, i) => regra.RecusasDeSemantica(contexto.Vocabulario, universo, contexto.DominiosDinamicos)
            .Select(erro => erro.NoCaminhoDe($"regras[{i}]")));

    private Result<ConfiguracaoDerivacaoDado> Montar(string codigoDado)
    {
        List<RegraDerivacaoConfigurada> regras = [];
        foreach (RegraDeDerivacaoInformada informada in _regras)
        {
            Result<RegraDerivacaoConfigurada> regra = informada.Montar();
            if (regra.IsFailure)
            {
                return Result<ConfiguracaoDerivacaoDado>.Failure(regra.Error!);
            }

            regras.Add(regra.Value!);
        }

        return ConfiguracaoDerivacaoDado.Criar(codigoDado, regras);
    }

    private static DomainError RecusaDeContribuicaoIncoerente(bool alvoBooleano) => new(
        DerivabilidadeDeDado.ContribuicaoIncoerenteComODominio,
        alvoBooleano
            ? "O dado é booleano: as regras não contribuem código, e a ativa torna o derivado verdadeiro."
            : "O dado é categórico: toda regra contribui um código do domínio do dado.");
}

/// <summary>
/// O resultado de conferir a derivação de um dado: as recusas de forma, de semântica e de coerência com o domínio do
/// dado, e a configuração, presente só quando não houve recusa alguma.
/// </summary>
internal sealed record ResolucaoDaDerivacao(
    IReadOnlyList<FieldError> RecusasDeForma,
    IReadOnlyList<FieldError> RecusasDeSemantica,
    IReadOnlyList<FieldError> RecusasDeCoerencia,
    ConfiguracaoDerivacaoDado? Configuracao,
    string? DadoAlvoAceito,
    VinculosDeDados Vinculos);
