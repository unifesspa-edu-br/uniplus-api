namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ObterPublicacaoDaOcorrenciaQueryHandler(
    ItemDaChamada itens,
    IAtoDoProcessoRepository atos,
    IDocumentoAPublicarRepository documentos,
    ICertameDivulgadoRepository certames)
{
    public async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> Handle(
        ObterPublicacaoDaOcorrenciaQuery query, AcessoALeituraDasPublicacoes acesso, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);

        Result<IdentidadeDoItemDoEdital?> item = await itens
            .LocalizarAsync(query.ProcessoSeletivoId, query.ChamadaId, query.ProdutoId, cancellationToken).ConfigureAwait(false);
        Result alcance = await DecidirAsync(query, item, acesso, cancellationToken).ConfigureAwait(false);

        return alcance.IsFailure
            ? Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(alcance.Error!)
            : await ProjetarAsync(query, item.Value, cancellationToken).ConfigureAwait(false);
    }

    // A versão ilegível só aparece para quem alcança o processo: sem o item, decide a unidade dona.
    private static async Task<Result> DecidirAsync(
        ObterPublicacaoDaOcorrenciaQuery query, Result<IdentidadeDoItemDoEdital?> item, AcessoALeituraDasPublicacoes acesso,
        CancellationToken cancellationToken)
    {
        Result alcance = await acesso
            .DoItemDoEditalAsync(query.ProcessoSeletivoId, item.IsSuccess ? item.Value?.Chave : null, cancellationToken).ConfigureAwait(false);

        return alcance.IsSuccess && item.IsFailure ? Result.Failure(item.Error!) : alcance;
    }

    private async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> ProjetarAsync(
        ObterPublicacaoDaOcorrenciaQuery query, IdentidadeDoItemDoEdital? item, CancellationToken cancellationToken)
    {
        if (item is null)
        {
            return NaoEncontrado();
        }
        IReadOnlyList<AtoDoProcesso> publicacao = await atos.ListarPublicacaoDaOcorrenciaAsync(
            query.ProcessoSeletivoId, item, query.ChamadaId, query.BancaId, query.Ciclo, cancellationToken).ConfigureAwait(false);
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
