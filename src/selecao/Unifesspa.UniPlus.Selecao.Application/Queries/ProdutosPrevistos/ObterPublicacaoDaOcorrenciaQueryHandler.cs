namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ObterPublicacaoDaOcorrenciaQueryHandler(
    ConfiguracaoVigenteDoProcesso configuracoes,
    IAtoDoProcessoRepository atos,
    IDocumentoAPublicarRepository documentos,
    ICertameDivulgadoRepository certames,
    TimeProvider relogio)
{
    public async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> Handle(
        ObterPublicacaoDaOcorrenciaQuery query, AcessoALeituraDasPublicacoes acesso, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);

        Result alcance = await acesso.DoItemPrevistoAsync(query.ProcessoSeletivoId, query.ProdutoId, cancellationToken).ConfigureAwait(false);

        return alcance.IsFailure
            ? Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(alcance.Error!)
            : await ObterAsync(query, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> ObterAsync(ObterPublicacaoDaOcorrenciaQuery query, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(query.ProcessoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(vigente.Error!);
        }
        ProjecaoDosProdutosPrevistos.Declarado? produto = ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Value!.Configuracao, query.ProdutoId);
        if (produto is null)
        {
            return NaoEncontrado();
        }
        return await ProjetarAsync(query, produto, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> ProjetarAsync(
        ObterPublicacaoDaOcorrenciaQuery query, ProjecaoDosProdutosPrevistos.Declarado produto, CancellationToken cancellationToken)
    {
        IReadOnlyList<AtoDoProcesso> publicacao = await atos.ListarPublicacaoDaOcorrenciaAsync(
            query.ProcessoSeletivoId, produto.Item, query.ChamadaId, query.BancaId, query.Ciclo, cancellationToken).ConfigureAwait(false);
        if (publicacao.Count == 0)
        {
            return NaoEncontrado();
        }
        AtoDoProcessoDto[] projetados = await ProjecaoDosAtosDoProcesso.ProjetarAsync(
            query.ProcessoSeletivoId, publicacao, documentos, certames, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<AtoDoProcessoDto>>.Success(projetados);
    }

    private static Result<IReadOnlyList<AtoDoProcessoDto>> NaoEncontrado() =>
        Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(ErrosDeAtoDoProcesso.NaoEncontrado());
}
