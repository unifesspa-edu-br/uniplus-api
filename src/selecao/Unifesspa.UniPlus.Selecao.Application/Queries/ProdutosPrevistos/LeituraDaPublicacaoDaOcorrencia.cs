namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class LeituraDaPublicacaoDaOcorrencia(
    ConfiguracaoVigenteDoProcesso configuracoes,
    IAtoDoProcessoRepository atos,
    IDocumentoAPublicarRepository documentos,
    ICertameDivulgadoRepository certames,
    TimeProvider relogio)
{
    internal async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> LerAsync(
        Guid processoId, Guid produtoId, Guid chamadaId, Guid? bancaId, int ciclo, CancellationToken cancellationToken)
    {
        if (ciclo < 1)
            return Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(new DomainError("uniplus.validacao.faixa", "O ciclo deve ser maior ou igual a 1."));
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(vigente.Error!);
        ProjecaoDosProdutosPrevistos.Declarado? produto = ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Value!.Configuracao, produtoId);
        if (produto is null) return NaoEncontrado();
        IReadOnlyList<AtoDoProcesso> publicacao = await atos.ListarPublicacaoDaOcorrenciaAsync(
            processoId, produto.Item, chamadaId, bancaId, ciclo, cancellationToken).ConfigureAwait(false);
        if (publicacao.Count == 0) return NaoEncontrado();
        AtoDoProcessoDto[] projetados = await ProjecaoDosAtosDoProcesso.ProjetarAsync(
            processoId, publicacao, documentos, certames, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<AtoDoProcessoDto>>.Success(projetados);
    }

    private static Result<IReadOnlyList<AtoDoProcessoDto>> NaoEncontrado() =>
        Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(new DomainError(AtoDoProcessoErrorCodes.NaoEncontrado, "Ato do processo não encontrado."));
}
