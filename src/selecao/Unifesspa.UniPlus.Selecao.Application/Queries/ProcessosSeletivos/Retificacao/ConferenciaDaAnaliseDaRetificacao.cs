namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using Abstractions;

using Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.LeituraDoDocumento;
using Domain.ProcessosSeletivos.Retificacao;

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
        AlteracoesDoDocumento alteracoes = comparacao.Comparar(baseDaRetificacao.VersaoVigente, documento.Documento);
        DeclaracoesDoDocumento declaracoes = DeclaracoesDoDocumentoLidas.De(documento.Documento);
        DocumentoDaRetificacao enviado = DocumentoDaRetificacao.DoProcesso(alteracoes, PeriodosRetificados.Das(declaracoes), processo, declaracoes, documento.Documento);
        OrigemDoCongelamento origem = new RetificacaoPeloDocumento(baseDaRetificacao, enviado, ciclos);
        Result<InstanteDoComando> instante = origem.LerOInstante(instantes);
        if (instante.IsFailure)
        {
            return Result<AnaliseDaRetificacaoDto>.ValidationFailure(instante.Errors);
        }
        return await ConferirTipoAsync(query, processo, origem, instante.Value, alteracoes.PartesAlteradas(), ct).ConfigureAwait(false);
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
        Result<DocumentoDaConfiguracaoConferido> resultado = await conferencia.ConferirODocumentoAsync(processo, referencias, aplicada.Value!, periodo.Recusas, ct).ConfigureAwait(false);
        return resultado.Error?.Code == ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel
            ? Result<AnaliseDaRetificacaoDto>.Failure(resultado.Error)
            : AnaliseDaRetificacao.Resposta(partes, resultado.Errors);
    }
}
