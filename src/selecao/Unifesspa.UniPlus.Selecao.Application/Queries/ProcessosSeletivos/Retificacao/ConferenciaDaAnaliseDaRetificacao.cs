namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using Abstractions;

using Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Conformidade;
using Domain.ProcessosSeletivos.LeituraDoDocumento;
using Domain.ProcessosSeletivos.Retificacao;

using DTOs;

using Kernel.Results;

using Services;
using Services.DocumentoDaConfiguracao;
using Services.Retificacao;

using Unifesspa.UniPlus.Publicacoes.Contracts;

public sealed class ConferenciaDaAnaliseDaRetificacao(
    ComparacaoComAVersaoBase comparacao, LeituraDoInstanteDoComando instantes,
    ConferenciaDoAtoEDoDocumento atos, IProcessoSeletivoRepository processos,
    AplicacaoDoDocumentoDaRetificacao aplicacao, ConferenciaDaConfiguracaoAoCongelar conferencia,
    AssinantesDasFasesNaAnalise assinantesDasFases)
{
    internal async Task<Result<AnaliseDaRetificacaoDto>> ConferirAsync(AnalisarRetificacaoQuery query, ProcessoSeletivo processo,
        DocumentoLido documento, CiclosNovosDeclarados ciclos, BaseDaRetificacao baseDaRetificacao, CancellationToken ct)
    {
        RetificacaoPeloDocumento origem = PreparacaoDaRetificacao.DoDocumento(processo, baseDaRetificacao, documento, ciclos, comparacao);
        Result<InstanteDoComando> instante = origem.LerOInstante(instantes);
        if (instante.IsFailure)
        {
            return Result<AnaliseDaRetificacaoDto>.ValidationFailure(instante.Errors);
        }
        Result<AnaliseDaRetificacaoDto> conferido = await ConferirTipoAsync(query, processo, origem, instante.Value, ct).ConfigureAwait(false);
        return conferido.IsFailure
            ? conferido
            : await CompletarComAssinantesAsync(conferido, origem, processo, ct).ConfigureAwait(false);
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> CompletarComAssinantesAsync(
        Result<AnaliseDaRetificacaoDto> conferido, RetificacaoPeloDocumento origem, ProcessoSeletivo processo, CancellationToken ct)
    {
        Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>> lidos = await assinantesDasFases.LerAsync(origem, processo, ct).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<AnaliseDaRetificacaoDto>.Failure(lidos.Error!)
            : Result<AnaliseDaRetificacaoDto>.Success(conferido.Value! with { AssinantesDasFases = lidos.Value! });
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> ConferirTipoAsync(AnalisarRetificacaoQuery query, ProcessoSeletivo processo,
        RetificacaoPeloDocumento origem, InstanteDoComando instante, CancellationToken ct)
    {
        IReadOnlyList<FieldError> ausencias = AusenciasDosAnexosDa(query.Edital);
        DadosDoAto ato = new(null, null, null, null, null, query.TipoAtoCodigo);
        Result<TipoAtoPublicadoView>? tipo = await atos.ConferirOTipoAsync(ato, instante, ct).ConfigureAwait(false);
        IReadOnlyList<FieldError> referencia = await atos.ConferirReferenciaAsync(processo, ato, origem, instante, ct).ConfigureAwait(false);
        return ausencias.Count > 0 || tipo is { IsFailure: true }
            ? await RecusasDaFormaDoAtoAsync(query, origem, ausencias, tipo, referencia, processo.Id, ct).ConfigureAwait(false)
            : await ConferirConfiguracaoAsync(query, processo, origem, instante, tipo?.Value, referencia, ct).ConfigureAwait(false);
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> RecusasDaFormaDoAtoAsync(AnalisarRetificacaoQuery query, RetificacaoPeloDocumento origem,
        IReadOnlyList<FieldError> ausencias, Result<TipoAtoPublicadoView>? tipo, IReadOnlyList<FieldError> referencia, Guid processoId, CancellationToken ct)
    {
        IReadOnlyList<FieldError> doTipo = tipo is { IsFailure: true } ? tipo.Errors : [];
        IReadOnlyList<FieldError> anexos = await RecusasDosAnexosAsync(query.Edital, processoId, origem, exigeListaLegivel: false, ct).ConfigureAwait(false);
        return AnaliseDaRetificacao.Resposta(origem.Documento.Alteracoes.PartesAlteradas(), [.. ausencias, .. doTipo, .. referencia, .. anexos]);
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> ConferirConfiguracaoAsync(AnalisarRetificacaoQuery query, ProcessoSeletivo processo,
        RetificacaoPeloDocumento origem, InstanteDoComando instante, TipoAtoPublicadoView? tipo,
        IReadOnlyList<FieldError> referencia, CancellationToken ct)
    {
        IReadOnlyList<Guid> linhagem = await processos.ObterAtosCriadoresAsync(processo.Id, ct).ConfigureAwait(false);
        Result<OrigemDoCongelamento> aplicada = await origem.AplicarAoProcessoAsync(aplicacao, processo, instante, ct).ConfigureAwait(false);
        if (aplicada.IsFailure)
        {
            return AnaliseDaRetificacao.Resposta(origem.Documento.Alteracoes.PartesAlteradas(), [.. referencia, .. aplicada.Errors]);
        }
        PeriodoDeInscricaoConferido periodo = ResolucaoDoPeriodoDeInscricao.Resolver(processo, query.PeriodoInscricaoInicio, query.PeriodoInscricaoFim);
        ReferenciasDaOperacao referencias = ReferenciasDaOperacao.DaAnalise(instante, tipo, linhagem, periodo.Periodo);
        Result<ConferenciaDaConfiguracao> resultado = await conferencia.ConferirODocumentoAsync(processo, referencias, aplicada.Value!, null, null, ct).ConfigureAwait(false);
        IReadOnlyList<FieldError> anexos = resultado.IsSuccess
            ? await RecusasDosAnexosAsync(query.Edital, processo.Id, aplicada.Value!, resultado.Value!.Leituras is not null, ct).ConfigureAwait(false)
            : [];
        return Responder(resultado, origem.Documento.Alteracoes.PartesAlteradas(), [.. anexos, .. periodo.Recusas], processo, aplicada.Value!, referencia);
    }

    private static IReadOnlyList<FieldError> AusenciasDosAnexosDa(EditalDaAnalise? edital) =>
        edital?.Anexos is { } anexos ? [.. AusenciasNaDeclaracaoDoEdital.AusenciasDosAnexos(anexos)] : [];

    private async Task<IReadOnlyList<FieldError>> RecusasDosAnexosAsync(
        EditalDaAnalise? edital, Guid processoId, OrigemDoCongelamento origem, bool exigeListaLegivel, CancellationToken ct)
    {
        if (edital is null)
        {
            return [];
        }
        EditalDeclarado declarado = new(null, null, null, null, edital.Anexos);
        return await atos.ConferirOsAnexosAsync(processoId, declarado,
            origem.AnexosVigentes(herdaOsDaVersao: exigeListaLegivel && edital.Anexos is null), ct).ConfigureAwait(false);
    }

    private static Result<AnaliseDaRetificacaoDto> Responder(Result<ConferenciaDaConfiguracao> resultado,
        IReadOnlyList<ParteAlterada> partes, IReadOnlyList<FieldError> doPedido, ProcessoSeletivo processo, OrigemDoCongelamento origem,
        IReadOnlyList<FieldError> referencia)
    {
        if (resultado.IsFailure)
        {
            return Result<AnaliseDaRetificacaoDto>.ValidationFailure([.. referencia, .. resultado.Errors]);
        }
        ConferenciaDaConfiguracao conferida = resultado.Value!;
        IReadOnlyList<FieldError> causas = ConferenciaDaConfiguracaoAoCongelar.NaOrdemDaResposta(
            conferida.AntesDoPedido, doPedido, conferida.DosDados, conferida.Operacao.Condicoes,
            origem.DeclaracaoConferida(processo), origem);
        return Result<AnaliseDaRetificacaoDto>.Success(new AnaliseDaRetificacaoDto(partes, [.. referencia, .. causas.Select(Orientar)])
        {
            DeclaracoesMantidasAusentes = DeclaracoesMantidasAusentesDa(conferida, origem, processo),
            Avisos = [.. conferida.Operacao.Condicoes.Avisos.Select(static aviso => new AvisoConformidadeDto(aviso.Codigo, aviso.Dimensao, aviso.Mensagem))],
        });
    }

    private static ItemConformidadeDto[] DeclaracoesMantidasAusentesDa(
        ConferenciaDaConfiguracao conferida, OrigemDoCongelamento origem, ProcessoSeletivo processo) =>
        conferida.Leituras is { } leituras
            ? [.. ChecklistDeConformidade.ItensDasDeclaracoesAusentes(origem.DeclaracaoConferida(processo), leituras.Cadastros, conferida.Operacao.Condicoes.DeclaracoesAusentes)
                .Select(static item => new ItemConformidadeDto(item.Codigo, item.Dimensao, item.Mensagem, item.Ok))]
            : [];

    private static FieldError Orientar(FieldError causa) =>
        causa.Error.Code == RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda
            ? causa with { Error = causa.Error with { Message = "A publicação do resultado da classificação já foi registrada. Reenvie o preenchimento integral como está na versão publicada." } }
            : causa;
}
