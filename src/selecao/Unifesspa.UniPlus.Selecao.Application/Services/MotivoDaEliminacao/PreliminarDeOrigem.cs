namespace Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record AtoPreliminar(Guid? Id);

public sealed class PreliminarDeOrigem(LeituraDosCiclosDosItens ciclos)
{
    internal async Task<Result<AtoPreliminar>> LerAsync(
        OcorrenciaDoItemDoEdital item, ConfiguracaoVigente versao, CancellationToken cancellationToken)
    {
        string[] chaves = Chaves(item, versao.Configuracao);
        if (chaves.Length == 0) { return Result<AtoPreliminar>.Success(new(null)); }
        return await VigenteAsync(item.ProcessoSeletivoId, versao.NumeroDaVersao, chaves, cancellationToken).ConfigureAwait(false);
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
        AtoDoProcesso? ato = MaisRecente(chaves.Select(chave => lidos.Value!.AtoVigenteDe(OcorrenciaDaPublicacao.DoItem(chave))).OfType<AtoDoProcesso>());
        return Result<AtoPreliminar>.Success(new(ato?.Id));
    }
    internal static AtoDoProcesso? MaisRecente(IEnumerable<AtoDoProcesso> atos) =>
        atos.OrderByDescending(static ato => ato.OrdemDeRegistro).FirstOrDefault();

}
