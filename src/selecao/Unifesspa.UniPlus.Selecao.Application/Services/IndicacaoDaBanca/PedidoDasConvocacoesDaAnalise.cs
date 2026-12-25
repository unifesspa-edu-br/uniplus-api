namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os filtros pedidos, já lidos, e as recusas que eles têm por si, sem consultar o banco.</summary>
/// <param name="Filtro">O que se decide sem ler quem é a pessoa nem a deficiência dela.</param>
/// <param name="TipoDeDeficiencia">O código do tipo procurado.</param>
/// <param name="Busca">O que se procura no número da inscrição ou no nome.</param>
/// <param name="Recusas">O que o pedido tem de errado.</param>
internal sealed record PedidoDasConvocacoesDaAnalise(FiltroDasConvocacoesDaAnalise Filtro, string? TipoDeDeficiencia,
    TermoDaBuscaNosCadastros? Busca, IReadOnlyList<FieldError> Recusas)
{
    /// <summary>Se é preciso ler o nome ou a deficiência de todos, e não só de quem a página mostra.</summary>
    internal bool LeDadoDeTodos => TipoDeDeficiencia is not null || Busca is { TrechoDoNumero: null };

    internal static PedidoDasConvocacoesDaAnalise De(FiltrosPedidosDasConvocacoes pedidos)
    {
        string? codigo = Informado(pedidos.Situacao);
        SituacaoNaAnalise? situacao = CatalogoDe<SituacaoNaAnalise>.TentarObter(codigo, out SituacaoNaAnalise lida) ? lida : null;
        Result<TermoDaBuscaNosCadastros>? busca = Informado(pedidos.Busca) is { } digitado
            ? TermoDaBuscaNosCadastros.Criar(digitado) : null;
        return new(Ler(pedidos) with { Situacao = situacao }, Informado(pedidos.TipoDeDeficiencia), busca?.Value,
            [.. RecusasDaBusca(busca), .. RecusasDaSituacao(codigo, situacao), .. RecusasDosNomes(pedidos)]);
    }

    /// <summary>O que só as chamadas lidas permitem recusar.</summary>
    internal IEnumerable<FieldError> RecusasNas(IReadOnlyList<AnaliseNaChamada> chamadas) =>
        TipoDeDeficiencia is not null && chamadas.Count > 0 && !ResumoDosConvocadosDaAnalise.EhBiopsicossocial(chamadas)
            ? [new("tipoDeDeficiencia", IndicacaoDaBancaErrors.FiltroDeDeficienciaNaoSeAplica())]
            : [];

    /// <summary>A análise que falta, ou que quem pede não alcança na fase.</summary>
    internal static FieldError RecusaDaAnalise(Guid? analiseId) => new("analiseId", analiseId is null
        ? new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a análise.")
        : IndicacaoDaBancaErrors.AnaliseInexistente());

    private static FiltroDasConvocacoesDaAnalise Ler(FiltrosPedidosDasConvocacoes pedidos) => new()
    {
        ChamadaId = pedidos.ChamadaId,
        BancaId = pedidos.BancaId,
        Modalidade = Informado(pedidos.Modalidade),
        Curso = Informado(pedidos.Curso),
        CidadeDoLocalDeOferta = Informado(pedidos.CidadeDoLocalDeOferta),
    };

    private static string? Informado(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto;

    private static IEnumerable<FieldError> RecusasDaBusca(Result<TermoDaBuscaNosCadastros>? busca) =>
        busca is { IsFailure: true } ? [new("busca", busca.Error!)] : [];

    private static IEnumerable<FieldError> RecusasDaSituacao(string? codigo, SituacaoNaAnalise? situacao) =>
        codigo is not null && situacao is null ? [new("situacao", IndicacaoDaBancaErrors.FiltroDeSituacaoInvalido())] : [];

    private static IEnumerable<FieldError> RecusasDosNomes(FiltrosPedidosDasConvocacoes pedidos) =>
    [
        .. RecusasDoTamanho("curso", pedidos.Curso, CopiaDaOfertaDeCurso.TamanhoMaximoDoNomeDoCurso),
        .. RecusasDoTamanho("cidadeDoLocalDeOferta", pedidos.CidadeDoLocalDeOferta, CopiaDaOfertaDeCurso.TamanhoMaximoDaCidade),
    ];

    private static IEnumerable<FieldError> RecusasDoTamanho(string campo, string? texto, int maximo) => texto?.Length > maximo
        ? [new(campo, new DomainError(CodigosDeValidacao.Tamanho,
            string.Create(CultureInfo.InvariantCulture, $"Informe no máximo {maximo} caracteres.")))]
        : [];

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(PedidoDasConvocacoesDaAnalise);
}
