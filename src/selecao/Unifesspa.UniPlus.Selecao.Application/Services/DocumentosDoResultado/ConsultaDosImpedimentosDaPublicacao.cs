namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz o que impede publicar o resultado de um item do edital que decide a classificação: no cálculo, pela mesma conferência usada
/// para gerar o documento e para publicar; no documento, se está pronto e atual. Não trava o processo: lê tudo no mesmo instante, e a
/// resposta vale para ele.
/// </summary>
/// <remarks>Não autoriza: quem chama decide a permissão antes.</remarks>
public sealed class ConsultaDosImpedimentosDaPublicacao(ILeituraNoMesmoInstante leitura, ConfiguracaoVigenteDoProcesso configuracoes,
    LeituraDaOcorrenciaDoItem ocorrencias, LeituraDoResultadoPublicado publicados, IDocumentosDoResultadoRepository documentos,
    ConferenciaDoCalculoDoDocumento doCalculo, ConferenciaDoDocumentoNaPublicacao doDocumento)
{
    /// <param name="contaPodeAbrirArquivos">Se quem consulta poderia abrir os arquivos do documento.</param>
    /// <returns>A conferência, ou a recusa quando o item não decide a classificação ou a versão autorizada não pode ser lida.</returns>
    internal Task<Result<ImpedimentosDaPublicacaoDoResultadoDto>> ObterAsync(
        ObterImpedimentosDaPublicacaoQuery query, bool contaPodeAbrirArquivos, DateTimeOffset instante, CancellationToken cancellationToken) =>
        leitura.LerAsync(async cancelamento =>
        {
            Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(
                query.ProcessoSeletivoId, query.Item.VersaoConfiguracaoId, cancelamento).ConfigureAwait(false);
            if (lida.IsFailure) return Falha(lida.Error!);
            if (CausasQueImpedemOCalculo.DoItem(lida.Value!.Configuracao, query.Item.ProdutoId).FirstOrDefault() is { } semDecisao)
                return Falha(semDecisao);
            Result<OcorrenciaDoItemDoEdital> item = await ocorrencias.LerAsync(
                query.ProcessoSeletivoId, query.Item.ProdutoId, lida.Value, cancelamento).ConfigureAwait(false);
            return item.IsFailure
                ? Falha(item.Error!)
                : await DoItemAsync(item.Value!, query.Item.ProdutoId, lida.Value, contaPodeAbrirArquivos, instante, cancelamento).ConfigureAwait(false);
        }, cancellationToken);

    private async Task<Result<ImpedimentosDaPublicacaoDoResultadoDto>> DoItemAsync(OcorrenciaDoItemDoEdital item, Guid produtoId,
        ConfiguracaoVigente vigente, bool contaPodeAbrirArquivos, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ResultadoPublicadoDoItem> publicado = await publicados.LerAsync(item.ProcessoSeletivoId,
            IdentidadeDoItemDoEdital.DaChaveGravada(item.ItemDoEdital), vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (publicado.IsFailure) return Falha(publicado.Error!);
        DocumentoDoResultado? documento = await documentos.ObterUltimoDeCalculoNoCicloAsync(item, cancellationToken).ConfigureAwait(false);
        ExigenciaDoCalculoNaPublicacao exigencia = ConferenciaDaExigenciaDoCalculo.Conferir(vigente.Configuracao, produtoId);
        ImpedimentosDaPublicacaoDoResultadoDto resposta = new(contaPodeAbrirArquivos, CodigoComRotulo<ExigenciaDoCalculo>.De(Codigo(exigencia)),
            Citar(Causas(exigencia, vigente.Configuracao, produtoId)), CalculoId: null, NaResposta(documento, instante), null, instante);
        return publicado.Value switch
        {
            ResultadoPublicadoDoItem.ComCalculo comCalculo => Sucesso(resposta with { CalculoId = comCalculo.CalculoId }),
            ResultadoPublicadoDoItem.SemCalculo => Sucesso(resposta),
            _ when !exigencia.CalculoExigido => Sucesso(Conferida(resposta, null, documentoAtual: false, exigencia.Recusas)),
            _ => await ComCalculoExigidoAsync(resposta, item.ProcessoSeletivoId, produtoId, vigente, documento, cancellationToken).ConfigureAwait(false),
        };
    }

    // As duas conferências releem as inscrições. O resultado já publicado e o que não sai de um cálculo não precisam delas.
    private async Task<Result<ImpedimentosDaPublicacaoDoResultadoDto>> ComCalculoExigidoAsync(ImpedimentosDaPublicacaoDoResultadoDto resposta,
        Guid processoId, Guid produtoId, ConfiguracaoVigente vigente, DocumentoDoResultado? documento, CancellationToken cancellationToken)
    {
        Result<CalculoDoDocumentoConferido> lido = await doCalculo.ConferirAsync(
            processoId, produtoId, vigente, resposta.ConferidoEm, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Falha(lido.Error!);
        CalculoDoDocumentoConferido conferido = lido.Value!;
        // O documento de um cálculo que será refeito também será: conferi-lo só repetiria a causa.
        if (conferido.Calculo is null) return Sucesso(Conferida(resposta, conferido.UltimoCalculoId, documentoAtual: false, conferido.Recusas));
        DomainError? recusaDoDocumento = await doDocumento.RecusaAsync(documento, resposta.ConferidoEm, cancellationToken).ConfigureAwait(false);
        bool atual = recusaDoDocumento is null;
        if (atual && documento is not null)
            recusaDoDocumento = await doDocumento.RecusaPorFaltaDeAssinadoAsync(documento, cancellationToken).ConfigureAwait(false);
        return Sucesso(Conferida(resposta, conferido.UltimoCalculoId, atual,
            recusaDoDocumento is null ? conferido.Recusas : [.. conferido.Recusas, recusaDoDocumento]));
    }

    private static IReadOnlyList<DomainError> Causas(ExigenciaDoCalculoNaPublicacao exigencia, ConfiguracaoPublicada configuracao, Guid produtoId) =>
        exigencia.CalculoExigido ? [] : ConferenciaDoCalculoDoDocumento.SemCalculoNoSistema(exigencia, configuracao, produtoId);

    private static ExigenciaDoCalculo Codigo(ExigenciaDoCalculoNaPublicacao exigencia) => exigencia switch
    {
        { Recusas.Count: > 0 } => ExigenciaDoCalculo.ConfiguracaoIncompleta,
        { CalculoExigido: true } => ExigenciaDoCalculo.CalculoExigido,
        _ => ExigenciaDoCalculo.SemCalculoNoSistema,
    };

    private static DocumentoNosImpedimentosDaPublicacaoDto? NaResposta(DocumentoDoResultado? documento, DateTimeOffset instante) => documento is null
        ? null
        : new(documento.Id, CodigoComRotulo<SituacaoDoDocumentoDoResultado>.De(documento.SituacaoEm(instante)), Atual: null);

    private static ImpedimentosDaPublicacaoDoResultadoDto Conferida(
        ImpedimentosDaPublicacaoDoResultadoDto resposta, Guid? calculoId, bool documentoAtual, IReadOnlyList<DomainError> impedimentos) => resposta with
        {
            CalculoId = calculoId,
            Documento = resposta.Documento is { } documento && documento.Situacao.Codigo == SituacaoDoDocumentoDoResultado.Pronto.Codigo()
                ? documento with { Atual = documentoAtual }
                : resposta.Documento,
            ImpedimentosDaPrimeiraPublicacao = Citar(impedimentos),
        };

    private static CausaDoImpedimentoDaPublicacaoDto[] Citar(IReadOnlyList<DomainError> causas) =>
        [.. causas.Select(static causa => new CausaDoImpedimentoDaPublicacaoDto(causa.Code, causa.Message))];

    private static Result<ImpedimentosDaPublicacaoDoResultadoDto> Sucesso(ImpedimentosDaPublicacaoDoResultadoDto resposta) =>
        Result<ImpedimentosDaPublicacaoDoResultadoDto>.Success(resposta);

    private static Result<ImpedimentosDaPublicacaoDoResultadoDto> Falha(DomainError erro) =>
        Result<ImpedimentosDaPublicacaoDoResultadoDto>.Failure(erro);
}
