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
    AplicacaoDoDocumentoDaRetificacao aplicacao, ConferenciaDaConfiguracaoAoCongelar conferencia)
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
        return await ConferirTipoAsync(query, processo, origem, instante.Value, origem.Documento.Alteracoes.PartesAlteradas(), ct).ConfigureAwait(false);
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> ConferirTipoAsync(AnalisarRetificacaoQuery query, ProcessoSeletivo processo,
        OrigemDoCongelamento origem, InstanteDoComando instante, IReadOnlyList<ParteAlterada> partes, CancellationToken ct)
    {
        DadosDoAto ato = new(null, null, null, null, null, query.TipoAtoCodigo);
        Result<TipoAtoPublicadoView>? tipo = await atos.ConferirOTipoAsync(ato, instante, ct).ConfigureAwait(false);
        if (tipo is { IsFailure: true })
        {
            return AnaliseDaRetificacao.Resposta(partes, tipo.Errors);
        }
        return await ConferirConfiguracaoAsync(query, processo, origem, instante, partes, tipo?.Value, ct).ConfigureAwait(false);
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> ConferirConfiguracaoAsync(AnalisarRetificacaoQuery query, ProcessoSeletivo processo,
        OrigemDoCongelamento origem, InstanteDoComando instante, IReadOnlyList<ParteAlterada> partes, TipoAtoPublicadoView? tipo, CancellationToken ct)
    {
        IReadOnlyList<Guid> linhagem = await processos.ObterAtosCriadoresAsync(processo.Id, ct).ConfigureAwait(false);
        Result<OrigemDoCongelamento> aplicada = await origem.AplicarAoProcessoAsync(aplicacao, processo, instante, ct).ConfigureAwait(false);
        if (aplicada.IsFailure)
        {
            return AnaliseDaRetificacao.Resposta(partes, aplicada.Errors);
        }
        PeriodoDeInscricaoConferido periodo = ResolucaoDoPeriodoDeInscricao.Resolver(processo, query.PeriodoInscricaoInicio, query.PeriodoInscricaoFim);
        ReferenciasDaOperacao referencias = ReferenciasDaOperacao.DaAnalise(instante, tipo, linhagem, periodo.Periodo);
        Result<ConferenciaDaConfiguracao> resultado = await conferencia.ConferirODocumentoAsync(processo, referencias, aplicada.Value!, null, null, ct).ConfigureAwait(false);
        return Responder(resultado, partes, periodo, processo, aplicada.Value!);
    }

    private static Result<AnaliseDaRetificacaoDto> Responder(Result<ConferenciaDaConfiguracao> resultado,
        IReadOnlyList<ParteAlterada> partes, PeriodoDeInscricaoConferido periodo, ProcessoSeletivo processo, OrigemDoCongelamento origem)
    {
        if (resultado.IsFailure)
        {
            return Result<AnaliseDaRetificacaoDto>.ValidationFailure(resultado.Errors);
        }
        ConferenciaDaConfiguracao conferida = resultado.Value!;
        IReadOnlyList<FieldError> causas = ConferenciaDaConfiguracaoAoCongelar.NaOrdemDaResposta(
            conferida.AntesDoPedido, periodo.Recusas, conferida.DosDados, conferida.Operacao.Condicoes,
            origem.DeclaracaoConferida(processo), origem);
        ItemConformidadeDto[] itens = conferida.Leituras is { } leituras
            ? [.. ChecklistDeConformidade.ItensDasDeclaracoesAusentes(origem.DeclaracaoConferida(processo), leituras.Cadastros, conferida.Operacao.Condicoes.DeclaracoesAusentes)
                .Select(static item => new ItemConformidadeDto(item.Codigo, item.Dimensao, item.Mensagem, item.Ok))]
            : [];
        return Result<AnaliseDaRetificacaoDto>.Success(new AnaliseDaRetificacaoDto(partes, [.. causas.Select(Orientar)]) { DeclaracoesMantidasAusentes = itens });
    }

    private static FieldError Orientar(FieldError causa) =>
        causa.Error.Code == RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda
            ? causa with { Error = causa.Error with { Message = "A publicação do resultado da classificação já foi registrada. Reenvie o preenchimento integral como está na versão publicada." } }
            : causa;
}
