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
    IDocumentoDaInscricaoRepository documentos, IArquivoDoCandidatoStorage storage, DocumentosAReenviarDaPessoa aReenviar,
    TimeProvider relogio)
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
        Result<IReadOnlyList<DecisaoContestada>> contestaveis = await direito
            .ConferirAsync(situacao.Resultado, situacao.Inscricao, cancellationToken).ConfigureAwait(false);
        DestinoDoDocumento? destino = await LocalizarAsync(situacao, command, contestaveis.IsSuccess, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> recusas = Recusas(situacao, command, destino, contestaveis, agora);

        return recusas.Count > 0
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(recusas)
            : await CriarArquivoAsync(situacao, destino!, command, agora, cancellationToken).ConfigureAwait(false);
    }

    // O documento do formulário do recurso vale para a própria pessoa; o recusado no parecer só se procura para quem pode recorrer.
    private async Task<DestinoDoDocumento?> LocalizarAsync(
        SituacaoNoPrazo situacao, IniciarEnvioDeDocumentoDoRecursoCommand command, bool podeRecorrer, CancellationToken cancellationToken)
    {
        if (command.ExigenciaId is not { } exigenciaId)
        {
            return null;
        }

        string? membro = string.IsNullOrWhiteSpace(command.OcorrenciaId) ? null : command.OcorrenciaId;
        if (membro is null && ExigenciasDoRecurso.Localizar(situacao.Resultado, exigenciaId) is { } doFormulario)
        {
            return new(doFormulario, Pessoa: null);
        }

        return podeRecorrer ? await DoParecerAsync(situacao, exigenciaId, membro, cancellationToken).ConfigureAwait(false) : null;
    }

    private async Task<DestinoDoDocumento?> DoParecerAsync(
        SituacaoNoPrazo situacao, Guid exigenciaId, string? membro, CancellationToken cancellationToken)
    {
        DocumentosRecusados recusados = await aReenviar
            .ListarAsync(situacao.Resultado, situacao.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        DocumentoRecusadoDaPessoa? recusado = recusados.Documentos.SingleOrDefault(item => item.Documento.ExigenciaId == exigenciaId
            && string.Equals(item.Documento.OcorrenciaId, membro, StringComparison.Ordinal));

        return recusado is null ? null : new(recusado.Exigencia, membro is null ? null : (recusado.GrupoCodigo!, membro));
    }

    // Todas juntas. Sem a exigência, só o formato e o tamanho dela deixam de ser conferidos: o que nenhuma exigência aceita sai do mesmo jeito.
    private static IReadOnlyList<FieldError> Recusas(
        SituacaoNoPrazo situacao, IniciarEnvioDeDocumentoDoRecursoCommand command, DestinoDoDocumento? destino,
        Result<IReadOnlyList<DecisaoContestada>> contestaveis, DateTimeOffset agora) =>
    [
        .. RecusasDoRecursoApresentado.DoPrazo(situacao.Resultado.Prazo, agora),
        .. contestaveis.IsFailure ? [new FieldError(null, contestaveis.Error!)] : Array.Empty<FieldError>(),
        .. destino is null
            ? RecusasSemExigencia(command, PodeSerDaLista(situacao, contestaveis))
            : ArquivoDaApresentacao.RecusasDoArquivo(destino.Exigencia, command.TipoDeMidia, command.TamanhoBytes),
        .. command.TamanhoBytes is null ? [PedidoDeEnvioCompleto.TamanhoAusente] : Array.Empty<FieldError>(),
    ];

    // Só o resultado de chamada tem lista de não aceitos. Sem o direito de recorrer ela não se lê, e o documento pode constar
    // dela mesmo que já não esteja na versão do prazo: não se diz que não é aceito.
    private static bool PodeSerDaLista(SituacaoNoPrazo situacao, Result<IReadOnlyList<DecisaoContestada>> contestaveis) =>
        contestaveis.IsFailure && situacao.Resultado.ChamadaId is not null;

    private static IReadOnlyList<FieldError> RecusasSemExigencia(IniciarEnvioDeDocumentoDoRecursoCommand command, bool semResposta) =>
    [
        .. RecusasDaExigencia(command, semResposta),
        .. ArquivoDaApresentacao.RecusasDoTipoDeMidiaNuncaAceito(command.TipoDeMidia),
        .. ArquivoDaApresentacao.RecusasDoTamanhoSemExigencia(command.TamanhoBytes),
    ];

    private static IReadOnlyList<FieldError> RecusasDaExigencia(IniciarEnvioDeDocumentoDoRecursoCommand command, bool semResposta)
    {
        if (command.ExigenciaId is null)
        {
            return [PedidoDeEnvioCompleto.ExigenciaAusente];
        }

        return semResposta
            ? []
            : [new FieldError("exigenciaId", new DomainError(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada, "Este recurso não aceita este documento."))];
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> CriarArquivoAsync(
        SituacaoNoPrazo situacao, DestinoDoDocumento destino, IniciarEnvioDeDocumentoDoRecursoCommand command, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ApresentacaoDeDocumento documento = await ObterOuCriarDocumentoAsync(situacao, destino, agora, cancellationToken).ConfigureAwait(false);
        Result<ArquivoDaApresentacao> arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(documento.Id), situacao.Inscricao.Id, destino.Exigencia,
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
        SituacaoNoPrazo situacao, DestinoDoDocumento destino, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        PreenchimentoDoRecurso preenchimento = await doRecurso
            .ObterPreenchimentoAsync(situacao.Inscricao.Id, situacao.Resultado.Prazo.Id, cancellationToken).ConfigureAwait(false)
            ?? await CriarPreenchimentoAsync(situacao, agora, cancellationToken).ConfigureAwait(false);
        ArquivosDoRecurso arquivos = await doRecurso.ListarArquivosAsync(preenchimento, cancellationToken).ConfigureAwait(false);
        if (arquivos.DocumentoDaExigencia(destino.Exigencia.Id, destino.Pessoa?.MembroId) is { } existente)
        {
            return existente;
        }

        ApresentacaoDeDocumento novo = ApresentacaoDeDocumento.DoRecurso(
            preenchimento.RecursoId, situacao.Inscricao.Id, preenchimento.Id, destino.Exigencia, destino.Pessoa);
        await documentos.AdicionarApresentacaoAsync(novo, cancellationToken).ConfigureAwait(false);
        return novo;
    }

    // Quem ainda não recorreu reserva aqui o identificador que a apresentação usará; quem já recorreu usa o do recurso.
    private Task<PreenchimentoDoRecurso> CriarPreenchimentoAsync(
        SituacaoNoPrazo situacao, DateTimeOffset agora, CancellationToken cancellationToken) =>
        doRecurso.CriarPreenchimentoAsync(
            new(situacao.Inscricao.Id, situacao.Apresentado?.Id ?? Guid.CreateVersion7(agora), situacao.Resultado.Prazo,
                situacao.Resultado.Formulario.Codigo.Valor, ExigenciasDoRecurso.FaseDoFormulario(situacao.Resultado), agora),
            cancellationToken);

    private sealed record DestinoDoDocumento(DocumentoExigido Exigencia, (string GrupoCodigo, string MembroId)? Pessoa);
}
