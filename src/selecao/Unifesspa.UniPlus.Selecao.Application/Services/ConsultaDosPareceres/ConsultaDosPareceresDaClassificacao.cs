namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Decide o acesso, lê tudo no mesmo instante, registra o acesso a cada inscrição mostrada e só então lê os nomes.</summary>
internal sealed class ConsultaDosPareceresDaClassificacao(AberturaDaConsulta abertura, InscricoesDaBancaNoCalculo inscricoes,
    DetalheDasInscricoesDaBanca detalhes, SituacaoDosResultadosDaBanca situacoes, ProjetorDosPareceres projetor, IPaginadorEmMemoria paginador,
    ILeituraNoMesmoInstante leitura) : IConsultaDosPareceresDaClassificacao
{
    public Task<Result<IReadOnlyList<SituacaoDosPareceresDto>>> SituarAsync(Guid processoSeletivoId, AtoAutorizadoDaBanca ato, CancellationToken ct) =>
        leitura.LerAsync(async cancelamento =>
        {
            Result<ConfiguracaoVigente> edital = await abertura.EditalAsync(processoSeletivoId, ato, cancelamento).ConfigureAwait(false);
            return edital.IsSuccess
                ? await situacoes.ListarAsync(processoSeletivoId, ato, edital.Value!, cancelamento).ConfigureAwait(false)
                : Result<IReadOnlyList<SituacaoDosPareceresDto>>.ValidationFailure(edital.Errors);
        }, ct);

    public Task<Result<PaginaDaConsulta<InscricaoComParecerDto>>> ListarAsync(PedidoDeConsulta pedido, CancellationToken ct) =>
        PaginarAsync(pedido, detalhes.DetalharAsync,
            (decisoes, itens, cancelamento) => projetor.NomearAsync(pedido.ProcessoSeletivoId, itens, decisoes, cancelamento), ct);

    public Task<Result<PaginaDaConsulta<IdentificadorDaInscricaoAvaliadaDto>>> ListarIdentificadoresAsync(PedidoDeConsulta pedido, CancellationToken ct) =>
        PaginarAsync(pedido, static (_, linhas, _, _) => Task.FromResult<IReadOnlyList<IdentificadorDaInscricaoAvaliadaDto>>(
            [.. linhas.Select(static linha => new IdentificadorDaInscricaoAvaliadaDto(linha.InscricaoId, linha.NumeroDaInscricao))]),
            static (_, itens, _) => Task.FromResult(itens), ct);

    /// <param name="completar">O que só se lê depois de registrado o acesso.</param>
    private async Task<Result<PaginaDaConsulta<TItem>>> PaginarAsync<TItem>(PedidoDeConsulta pedido,
        Func<CalculoDaClassificacao, IReadOnlyList<LinhaDoParecer>, DecisoesDaProjecao, CancellationToken, Task<IReadOnlyList<TItem>>> converter,
        Func<DecisoesDaProjecao, IReadOnlyList<TItem>, CancellationToken, Task<IReadOnlyList<TItem>>> completar, CancellationToken ct)
    {
        Result<DecisoesDaProjecao> decisoes = await projetor.DecidirAsync(pedido.ProcessoSeletivoId, pedido.Ato, ct).ConfigureAwait(false);
        if (decisoes.IsFailure) return Result<PaginaDaConsulta<TItem>>.Failure(decisoes.Error!);
        Result<PaginaConvertida<TItem>> lida = await leitura.LerAsync(
            cancelamento => LerAsync(pedido, converter, decisoes.Value!, cancelamento), ct).ConfigureAwait(false);
        if (lida.IsFailure) return Result<PaginaDaConsulta<TItem>>.ValidationFailure(lida.Errors);
        (PaginaEmMemoria<LinhaDoParecer> pagina, IReadOnlyList<TItem> itens) = lida.Value!;
        await projetor.RegistrarAsync(decisoes.Value!, pagina.Itens, ct).ConfigureAwait(false);
        IReadOnlyList<TItem> completos = await completar(decisoes.Value!, itens, ct).ConfigureAwait(false);
        return Result<PaginaDaConsulta<TItem>>.Success(new(completos, pagina.Anterior, pagina.Proximo, pagina.Total));
    }

    private async Task<Result<PaginaConvertida<TItem>>> LerAsync<TItem>(PedidoDeConsulta pedido,
        Func<CalculoDaClassificacao, IReadOnlyList<LinhaDoParecer>, DecisoesDaProjecao, CancellationToken, Task<IReadOnlyList<TItem>>> converter,
        DecisoesDaProjecao decisoes, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> edital = await abertura.EditalAsync(pedido.ProcessoSeletivoId, pedido.Ato, ct).ConfigureAwait(false);
        if (edital.IsFailure) return Result<PaginaConvertida<TItem>>.ValidationFailure(edital.Errors);
        Result<CalculoDaClassificacao> calculo = await abertura.CalculoAsync(
            pedido.ProcessoSeletivoId, pedido.Ato, pedido.CalculoId, edital.Value!, ct).ConfigureAwait(false);
        if (calculo.IsFailure) return Result<PaginaConvertida<TItem>>.ValidationFailure(calculo.Errors);
        IReadOnlyList<LinhaDoParecer> linhas = await inscricoes.ListarAsync(calculo.Value!, pedido.Ato, edital.Value!, ct).ConfigureAwait(false);
        PaginaEmMemoria<LinhaDoParecer> pagina = paginador.PaginarNaOrdem(linhas, pedido.Filtro.Admite, pedido.Pagina, Forma(pedido));
        return Result<PaginaConvertida<TItem>>.Success(new(pagina, await converter(calculo.Value!, pagina.Itens, decisoes, ct).ConfigureAwait(false)));
    }

    // Quem recebe parecer entre duas páginas muda de situação, mas não de lugar: a continuação só é recusada se o pedido mudar.
    private static string?[] Forma(PedidoDeConsulta pedido) =>
        [pedido.CalculoId.ToString("D"), pedido.Filtro.Sentido?.Codigo(), pedido.Filtro.Situacao?.Codigo(), pedido.Filtro.Grupo];

    private sealed record PaginaConvertida<TItem>(PaginaEmMemoria<LinhaDoParecer> Pagina, IReadOnlyList<TItem> Itens);
}
