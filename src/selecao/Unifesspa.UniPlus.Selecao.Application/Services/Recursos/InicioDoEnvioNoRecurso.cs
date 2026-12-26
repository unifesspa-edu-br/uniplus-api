namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Prepara o arquivo pendente de um documento do recurso e obtém a URL de envio. A inscrição não muda: o documento é do recurso.
/// </summary>
public sealed class InicioDoEnvioNoRecurso(
    ConsultaDoRecursoApresentado consulta, DireitoDaPessoaDeRecorrer direito, IDocumentosDoRecurso doRecurso,
    IDocumentoDaInscricaoRepository documentos, IArquivoDoCandidatoStorage storage, TimeProvider relogio)
{
    public async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarAsync(
        IniciarEnvioDeDocumentoDoRecursoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Result<SituacaoNoPrazo> situacao = await consulta.SituacaoTravadaAsync(
            command.ProcessoSeletivoId, command.PrazoId, "enviar documento no recurso", cancellationToken).ConfigureAwait(false);

        return situacao.IsFailure
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(situacao.Error!)
            : await ConferirECriarAsync(situacao.Value!, command, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> ConferirECriarAsync(
        SituacaoNoPrazo situacao, IniciarEnvioDeDocumentoDoRecursoCommand command, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        DocumentoExigido? exigencia = command.ExigenciaId is { } id ? ExigenciasDoRecurso.Localizar(situacao.Resultado, id) : null;
        IReadOnlyList<FieldError> recusas = await RecusasAsync(situacao, command, exigencia, agora, cancellationToken).ConfigureAwait(false);

        return recusas.Count > 0
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(recusas)
            : await CriarArquivoAsync(situacao, exigencia!, command, agora, cancellationToken).ConfigureAwait(false);
    }

    // Todas juntas. Sem a exigência, só o formato e o tamanho dela deixam de ser conferidos: o que nenhuma exigência aceita sai do mesmo jeito.
    private async Task<IReadOnlyList<FieldError>> RecusasAsync(
        SituacaoNoPrazo situacao, IniciarEnvioDeDocumentoDoRecursoCommand command, DocumentoExigido? exigencia, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<DecisaoContestada>> contestaveis = await direito
            .ConferirAsync(situacao.Resultado, situacao.Inscricao, cancellationToken).ConfigureAwait(false);

        return
        [
            .. RecusasDoRecursoApresentado.DoPrazo(situacao.Resultado.Prazo, agora),
            .. contestaveis.IsFailure ? [new FieldError(null, contestaveis.Error!)] : Array.Empty<FieldError>(),
            .. exigencia is null
                ? RecusasSemExigencia(command)
                : ArquivoDaApresentacao.RecusasDoArquivo(exigencia, command.TipoDeMidia, command.TamanhoBytes),
            .. command.TamanhoBytes is null ? [PedidoDeEnvioCompleto.TamanhoAusente] : Array.Empty<FieldError>(),
        ];
    }

    private static IReadOnlyList<FieldError> RecusasSemExigencia(IniciarEnvioDeDocumentoDoRecursoCommand command) =>
    [
        command.ExigenciaId is null
            ? PedidoDeEnvioCompleto.ExigenciaAusente
            : new FieldError("exigenciaId", new DomainError(
                DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada, "O formulário deste recurso não aceita este documento.")),
        .. ArquivoDaApresentacao.RecusasDoTipoDeMidiaNuncaAceito(command.TipoDeMidia),
        .. ArquivoDaApresentacao.RecusasDoTamanhoSemExigencia(command.TamanhoBytes),
    ];

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> CriarArquivoAsync(
        SituacaoNoPrazo situacao, DocumentoExigido exigencia, IniciarEnvioDeDocumentoDoRecursoCommand command, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ApresentacaoDeDocumento documento = await ObterOuCriarDocumentoAsync(situacao, exigencia, agora, cancellationToken).ConfigureAwait(false);
        Result<ArquivoDaApresentacao> arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(documento.Id), situacao.Inscricao.Id, exigencia,
            command.TipoDeMidia, command.TamanhoBytes!.Value, relogio, PrazosDoArquivoEnviado.Envio);

        return arquivo.IsFailure
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(arquivo.Errors)
            : await GravarAsync(arquivo.Value!, documento.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> GravarAsync(
        ArquivoDaApresentacao arquivo, Guid documentoId, CancellationToken cancellationToken)
    {
        string url = await storage
            .GerarUrlUploadAsync(arquivo.ObjectKey, arquivo.TipoDeMidia, PrazosDoArquivoEnviado.Envio, cancellationToken).ConfigureAwait(false);
        await documentos.AdicionarArquivoAsync(arquivo, cancellationToken).ConfigureAwait(false);

        return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Success(new(
            arquivo.Id, documentoId, new Uri(url, UriKind.Absolute), arquivo.TipoDeMidia, arquivo.ExpiraEm));
    }

    private async Task<ApresentacaoDeDocumento> ObterOuCriarDocumentoAsync(
        SituacaoNoPrazo situacao, DocumentoExigido exigencia, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        PreenchimentoDoRecurso preenchimento = await doRecurso
            .ObterPreenchimentoAsync(situacao.Inscricao.Id, situacao.Resultado.Prazo.Id, cancellationToken).ConfigureAwait(false)
            ?? await CriarPreenchimentoAsync(situacao, exigencia, agora, cancellationToken).ConfigureAwait(false);
        ArquivosDoRecurso arquivos = await doRecurso.ListarArquivosAsync(preenchimento, cancellationToken).ConfigureAwait(false);
        if (arquivos.DocumentoDaExigencia(exigencia.Id) is { } existente)
        {
            return existente;
        }

        ApresentacaoDeDocumento novo = ApresentacaoDeDocumento.DoRecurso(preenchimento.RecursoId, situacao.Inscricao.Id, preenchimento.Id, exigencia);
        await documentos.AdicionarApresentacaoAsync(novo, cancellationToken).ConfigureAwait(false);
        return novo;
    }

    // Quem ainda não recorreu reserva aqui o identificador que a apresentação usará; quem já recorreu usa o do recurso.
    private Task<PreenchimentoDoRecurso> CriarPreenchimentoAsync(
        SituacaoNoPrazo situacao, DocumentoExigido exigencia, DateTimeOffset agora, CancellationToken cancellationToken) =>
        doRecurso.CriarPreenchimentoAsync(
            new(situacao.Inscricao.Id, situacao.Apresentado?.Id ?? Guid.CreateVersion7(agora), situacao.Resultado.Prazo,
                situacao.Resultado.Formulario.Codigo.Valor, ExigenciasDoRecurso.FaseDe(situacao.Resultado, exigencia), agora),
            cancellationToken);
}
