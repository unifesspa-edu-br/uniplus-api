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
/// regra, contra o vocabulário e a oferta do processo) e a coerência da configuração montada com o domínio do dado.
/// Cada grupo corta só o que depende do dado recusado: o predicado mal formado corta a semântica da própria
/// regra, e a configuração com recusa de forma ou de semântica não é montada. Os campos vêm relativos à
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
        List<FieldError> semantica = [.. RecusasDoDadoAlvo(contexto.Dados), .. RecusasDoPredicadoDasRegras(contexto, universo)];
        if (_dadoAlvo is null || _recusasDeForma.Count > 0 || semantica.Count > 0)
        {
            return new(_recusasDeForma, semantica, [], null);
        }

        Result<ConfiguracaoDerivacaoDado> montada = Montar(_dadoAlvo, contexto.Dados[_dadoAlvo], contexto.DominiosDinamicos);
        return montada.IsSuccess
            ? new(_recusasDeForma, semantica, [], montada.Value)
            : new(_recusasDeForma, semantica, [.. montada.Errors.Select(static erro => erro.NoCaminhoDoItem("regras"))], null);
    }

    // O alvo tem de existir e ser derivado com o binding da própria regra de derivação
    // (REGRA_DE_CALCULO:{codigo}); um dado declarado, ou derivado por outro mecanismo, não tem regras configuráveis.
    private IEnumerable<FieldError> RecusasDoDadoAlvo(IReadOnlyDictionary<string, DadoCandidatoView> catalogo)
    {
        if (_dadoAlvo is null)
        {
            return [];
        }

        return !catalogo.TryGetValue(_dadoAlvo, out DadoCandidatoView? alvo)
            ? [new FieldError("codigoDado", new DomainError(
                DerivabilidadeDeDado.DadoDesconhecido,
                "O dado não pertence ao vocabulário de dados do candidato."))]
            : RecusaDeAlvoNaoDerivavel(alvo);
    }

    private static IEnumerable<FieldError> RecusaDeAlvoNaoDerivavel(DadoCandidatoView alvo) =>
        DerivabilidadeDeDado.EhAlvoDeDerivacao(alvo)
            ? []
            : [new FieldError("codigoDado", new DomainError(
                DerivabilidadeDeDado.DadoNaoDerivavel,
                "O dado não é um alvo de derivação — só um dado categórico ou booleano "
                + "derivado com binding de regra de derivação pode ter regras configuradas."))];

    private IEnumerable<FieldError> RecusasDoPredicadoDasRegras(ContextoDoCatalogo contexto, IReadOnlySet<string> universo) =>
        _regras.SelectMany((regra, i) => regra.RecusasDeSemantica(contexto.Vocabulario, universo, contexto.DominiosDinamicos)
            .Select(erro => erro.NoCaminhoDe($"regras[{i}]")));

    private Result<ConfiguracaoDerivacaoDado> Montar(string codigoDado, DadoCandidatoView alvo, IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos)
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

        Result<ConfiguracaoDerivacaoDado> configuracao = ConfiguracaoDerivacaoDado.Criar(codigoDado, regras);
        return configuracao.IsFailure ? configuracao : ConferirComODominioDoDado(configuracao.Value!, alvo, dominiosDinamicos);
    }

    // O domínio do dado no catálogo decide a forma das regras, inclusive na fonte que o servidor não enumera: inferir
    // o booleano só das regras deixaria um categórico sem código virar booleano. Todo código contribuído pertence aos
    // valores que o dado tem no processo, pela fonte (ADR-0136); o valor desativado do catálogo pertence ao domínio e
    // é recusado adiante, como vínculo novo, e a fonte que o servidor não enumera (Geo) não tem conferência aqui.
    private static Result<ConfiguracaoDerivacaoDado> ConferirComODominioDoDado(
        ConfiguracaoDerivacaoDado configuracao, DadoCandidatoView alvo, IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos)
    {
        bool alvoBooleano = alvo.DominioValor == TipoDoDado.SimOuNao;
        if (configuracao.Booleano != alvoBooleano)
        {
            return Result<ConfiguracaoDerivacaoDado>.Failure(RecusaDeContribuicaoIncoerente(alvoBooleano));
        }

        Result<DerivacaoDoDado>? dominio = VocabularioDeDados.DominioDeContribuicao(alvo, dominiosDinamicos) is { } valores
            ? configuracao.ParaDerivacaoDoDado(valores)
            : null;
        return dominio is { IsFailure: true }
            ? Result<ConfiguracaoDerivacaoDado>.ValidationFailure(dominio.Errors)
            : Result<ConfiguracaoDerivacaoDado>.Success(configuracao);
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
    ConfiguracaoDerivacaoDado? Configuracao);
