namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;

public sealed class ConsultaDaApuracaoDaHomologacao(ApuracaoPaginadaDaHomologacao apuracao, ProjetorDaApuracao projetor)
{
    internal Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> ConsultarAsync(ConsultarApuracaoDaHomologacaoQuery query, CancellationToken cancellationToken) =>
        PaginarAsync(query.Pedido, ConversaoDaApuracao.Converter, cancellationToken);

    internal Task<Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>>> ListarIdentificadoresAsync(ListarIdentificadoresDaApuracaoQuery query, CancellationToken cancellationToken) =>
        PaginarAsync(query.Pedido, static linha => new IdentificadorDaInscricaoDto(linha.InscricaoId, linha.NumeroDaInscricao), cancellationToken);

    private async Task<Result<ResultadoDaApuracaoPaginada<TItem>>> PaginarAsync<TItem>(
        PedidoDaApuracaoPaginada pedido, Func<LinhaApurada, TItem> converter, CancellationToken cancellationToken)
    {
        Result<PaginaApuradaDaHomologacao> resultado = await apuracao.ApurarPaginaAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return Result<ResultadoDaApuracaoPaginada<TItem>>.ValidationFailure(resultado.Errors);
        PaginaApuradaDaHomologacao apurada = resultado.Value!;
        TItem[] itens = apurada.Pagina.Itens.Select(converter).ToArray();
        await projetor.RegistrarAsync(apurada.Exercida, apurada.Pagina.Itens, cancellationToken).ConfigureAwait(false);
        return Result<ResultadoDaApuracaoPaginada<TItem>>.Success(new(itens, apurada.Pagina.Anterior, apurada.Pagina.Proximo,
            apurada.Pagina.Total, apurada.VersaoRegenteId, apurada.Ciclo, apurada.ResultadoPublicado));
    }
}
