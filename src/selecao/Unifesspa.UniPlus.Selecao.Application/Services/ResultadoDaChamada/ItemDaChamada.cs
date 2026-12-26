namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O item do edital que uma chamada publica, procurado na versão que ela fixou: o identificador do item só vale dentro de uma
/// versão, e a chave dele vale de uma versão para outra.
/// </summary>
public sealed class ItemDaChamada(
    IChamadasPublicadasReader chamadas, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope registroCodecs, TimeProvider relogio)
{
    /// <returns>Nulo quando o processo não tem a chamada publicada ou a versão dela não declara o item.</returns>
    public async Task<Result<IdentidadeDoItemDoEdital?>> LocalizarAsync(
        Guid processoId, Guid chamadaId, Guid produtoId, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        IReadOnlyList<ChamadaPublicadaView> publicadas = await chamadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        ChamadaPublicadaView? chamada = publicadas.FirstOrDefault(
            lida => lida.ChamadaId == chamadaId && ChamadasDoProcesso.PodeTerResultado(lida, agora));

        return chamada is null
            ? Result<IdentidadeDoItemDoEdital?>.Success(null)
            : await NaVersaoFixadaAsync(processoId, chamada.VersaoConfiguracaoId, produtoId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IdentidadeDoItemDoEdital?>> NaVersaoFixadaAsync(
        Guid processoId, Guid versaoId, Guid produtoId, CancellationToken cancellationToken)
    {
        VersaoConfiguracao versao = await processos.ObterVersaoDoProcessoAsync(processoId, versaoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A versão {versaoId}, fixada numa chamada, não pertence ao processo {processoId}.");
        Result<EnvelopeReidratado> lida = ContextoDaVersaoFixadaResolver.Reidratar(versao, registroCodecs);

        return lida.IsSuccess
            ? Result<IdentidadeDoItemDoEdital?>.Success(ProjecaoDosProdutosPrevistos.ProdutoDeclarado(lida.Value!.Configuracao, produtoId)?.Item)
            : Result<IdentidadeDoItemDoEdital?>.Failure(lida.Error!);
    }
}
