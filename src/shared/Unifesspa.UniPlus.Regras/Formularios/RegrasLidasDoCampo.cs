namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// As regras do campo como a leitura da entrada as devolve, quando alguma parte pode ter sido recusada: a parte nula
/// não foi lida, já tem a recusa dela, e conta como conforme. A restrição nula guarda a posição da recusada, para
/// as demais seguirem no índice do pedido. Cada regra é conferida aqui, uma única vez, tenha o campo sido lido por
/// inteiro ou não.
/// </summary>
/// <param name="Exibicao">As condições aceitas da exibição, nas posições do pedido; nulo quando ausente.</param>
/// <param name="Obrigatoriedade">Nula quando recusada.</param>
/// <param name="Restricoes">Na ordem do pedido; a recusada é nula.</param>
/// <param name="Impedimento">Nulo quando não há ou quando foi recusado.</param>
public sealed record RegrasLidasDoCampo(
    PredicadoDnf? Exibicao,
    Obrigatoriedade? Obrigatoriedade,
    IReadOnlyList<RestricaoValor?> Restricoes,
    Impedimento? Impedimento)
{
    private PredicadoDnf? _predicadoDaObrigatoriedadeParaConferencia;
    private bool _predicadoInformado;

    public PredicadoDnf? PredicadoDaObrigatoriedadeParaConferencia
    {
        get => _predicadoInformado ? _predicadoDaObrigatoriedadeParaConferencia : Obrigatoriedade?.Predicado;
        init { _predicadoInformado = true; _predicadoDaObrigatoriedadeParaConferencia = value; }
    }

    public ImpedimentoLido? ImpedimentoEnviado { get; init; }

    public PredicadoDnf? QuandoDoImpedimentoParaConferencia => ImpedimentoEnviado?.Quando ?? Impedimento?.Quando;

    public IReadOnlyList<GrupoDeOpcoesLido> GruposDasOpcoesRecusadas { get; init; } = [];

    /// <summary>As regras de um campo lido por inteiro.</summary>
    public static RegrasLidasDoCampo De(RegrasDoCampo regras)
    {
        ArgumentNullException.ThrowIfNull(regras);
        return new(regras.Exibicao, regras.Obrigatoriedade, [.. regras.Restricoes], regras.Impedimento);
    }

    /// <summary>
    /// As condições das regras lidas, para os vínculos e as referências a valor do processo: a exibição, a condição da
    /// obrigatoriedade, a do impedimento, as das opções permitidas e, porque as opções citam valores do próprio dado, a
    /// pertinência do dado a esses valores. A parte nula não foi lida e não vincula.
    /// </summary>
    /// <param name="dadoDoCampo">O código do dado que o campo coleta.</param>
    public IEnumerable<CondicaoDnf> CondicoesDoCampo(string? dadoDoCampo)
    {
        return (Exibicao?.Clausulas ?? [])
            .Concat(PredicadoDaObrigatoriedadeParaConferencia?.Clausulas ?? [])
            .Concat(QuandoDoImpedimentoParaConferencia?.Clausulas ?? [])
            .SelectMany(static clausula => clausula.Condicoes)
            .Concat(CondicoesDasOpcoes(dadoDoCampo));
    }

    /// <summary>O dado do campo e os dados e valores citados pelas regras lidas.</summary>
    public VinculosDeDados Vinculos(string? dadoDoCampo) => VinculosDeDados.De(
        Restricoes.OfType<RestricaoValor>().SelectMany(static r => r.DadosCitados).Concat(new[] { dadoDoCampo }.OfType<string>()),
        CondicoesDoCampo(dadoDoCampo).Select(static c => (c.Dado, c.Valor)));

    private IEnumerable<CondicaoDnf> CondicoesDasOpcoes(string? dadoDoCampo) =>
        Restricoes.OfType<OpcoesPermitidas>()
            .SelectMany(opcoes => CondicoesDasOpcoesMontadas(opcoes, dadoDoCampo))
            .Concat(CondicoesDosGrupos(GruposDasOpcoesRecusadas.Select(g => (g.Quando, g.Valores)), dadoDoCampo));

    private static IEnumerable<CondicaoDnf> CondicoesDasOpcoesMontadas(OpcoesPermitidas opcoes, string? dado) =>
        CondicoesDosGrupos(opcoes.Entradas.Select(e => (e.Quando, (IReadOnlyCollection<string>?)null)), dado)
            .Concat(CondicoesDosGrupos([(null, opcoes.ValoresCitados)], dado));

    private static IEnumerable<CondicaoDnf> CondicoesDosGrupos(
        IEnumerable<(PredicadoDnf? Quando, IReadOnlyCollection<string>? Valores)> grupos, string? dado)
    {
        foreach ((PredicadoDnf? quando, IReadOnlyCollection<string>? valores) in grupos)
        {
            foreach (CondicaoDnf condicao in (quando?.Clausulas ?? []).SelectMany(static c => c.Condicoes))
            {
                yield return condicao;
            }

            if (valores is not null && CondicaoDnf.Criar(dado ?? string.Empty, Operador.AlgumDe,
                JsonSerializer.SerializeToElement(valores.Order(StringComparer.Ordinal))) is { IsSuccess: true } pertinencia)
            {
                yield return pertinencia.Value!;
            }
        }
    }

    /// <summary>
    /// Nenhuma regra, além do impedimento, cita o próprio dado, as restrições cabem no tipo do campo e o impedimento é
    /// coerente com ele. A autorreferência é ciclo de comprimento um, recusada aqui sem precisar conhecer os outros
    /// campos. Sem o tipo do campo, não se confere o que depende dele: restrição e impedimento fora do tipo e município
    /// sem UF.
    /// </summary>
    public IEnumerable<FieldError> ConferirNoCampo(string dadoDoCampo, TipoDeCampo? tipo) =>
    [
        .. RecusasDaExibicao(dadoDoCampo),
        .. RecusasDaObrigatoriedade(dadoDoCampo),
        .. RecusasDasRestricoes(dadoDoCampo, tipo),
        .. RecusasDoImpedimento(dadoDoCampo, tipo),
    ];

    private IEnumerable<FieldError> RecusasDaExibicao(string dadoDoCampo)
    {
        if ((Exibicao?.DadosCitados ?? []).Contains(dadoDoCampo, StringComparer.Ordinal))
        {
            yield return new("exibicao", new DomainError(ItemFormularioErrorCodes.RegraAutorreferente, "A exibição cita o próprio dado."));
        }
    }

    private IEnumerable<FieldError> RecusasDaObrigatoriedade(string dadoDoCampo)
    {
        if ((PredicadoDaObrigatoriedadeParaConferencia?.DadosCitados ?? []).Contains(dadoDoCampo, StringComparer.Ordinal))
        {
            yield return new("obrigatoriedade.predicado", new DomainError(
                ItemFormularioErrorCodes.RegraAutorreferente, "A obrigatoriedade cita o próprio dado."));
        }
    }

    /// <summary>
    /// As restrições cabem no tipo do campo — faixa só no numérico, tamanho só no de texto, opções
    /// só no de seleção, municípios da UF só no de município, onde são obrigatórios, faixa de data só
    /// no de data —, não se repetem por tipo, não citam o próprio dado, e os limites da faixa cabem
    /// nas casas decimais do edital.
    /// </summary>
    private IEnumerable<FieldError> RecusasDasRestricoes(string dadoDoCampo, TipoDeCampo? tipo) =>
    [
        .. RecusasDoConjuntoDeRestricoes(tipo),
        .. Restricoes.SelectMany((restricao, indice) => RecusasDaRestricao(dadoDoCampo, tipo, restricao, indice)),
    ];

    private IEnumerable<FieldError> RecusasDoConjuntoDeRestricoes(TipoDeCampo? tipo)
    {
        if (RestricoesDeValor.TipoRepetido(Restricoes.OfType<RestricaoValor>()) is { } repetido)
        {
            yield return new("restricoes", repetido);
        }

        if (MunicipioSemUf(tipo))
        {
            yield return new("restricoes", new DomainError(
                ItemFormularioErrorCodes.MunicipioSemUf, "O campo de município cita a UF respondida antes, pelos municípios da UF."));
        }
    }

    private bool MunicipioSemUf(TipoDeCampo? tipo) =>
        tipo == TipoDeCampo.Municipio
        && Restricoes.All(static r => r is not null)
        && !Restricoes.Any(static r => r is MunicipiosDaUf);

    private IEnumerable<FieldError> RecusasDaRestricao(string dadoDoCampo, TipoDeCampo? tipo, RestricaoValor? restricao, int indice) =>
        restricao is null
            ? RecusasDosGrupos(dadoDoCampo, tipo, indice)
            :
            [
                .. RecusasDeRestricaoForaDoTipoDoCampo(tipo, restricao.Tipo, indice),
                .. RecusasDeCasasDecimaisDaFaixa(restricao, indice),
                .. RecusasDeRestricaoQueCitaOProprioDado(dadoDoCampo, restricao, indice),
            ];

    private IEnumerable<FieldError> RecusasDosGrupos(string dadoDoCampo, TipoDeCampo? tipo, int indice)
    {
        GrupoDeOpcoesLido[] grupos = [.. GruposDasOpcoesRecusadas.Where(g => g.Restricao == indice)];
        if (grupos.Length == 0) return [];
        return
        [
            .. RecusasDeRestricaoForaDoTipoDoCampo(tipo, TipoRestricaoValor.OpcoesPermitidas, indice),
            .. RecusasDaAutorreferencia(dadoDoCampo, grupos.SelectMany(static g => g.Quando?.DadosCitados ?? []), indice),
        ];
    }

    private static IEnumerable<FieldError> RecusasDeRestricaoForaDoTipoDoCampo(TipoDeCampo? tipo, TipoRestricaoValor restricao, int indice)
    {
        if (tipo is { } campo && !FormaDoItem.RestricaoCabeNoCampo(restricao, campo))
        {
            yield return new($"restricoes[{indice}]", new DomainError(
                ItemFormularioErrorCodes.RestricaoIncoerente,
                "A faixa numérica só se aplica ao campo numérico, o tamanho só ao de texto, as opções só ao de seleção, os municípios da UF só ao de município e a faixa de data só ao de data."));
        }
    }

    private static IEnumerable<FieldError> RecusasDeCasasDecimaisDaFaixa(RestricaoValor restricao, int indice)
    {
        if (restricao is FaixaNumerica faixa
            && new[] { faixa.Minimo, faixa.Maximo }.Any(static limite => limite is { } v && Math.Round(v, FormaDoItem.CasasDecimaisDaFaixa) != v))
        {
            yield return new($"restricoes[{indice}]", new DomainError(
                RestricaoValorErrorCodes.LimitesIncoerentes,
                $"Os limites da faixa numérica têm no máximo {FormaDoItem.CasasDecimaisDaFaixa} casas decimais."));
        }
    }

    private static IEnumerable<FieldError> RecusasDeRestricaoQueCitaOProprioDado(string dadoDoCampo, RestricaoValor restricao, int indice) =>
        RecusasDaAutorreferencia(dadoDoCampo, restricao.DadosCitados, indice);

    private static IEnumerable<FieldError> RecusasDaAutorreferencia(string dadoDoCampo, IEnumerable<string> citados, int indice)
    {
        if (citados.Contains(dadoDoCampo, StringComparer.Ordinal))
        {
            yield return new($"restricoes[{indice}]", new DomainError(ItemFormularioErrorCodes.RegraAutorreferente, "A restrição cita o próprio dado."));
        }
    }

    /// <summary>
    /// O impedimento cabe no tipo do campo, cada cláusula dele cita a resposta do próprio campo, e a
    /// mensagem ao candidato é obrigatória e limitada.
    /// </summary>
    private IEnumerable<FieldError> RecusasDoImpedimento(string dadoDoCampo, TipoDeCampo? tipo) =>
        ImpedimentoEnviado is null && Impedimento is null
            ? []
            :
            [
                .. RecusasDoImpedimentoForaDoTipoDoCampo(tipo),
                .. Impedimento is null ? [] : RecusasDaCondicaoDoImpedimento(Impedimento, dadoDoCampo),
                .. RecusasDaMensagemDoImpedimento(ImpedimentoEnviado?.Mensagem ?? Impedimento?.Mensagem),
            ];

    private static IEnumerable<FieldError> RecusasDoImpedimentoForaDoTipoDoCampo(TipoDeCampo? tipo)
    {
        if (tipo is { } campo && !Impedimento.CabeNoCampo(campo))
        {
            yield return new("impedimento", new DomainError(
                ItemFormularioErrorCodes.ImpedimentoNaoCabeNoCampo,
                "O impedimento só cabe em campo booleano, numérico, de seleção ou de município: texto, data e endereço não entram em regra."));
        }
    }

    private static IEnumerable<FieldError> RecusasDaCondicaoDoImpedimento(Impedimento impedimento, string dadoDoCampo)
    {
        // Sem cláusula, o OU sobre elas nunca se cumpre, e o "toda cláusula cita o campo" aprovaria em vazio.
        if (impedimento.Quando.Clausulas.Count == 0)
        {
            yield return new("impedimento.quando", new DomainError(
                ItemFormularioErrorCodes.ImpedimentoSemCondicao, "O impedimento tem a condição sobre a resposta do campo."));
        }
        else if (impedimento.Quando.Clausulas.Any(clausula => !clausula.Condicoes.Any(c => string.Equals(c.Dado, dadoDoCampo, StringComparison.Ordinal))))
        {
            yield return new("impedimento.quando", new DomainError(
                ItemFormularioErrorCodes.ImpedimentoSemOProprioCampo,
                "Cada cláusula do impedimento cita a resposta do próprio campo; o bloqueio só por resposta anterior é da exibição."));
        }
    }

    private static IEnumerable<FieldError> RecusasDaMensagemDoImpedimento(string? mensagemEnviada)
    {
        if (FormaDoItem.TextoOpcional(mensagemEnviada) is not { Length: <= FormaDoItem.MensagemDoImpedimentoMaxLength } mensagem
            || mensagem.Contains('\0', StringComparison.Ordinal))
        {
            yield return new("impedimento.mensagem", new DomainError(
                ItemFormularioErrorCodes.ImpedimentoMensagemInvalida,
                $"A mensagem que explica o impedimento ao candidato é obrigatória e tem no máximo {FormaDoItem.MensagemDoImpedimentoMaxLength} caracteres."));
        }
    }
}
