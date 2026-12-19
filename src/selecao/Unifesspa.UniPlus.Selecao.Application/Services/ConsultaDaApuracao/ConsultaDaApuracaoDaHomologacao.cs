namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using System.Globalization;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConsultaDaApuracaoDaHomologacao(ApuracaoPaginadaDaHomologacao apuracao, ProjetorDaApuracao projetor)
{
    internal async Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> ConsultarAsync(ConsultarApuracaoDaHomologacaoQuery query, CancellationToken cancellationToken)
    {
        Result<PaginaApuradaDaHomologacao> resultado = await apuracao.ApurarPaginaAsync(query.ParaPedido(), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>.ValidationFailure(resultado.Errors);
        PaginaApuradaDaHomologacao apurada = resultado.Value!;
        ApuracaoDaInscricaoDto[] itens = apurada.Pagina.Itens.Select(linha => ConversaoDaApuracao.Converter(linha)).ToArray();
        await projetor.RegistrarAsync(apurada.Decisoes, apurada.Pagina.Itens, cancellationToken).ConfigureAwait(false);
        return Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>.Success(new(itens, apurada.Pagina.Anterior, apurada.Pagina.Proximo,
            apurada.Pagina.Total, apurada.VersaoRegenteId, apurada.Ciclo, apurada.ResultadoPublicado));
    }

    internal async Task<Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>>> ListarIdentificadoresAsync(ListarIdentificadoresDaApuracaoQuery query, CancellationToken cancellationToken)
    {
        Result<PaginaApuradaDaHomologacao> resultado = await apuracao.ApurarPaginaAsync(query.ParaPedido(), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure) return Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>>.ValidationFailure(resultado.Errors);
        PaginaApuradaDaHomologacao apurada = resultado.Value!;
        IdentificadorDaInscricaoDto[] itens = apurada.Pagina.Itens.Select(linha =>
            new IdentificadorDaInscricaoDto(linha.InscricaoId, linha.NumeroDaInscricao)).ToArray();
        await projetor.RegistrarAsync(apurada.Decisoes, apurada.Pagina.Itens, cancellationToken).ConfigureAwait(false);
        return Result<ResultadoDaApuracaoPaginada<IdentificadorDaInscricaoDto>>.Success(new(itens, apurada.Pagina.Anterior, apurada.Pagina.Proximo,
            apurada.Pagina.Total, apurada.VersaoRegenteId, apurada.Ciclo, apurada.ResultadoPublicado));
    }
}
