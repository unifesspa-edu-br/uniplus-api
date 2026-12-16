namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDaPublicacaoDaOcorrencia(
    ConfiguracaoVigenteDoProcesso configuracoes,
    LeituraDosCiclosDosItens ciclos,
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
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(processoId, vigente.Value.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(lidos.Error!);
        return await ProjetarAsync(processoId, new(produto.Item.Chave, chamadaId, bancaId), ciclo, lidos.Value!.Cadeias, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> ProjetarAsync(
        Guid processoId, OcorrenciaDaPublicacao ocorrencia, int ciclo, CadeiasDosProdutosPrevistos cadeias, CancellationToken cancellationToken)
    {
        AtoDoProcesso? original = cadeias.PublicacoesOriginaisDe(ocorrencia).FirstOrDefault(a => CadeiasDosProdutosPrevistos.CicloDaPublicacao(a) == ciclo);
        if (original is null) return NaoEncontrado();
        AtoDoProcessoDto[] atos = await ProjecaoDosAtosDoProcesso.ProjetarAsync(
            processoId, [original, .. cadeias.CorrecoesDe(original)], documentos, certames, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<AtoDoProcessoDto>>.Success(atos);
    }

    private static Result<IReadOnlyList<AtoDoProcessoDto>> NaoEncontrado() =>
        Result<IReadOnlyList<AtoDoProcessoDto>>.Failure(new DomainError(AtoDoProcessoErrorCodes.NaoEncontrado, "Ato do processo não encontrado."));
}
