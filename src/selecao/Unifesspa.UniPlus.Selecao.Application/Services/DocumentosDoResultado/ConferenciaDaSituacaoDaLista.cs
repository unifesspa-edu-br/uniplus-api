namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A versão vigente de que a lista sai.</summary>
internal sealed record SituacaoConferidaDaLista(Guid VersaoConfiguracaoId);

/// <summary>A situação do resultado e os assinantes da lista, com a versão vigente conferida antes das recusas que se acumulam.</summary>
public sealed class ConferenciaDaSituacaoDaLista(
    ConfiguracaoVigenteDoProcesso configuracoes, LeituraDaListaDaChamada leitura, ConferenciaDosAssinantesDoResultado assinantes)
{
    internal async Task<Result<SituacaoConferidaDaLista>> ConferirNoPedidoAsync(
        ChamadaLocalizada chamada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(chamada.Origem.ProcessoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<SituacaoConferidaDaLista>.Failure(vigente.Error!);
        if (vigente.Value!.NumeroDaVersao != chamada.Origem.NumeroDaVersaoVigente)
            return Result<SituacaoConferidaDaLista>.Failure(AtoAutorizadoDaBanca.ConfiguracaoMudou);
        Result<AssinantesDaEmissao> assinam = await ConferirComAsync(vigente.Value.Configuracao, chamada, cancellationToken).ConfigureAwait(false);
        return assinam.IsFailure ? Result<SituacaoConferidaDaLista>.ValidationFailure(assinam.Errors)
            : Result<SituacaoConferidaDaLista>.Success(new(vigente.Value.VersaoConfiguracaoId));
    }

    internal async Task<Result<AssinantesDaEmissao>> ReconferirAsync(
        ChamadaLocalizada chamada, Guid versaoAutorizada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(chamada.Origem.ProcessoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return Result<AssinantesDaEmissao>.Failure(vigente.Error!);
        return vigente.Value!.VersaoConfiguracaoId != versaoAutorizada
            ? Result<AssinantesDaEmissao>.Failure(AtoAutorizadoDaBanca.ConfiguracaoMudou)
            : await ConferirComAsync(vigente.Value.Configuracao, chamada, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AssinantesDaEmissao>> ConferirComAsync(
        ConfiguracaoPublicada configuracao, ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<SituacaoDoResultado> situacao = await leitura.ConferirAsync(chamada, cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure) return Result<AssinantesDaEmissao>.Failure(situacao.Error!);
        Result<AssinantesDaEmissao> assinam = await assinantes.ConferirAsync(configuracao, chamada.Origem.Fase, cancellationToken).ConfigureAwait(false);
        FieldError[] recusas = [.. situacao.Value!.Impedimentos, .. assinam.IsFailure ? assinam.Errors : []];
        return recusas.Length > 0 ? Result<AssinantesDaEmissao>.ValidationFailure(recusas) : assinam;
    }
}
