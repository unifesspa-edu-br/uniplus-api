namespace Unifesspa.UniPlus.Regras.Formularios;

using System.ComponentModel;
using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// As regras de um formulário na forma que atravessa o fio: o que o avaliador usa para decidir o que
/// aparece, o que é obrigatório, quais opções valem, o que a resposta viola e o que impede a inscrição
/// — páginas, itens, grupos repetíveis, termos, derivações e agregados —, mais a oferta de valores de
/// cada campo. É a forma que a API publica e que o interpretador do front lê (ADR-0139).
/// </summary>
/// <remarks>
/// <para>
/// A conversão vai e volta sem perda: <see cref="De"/> leva uma <see cref="DefinicaoFormulario"/> ao
/// portável, e <see cref="ParaDefinicao"/> traz o portável de volta. Para as mesmas respostas, as duas
/// definições dão a mesma avaliação; é isso que prova que nada que o avaliador usa fica fora do fio.
/// </para>
/// <para>
/// Os predicados seguem a forma da pré-condição: a lista externa é o OU de cláusulas, e cada cláusula é
/// o E de condições. Nulo é ausência de condição; a lista vazia é o predicado sem cláusula, que avalia
/// falso — e, na derivação, a regra-âncora, sempre ativa.
/// </para>
/// <para>
/// As quatro listas são obrigatórias: ausente ou nula é recusada (422) na forma do documento, e a lista vazia
/// declara "nenhum". Por isso são anuláveis no tipo, para a ausência chegar a essa recusa.
/// </para>
/// </remarks>
public sealed record FormularioPortavel(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422); envie [] quando não houver nenhuma.")]
    IReadOnlyList<PaginaPortavel>? Paginas,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422); envie [] quando não houver nenhum.")]
    IReadOnlyList<TermoPortavel>? Termos,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422); envie [] quando não houver nenhuma.")]
    IReadOnlyList<DerivacaoPortavel>? Derivacoes,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422); envie [] quando não houver nenhum.")]
    IReadOnlyList<AgregadoPortavel>? Agregados)
{
    /// <summary>
    /// O formulário portável de uma definição. A oferta de valores não está na definição: quem monta a
    /// definição a conhece e a passa aqui, por fato.
    /// </summary>
    public static FormularioPortavel De(
        DefinicaoFormulario definicao, IReadOnlyDictionary<string, IReadOnlySet<string>>? ofertas = null)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        IReadOnlyDictionary<string, IReadOnlySet<string>> ofertados = ofertas ?? new Dictionary<string, IReadOnlySet<string>>();

        return new(
            [.. definicao.Paginas.Select(e => Pagina(e, ofertados))],
            [.. definicao.Termos.Select(Termo)],
            [.. definicao.Derivacoes.Select(Derivacao)],
            [.. definicao.Agregados.Select(Agregado)]);
    }

    /// <summary>
    /// A definição avaliável do portável. A forma que não forma definição — obrigatoriedade sem o
    /// predicado que ela pede, derivação sem regra, código repetido — é recusada com a causa, para
    /// que o conteúdo vindo de fora (um arquivo importado) nunca chegue ao avaliador pela metade.
    /// </summary>
    public Result<DefinicaoFormulario> ParaDefinicao()
    {
        IReadOnlyList<FieldError> forma = FormaDoPortavel.Recusas(this);
        return forma.Count > 0 ? Result<DefinicaoFormulario>.ValidationFailure(forma) : ConversaoDoPortavel.Converter(this);
    }

    /// <summary>
    /// A oferta de valores de cada campo que tem oferta, por fato — a dos itens e a dos subitens. Um fato
    /// repetido não forma definição (<see cref="ParaDefinicao"/> o recusa); aqui fica a primeira oferta.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlySet<string>> Ofertas()
    {
        Dictionary<string, IReadOnlySet<string>> ofertas = new(StringComparer.Ordinal);
        foreach (ItemPortavel item in (Paginas ?? [])
            .SelectMany(static e => (e.Itens ?? []).Concat((e.Grupos ?? []).SelectMany(static g => g.Subitens ?? [])))
            .Where(static i => i.Oferta is not null))
        {
            ofertas.TryAdd(item.FatoCodigo, new HashSet<string>(item.Oferta!, StringComparer.Ordinal));
        }

        return ofertas;
    }

    /// <summary>
    /// A avaliação do portável: a resposta fora da oferta é descartada antes, como na pré-visualização e
    /// na execução, e o resto é o mesmo avaliador.
    /// </summary>
    public Result<AvaliacaoFormulario> Avaliar(EntradaAvaliacaoFormulario entrada)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        Result<DefinicaoFormulario> definicao = ParaDefinicao();
        if (definicao.IsFailure)
        {
            return Result<AvaliacaoFormulario>.ValidationFailure(definicao.Errors);
        }

        AvaliacaoFormulario avaliacao = AvaliadorFormulario.Avaliar(definicao.Value!, DentroDaOferta(entrada));
        return Result<AvaliacaoFormulario>.Success(avaliacao with { RecusasDasEscolhas = ConferirEscolhas(entrada, avaliacao) });
    }

    private List<FieldError> ConferirEscolhas(EntradaAvaliacaoFormulario entrada, AvaliacaoFormulario avaliacao)
    {
        List<FieldError> recusas = [];
        foreach (PaginaPortavel pagina in Paginas ?? [])
        {
            ConferirItens(pagina.Itens ?? [], entrada.Respostas, avaliacao.Itens, null, entrada.Envio is not null, recusas);
            foreach (GrupoPortavel grupo in pagina.Grupos ?? [])
                ConferirGrupo(grupo, entrada, avaliacao, recusas);
        }
        return recusas;
    }

    private static void ConferirGrupo(GrupoPortavel grupo, EntradaAvaliacaoFormulario entrada, AvaliacaoFormulario avaliacao, List<FieldError> recusas)
    {
        AvaliacaoGrupo? avaliado = avaliacao.Grupos.FirstOrDefault(g => g.Codigo == grupo.Codigo);
        if (avaliado is null || avaliado.Visivel != Ternario.Verdadeiro || entrada.RespostasDosGrupos is null || !entrada.RespostasDosGrupos.TryGetValue(grupo.Codigo, out IReadOnlyList<OcorrenciaRespondida>? ocorrencias)) return;
        foreach (OcorrenciaRespondida ocorrencia in ocorrencias)
        {
            AvaliacaoOcorrencia? resultado = avaliado.Ocorrencias.FirstOrDefault(o => o.Id == ocorrencia.Id);
            if (resultado is not null)
                ConferirItens(grupo.Subitens ?? [], ocorrencia.Respostas, resultado.Itens, $"{grupo.Codigo}.{ocorrencia.Id}", entrada.Envio is not null, recusas);
        }
    }

    private static void ConferirItens(IReadOnlyList<ItemPortavel> itens, IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyList<AvaliacaoItem> avaliados, string? prefixo, bool envio, List<FieldError> recusas)
    {
        foreach (ItemPortavel item in itens)
        {
            if (avaliados.Any(a => a.FatoCodigo == item.FatoCodigo && a.Visivel == Ternario.Verdadeiro)
                && respostas.TryGetValue(item.FatoCodigo, out JsonElement valor) && valor.ValueKind != JsonValueKind.Null)
                ConferirItem(item, valor, prefixo, envio, recusas);
        }
    }

    private static void ConferirItem(ItemPortavel item, JsonElement valor, string? prefixo, bool envio, List<FieldError> recusas)
    {
        string campo = prefixo is null ? item.FatoCodigo : $"{prefixo}.{item.FatoCodigo}";
        bool lista = item.Multivalorado ?? valor.ValueKind == JsonValueKind.Array;
        if (!TipoAceito(item, valor, lista))
        {
            recusas.Add(new(campo, new(CodigosDasEscolhas.ValorForaDoTipo, "A resposta não tem o tipo que o campo pede.")));
            return;
        }
        if (RespostaDeCampo.Codigos(valor) is not { } escolhas) return;
        if (!lista && item.Oferta is null) return;
        IReadOnlySet<string>? oferta = item.Oferta is null ? null : new HashSet<string>(item.Oferta, StringComparer.Ordinal);
        recusas.AddRange(ConferenciaDasEscolhas.Conferir(campo, escolhas, new(lista, oferta, item.Oferta is not null,
            item.QuantidadeMinimaDeEscolhas, item.QuantidadeMaximaDeEscolhas, envio)));
    }

    private static bool TipoAceito(ItemPortavel item, JsonElement valor, bool lista) =>
        item.Oferta is not null || item.CampoDeEscolha == true
            ? ConferenciaDasEscolhas.Aceita(valor, lista)
            : item.Multivalorado is null || ConferenciaDasEscolhas.FormaAceita(valor, lista);

    private EntradaAvaliacaoFormulario DentroDaOferta(EntradaAvaliacaoFormulario entrada)
    {
        IReadOnlyDictionary<string, IReadOnlySet<string>> ofertas = Ofertas();
        return entrada with
        {
            Respostas = RespostaDeCampo.DentroDaOferta(entrada.Respostas, ofertas),
            RespostasDosGrupos = entrada.RespostasDosGrupos?.ToDictionary(
                static g => g.Key,
                g => (IReadOnlyList<OcorrenciaRespondida>)[.. g.Value.Select(o => o with { Respostas = RespostaDeCampo.DentroDaOferta(o.Respostas, ofertas) })],
                StringComparer.Ordinal),
        };
    }

    private static PaginaPortavel Pagina(DefinicaoPagina pagina, IReadOnlyDictionary<string, IReadOnlySet<string>> ofertados) =>
        new(
            pagina.Codigo,
            [.. pagina.Itens.Select(i => Item(i, ofertados))],
            [.. pagina.Grupos.Select(g => Grupo(g, ofertados))],
            EntradaDeRegras.ParaEntrada(pagina.Exibicao));

    private static GrupoPortavel Grupo(DefinicaoGrupo grupo, IReadOnlyDictionary<string, IReadOnlySet<string>> ofertados) =>
        new(
            grupo.Codigo,
            EntradaDeRegras.ParaEntrada(new OcorrenciasDoGrupo(grupo.Minimo, grupo.Maximo, grupo.IncluiCandidato)),
            EntradaDeRegras.ParaEntrada(new ExibicaoEObrigatoriedade(grupo.Exibicao, grupo.Obrigatoriedade)),
            [.. grupo.Subitens.Select(s => Item(s, ofertados))]);

    private static TermoPortavel Termo(DefinicaoTermo termo) =>
        new(termo.Codigo, EntradaDeRegras.ParaEntrada(new ExibicaoEObrigatoriedade(termo.Exibicao, termo.Obrigatoriedade)));

    private static DerivacaoPortavel Derivacao(DerivacaoDoFato derivacao) =>
        new(
            derivacao.CodigoFato,
            derivacao.Booleano,
            [.. derivacao.Regras.Select(static r => new RegraDerivacaoPortavel(EntradaDeRegras.ClausulasNaEntrada(r.Quando), r.Contribui))]);

    private static AgregadoPortavel Agregado(DefinicaoAgregado agregado) =>
        new(agregado.Codigo, agregado.GrupoCodigo, agregado.FatoDeMembro, agregado.Operacao.Codigo());

    private static ItemPortavel Item(DefinicaoItem item, IReadOnlyDictionary<string, IReadOnlySet<string>> ofertados) =>
        new(
            item.FatoCodigo,
            EntradaDeRegras.ParaEntrada(new RegrasDoCampo(item.Exibicao, item.Obrigatoriedade, item.Restricoes, item.Impedimento)),
            ofertados.TryGetValue(item.FatoCodigo, out IReadOnlySet<string>? oferta) ? [.. oferta.Order(StringComparer.Ordinal)] : null,
            item.Formato);
}
