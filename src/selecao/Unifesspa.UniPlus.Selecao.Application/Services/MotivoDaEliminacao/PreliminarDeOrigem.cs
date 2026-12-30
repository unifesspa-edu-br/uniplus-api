namespace Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record AtoPreliminar(Guid? Id);

internal sealed class PreliminarDeOrigem(LeituraDasPublicacoesDaClassificacao publicacoes, LeituraDosCiclosDosItens ciclos)
{
    internal async Task<Result<AtoPreliminar>> LerAsync(
        OcorrenciaDoItemDoEdital item, ConfiguracaoVigente versao, DateTimeOffset? publicadoEm, CancellationToken cancellationToken)
    {
        string[] chaves = Chaves(item, versao.Configuracao);
        if (chaves.Length == 0) { return Result<AtoPreliminar>.Success(new(null)); }
        return publicadoEm is { } instante
            ? await AnteriorAsync(item.ProcessoSeletivoId, chaves, instante, cancellationToken).ConfigureAwait(false)
            : await VigenteAsync(item.ProcessoSeletivoId, versao.NumeroDaVersao, chaves, cancellationToken).ConfigureAwait(false);
    }

    private static string[] Chaves(OcorrenciaDoItemDoEdital item, ConfiguracaoPublicada configuracao)
    {
        ProjecaoDosProdutosPrevistos.Declarado[] declarados = [.. ProjecaoDosProdutosPrevistos.Declarados(configuracao)];
        ProjecaoDosProdutosPrevistos.Declarado? definitivo = declarados.FirstOrDefault(produto => produto.Item.Chave == item.ItemDoEdital);
        if (definitivo is null) { return []; }
        IReadOnlyList<Guid> esperados = PreliminaresDaMateria.Esperados(configuracao, definitivo.Id);
        return [.. declarados.Where(produto => esperados.Contains(produto.Id)).Select(static produto => produto.Item.Chave)];
    }

    private async Task<Result<AtoPreliminar>> VigenteAsync(Guid processoId, int numero, string[] chaves, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(processoId, numero, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) { return Result<AtoPreliminar>.Failure(lidos.Error!); }
        AtoDoProcesso? ato = chaves.Select(chave => lidos.Value!.AtoVigenteDe(OcorrenciaDaPublicacao.DoItem(chave)))
            .OfType<AtoDoProcesso>().OrderByDescending(static ato => ato.PublicadoEm).FirstOrDefault();
        return Result<AtoPreliminar>.Success(new(ato?.Id));
    }

    private async Task<Result<AtoPreliminar>> AnteriorAsync(Guid processoId, string[] chaves, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PublicacaoDaClassificacao>> lidas = await publicacoes.ListarAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) { return Result<AtoPreliminar>.Failure(lidas.Error!); }
        PublicacaoDaClassificacao? origem = lidas.Value!.FirstOrDefault(publicacao => publicacao.Original.PublicadoEm < instante
            && chaves.Contains(publicacao.Original.PublicacaoComContexto?.Item.Chave ?? publicacao.Original.ItemDoEdital ?? "", StringComparer.Ordinal));
        return Result<AtoPreliminar>.Success(new(origem?.UltimoAtoId));
    }
}
