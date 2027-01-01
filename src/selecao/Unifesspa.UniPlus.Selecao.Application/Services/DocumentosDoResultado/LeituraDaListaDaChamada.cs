namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Lê os dados atuais da lista do resultado de uma chamada.</summary>
public sealed class LeituraDaListaDaChamada(
    LocalizacaoDaChamada localizacao, ConferenciaDoQueImpedeOResultado conferencia, LinhasDaListaDaChamada linhas,
    ConfiguracaoVigenteDoProcesso configuracoes, INomesDasInscricoes nomes, IResolvedorFusoInstitucional fuso,
    ILogger<OrigemDaListaDaChamada> logger)
{
    internal async Task<Result<ChamadaLocalizada>> LocalizarAsync(
        Guid processoId, Guid chamadaId, string item, DateTimeOffset instante, CancellationToken cancellationToken) =>
        await localizacao.LocalizarPeloItemAsync(processoId, chamadaId, item, instante, cancellationToken).ConfigureAwait(false);

    internal async Task<Result<SituacaoDoResultado>> ConferirAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<FormulariosDaChamada> envio = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada.Chamada), chamada.Origem.Versoes);
        return envio.IsFailure ? Result<SituacaoDoResultado>.Failure(envio.Error!)
            : await conferencia.ConferirAsync(chamada, envio.Value!, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<Result<DadosDaOrigem>> LerAsync(DocumentoDoResultado documento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ChamadaLocalizada> chamada = await LocalizarAsync(documento.ProcessoSeletivoId, ((ChamadaDeOrigem)documento.Origem).ChamadaId,
            documento.ItemDoEdital, instante, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<DadosDaOrigem>.Failure(chamada.Error!);
        Result<SituacaoDoResultado> situacao = await ConferirAsync(chamada.Value!, cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure) return Result<DadosDaOrigem>.Failure(situacao.Error!);
        return situacao.Value!.Impedimentos.Count > 0
            ? Result<DadosDaOrigem>.ValidationFailure([.. situacao.Value.Impedimentos])
            : await MontarDadosAsync(chamada.Value!, documento.PedidoEm, documento.Id, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<Result<DadosDaOrigem>> MontarDadosAsync(
        ChamadaLocalizada chamada, DateTimeOffset instante, Guid documentoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(
            chamada.Origem.ProcessoId, chamada.Versao.Congelada.Id, cancellationToken).ConfigureAwait(false);
        if (versao.IsFailure) return Result<DadosDaOrigem>.Failure(versao.Error!);
        Result<IReadOnlyList<LinhaDaListaDaChamada>> lidas = await linhas.MontarAsync(chamada, cancellationToken).ConfigureAwait(false);
        return lidas.IsFailure ? Result<DadosDaOrigem>.Failure(lidas.Error!)
            : await DosDadosAsync(chamada, versao.Value!, lidas.Value!, instante, documentoId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DadosDaOrigem>> DosDadosAsync(ChamadaLocalizada chamada, ConfiguracaoVigente versao,
        IReadOnlyList<LinhaDaListaDaChamada> lidas, DateTimeOffset instante, Guid documentoId, CancellationToken cancellationToken)
    {
        FormaDoNomePublico forma = LeituraDosDadosDoDocumento.FormaDoNome(versao.Configuracao);
        IReadOnlyList<NomeGravado> gravados = await DadosDaListaDaChamada.LerNomesAsync(lidas, forma, nomes, cancellationToken).ConfigureAwait(false);
        ResultadoNoDocumento resultado = LeituraDosDadosDoDocumento.Resultado(versao, chamada.Item.Identidade.Chave);
        Result<string> local = AssinantesNoDocumento.LocalEData(resultado.Municipio, instante, fuso);
        return local.IsFailure ? Result<DadosDaOrigem>.Failure(local.Error!)
            : Result<DadosDaOrigem>.Success(new DadosDaListaDaChamada(lidas, forma, gravados, resultado, local.Value!, documentoId, logger));
    }
}
