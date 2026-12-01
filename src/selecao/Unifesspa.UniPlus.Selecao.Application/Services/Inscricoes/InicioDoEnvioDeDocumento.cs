namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Commands.DocumentosDaInscricao;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

/// <summary>Prepara a apresentação e o arquivo pendente na versão divulgada e obtém a URL de envio.</summary>
public sealed class InicioDoEnvioDeDocumento(
    VersaoDaInscricaoResolver versao, ContextoDaVersaoFixadaResolver contextos,
    IInscricaoRepository inscricaoRepository, IDocumentoDaInscricaoRepository documentoRepository,
    IArquivoDoCandidatoStorage storage, TimeProvider timeProvider, PrazoDoFormularioResolver prazo)
{
    public async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarAsync(
        Inscricao inscricao, IniciarEnvioDeDocumentoDaInscricaoCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(command);

        // Os campos que faltam são recusados antes de adotar a versão e de avançar a revisão: a recusa não altera a inscrição.
        Result<PedidoDeEnvioCompleto> completo = PedidoDeEnvioCompleto.Conferir(command);
        return completo.IsFailure
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(
                await AcrescentarRecusasIndependentesAsync(inscricao, command, completo.Errors, cancellationToken).ConfigureAwait(false))
            : await IniciarDoPedidoAsync(inscricao, completo.Value!, cancellationToken).ConfigureAwait(false);
    }

    // As recusas que não dependem do campo que falta saem junto das ausências: com a exigência informada, a inexistência dela, a
    // ocorrência inválida, a apresentação que não é desta exigência, o formato que ela não admite; sem exigência, o tipo de mídia que a
    // API nunca aceita e o tamanho vazio ou acima do teto absoluto. A leitura da exigência não adota a versão nem avança a revisão;
    // com a versão ilegível, elas são conferidas quando o pedido vier completo.
    private async Task<IReadOnlyList<FieldError>> AcrescentarRecusasIndependentesAsync(
        Inscricao inscricao, IniciarEnvioDeDocumentoDaInscricaoCommand command, IReadOnlyList<FieldError> ausencias, CancellationToken cancellationToken)
    {
        PedidoParcial pedido = new(command.ExigenciaId, command.OcorrenciaId, command.ApresentacaoId, command.TipoDeMidia, command.TamanhoBytes);
        Result<ExigenciaDaInscricao.Localizada>? busca = await BuscarExigenciaInformadaAsync(inscricao, command, cancellationToken).ConfigureAwait(false);
        return [.. ausencias, .. await RecusasDoPedidoAsync(inscricao, pedido, busca, cancellationToken).ConfigureAwait(false)];
    }

    // Todas as recusas que independem umas das outras, na ordem do pedido: exigência, ocorrência, apresentação, formato e tamanho.
    // A busca é nula quando não há como conferir a exigência (não informada ou versão ilegível).
    private async Task<IReadOnlyList<FieldError>> RecusasDoPedidoAsync(
        Inscricao inscricao, PedidoParcial pedido, Result<ExigenciaDaInscricao.Localizada>? busca, CancellationToken cancellationToken)
    {
        if (busca is not { IsSuccess: true })
        {
            return [.. busca is null ? [] : new[] { new FieldError("exigenciaId", busca.Error!) },
                .. ArquivoDaApresentacao.RecusasDoTipoDeMidiaNuncaAceito(pedido.TipoDeMidia),
                .. ArquivoDaApresentacao.RecusasDoTamanhoSemExigencia(pedido.TamanhoBytes)];
        }

        ExigenciaDaInscricao.Localizada localizada = busca.Value!;
        IReadOnlyList<FieldError> doPrazo = await RecusasDoPrazoAsync(inscricao, localizada, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> daOcorrencia = DaOcorrencia(inscricao, localizada, pedido.OcorrenciaId);
        IReadOnlyList<FieldError> daApresentacao = await RecusasDaApresentacaoAsync(inscricao, localizada, pedido, cancellationToken).ConfigureAwait(false);
        return [.. doPrazo, .. daOcorrencia, .. daApresentacao,
            .. ArquivoDaApresentacao.RecusasDoArquivo(localizada.Exigencia, pedido.TipoDeMidia, pedido.TamanhoBytes)];
    }

    private async Task<IReadOnlyList<FieldError>> RecusasDoPrazoAsync(
        Inscricao inscricao, ExigenciaDaInscricao.Localizada localizada, CancellationToken cancellationToken)
    {
        DomainError? recusa = await prazo.ConferirAsync(inscricao.ProcessoSeletivoId, localizada.Exigencia.FormularioCodigo,
            timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return recusa is null ? [] : [new FieldError("exigenciaId", recusa)];
    }

    private async Task<IReadOnlyList<FieldError>> RecusasDaApresentacaoAsync(
        Inscricao inscricao, ExigenciaDaInscricao.Localizada localizada, PedidoParcial pedido, CancellationToken cancellationToken)
    {
        if (pedido is not { ExigenciaId: { } exigenciaId, ApresentacaoId: { } apresentacaoId })
        {
            return [];
        }

        Result<ApresentacaoDeDocumento> conferida = await ConferirApresentacaoAsync(inscricao, exigenciaId, localizada.GrupoRepetido, pedido.OcorrenciaId, apresentacaoId, cancellationToken).ConfigureAwait(false);
        return conferida.IsFailure ? [new FieldError("apresentacaoId", conferida.Error!)] : [];
    }

    private static IReadOnlyList<FieldError> DaOcorrencia(Inscricao inscricao, ExigenciaDaInscricao.Localizada localizada, string? ocorrenciaId) =>
        OcorrenciaInvalida(inscricao, localizada.GrupoRepetido, ocorrenciaId) is { } recusa ? [new FieldError("ocorrenciaId", recusa)] : [];

    // Nulo quando não há como conferir: exigência não informada ou versão da inscrição ilegível.
    private async Task<Result<ExigenciaDaInscricao.Localizada>?> BuscarExigenciaInformadaAsync(
        Inscricao inscricao, IniciarEnvioDeDocumentoDaInscricaoCommand command, CancellationToken cancellationToken)
    {
        if (command.ExigenciaId is not { } exigenciaId)
        {
            return null;
        }

        Result<VersaoConfiguracao> vigente = await versao.ResolverAsync(inscricao, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return null;
        }

        Result<ContextoDaVersaoFixada> contexto = await ContextoAsync(inscricao, vigente.Value!.Id, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return contexto.IsFailure ? null : LocalizarNaVersao(exigenciaId, contexto.Value!);
    }

    private Task<Result<ContextoDaVersaoFixada>> ContextoAsync(
        Inscricao inscricao, Guid versaoFormularioId, Guid processoSeletivoId, CancellationToken cancellationToken) =>
        contextos.ResolverAsync(versaoFormularioId, processoSeletivoId,
            inscricao.Formulario.Preenchimento.Opcoes.Primeira, inscricao.Formulario.Preenchimento.Opcoes.Segunda, cancellationToken);

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarDoPedidoAsync(
        Inscricao inscricao, PedidoDeEnvioCompleto pedido, CancellationToken cancellationToken)
    {
        Result adotada = await versao.AdotarAsync(inscricao, cancellationToken).ConfigureAwait(false);
        if (adotada.IsFailure)
        {
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(adotada.Error!);
        }
        return await ResolverExigenciaAsync(inscricao, pedido, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> ResolverExigenciaAsync(
        Inscricao inscricao, PedidoDeEnvioCompleto pedido, CancellationToken cancellationToken)
    {
        Result<ContextoDaVersaoFixada> contexto = await ContextoAsync(
            inscricao, inscricao.Formulario.VersaoFormularioId, pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (contexto.IsFailure)
        {
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(contexto.Error!);
        }
        return await ConferirPedidoAsync(inscricao, pedido, contexto.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> ConferirPedidoAsync(
        Inscricao inscricao, PedidoDeEnvioCompleto pedido, ContextoDaVersaoFixada contexto, CancellationToken cancellationToken)
    {
        Result<ExigenciaDaInscricao.Localizada> encontrada = LocalizarNaVersao(pedido.ExigenciaId, contexto);
        IReadOnlyList<FieldError> recusas = await RecusasDoPedidoAsync(
            inscricao, PedidoParcial.De(pedido), encontrada, cancellationToken).ConfigureAwait(false);

        if (recusas.Count > 0)
        {
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(recusas);
        }

        return await RegistrarEIniciarArquivoAsync(inscricao, pedido, encontrada.Value!, contexto.Configuracao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> RegistrarEIniciarArquivoAsync(
        Inscricao inscricao, PedidoDeEnvioCompleto pedido, ExigenciaDaInscricao.Localizada localizada,
        ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        inscricao.RegistrarInicioDoEnvioDeDocumento();
        await inscricaoRepository.AtualizarAsync(inscricao, cancellationToken).ConfigureAwait(false);
        return await IniciarArquivoAsync(inscricao, pedido, localizada, configuracao, cancellationToken).ConfigureAwait(false);
    }

    private static Result<ExigenciaDaInscricao.Localizada> LocalizarNaVersao(Guid exigenciaId, ContextoDaVersaoFixada contexto)
    {
        ExigenciaDaInscricao.Localizada? localizada = ExigenciaDaInscricao.Localizar(contexto.Configuracao.RegrasDeComprovacao, exigenciaId);
        if (localizada is null)
        {
            return Result<ExigenciaDaInscricao.Localizada>.Failure(new DomainError(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada, "A exigência não existe na versão desta inscrição."));
        }
        return contexto.Configuracao.Fases.Any(f => f.ColetaInscricao && f.Id == localizada.Exigencia.ExigidoNaFaseId)
            ? Result<ExigenciaDaInscricao.Localizada>.Success(localizada)
            : Result<ExigenciaDaInscricao.Localizada>.Failure(new DomainError(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada, "A exigência não é da fase de inscrição desta versão."));
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarArquivoAsync(
        Inscricao inscricao, PedidoDeEnvioCompleto pedido, ExigenciaDaInscricao.Localizada localizada, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        (Result<ApresentacaoDeDocumento> apresentacao, bool nova) = await ResolverApresentacaoAsync(pedido, inscricao, localizada, configuracao, cancellationToken).ConfigureAwait(false);
        DocumentoExigido exigencia = localizada.Exigencia;
        if (apresentacao.IsFailure)
        {
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(apresentacao.Error!);
        }
        Result<ArquivoDaApresentacao> arquivo = ArquivoDaApresentacao.IniciarPendente(apresentacao.Value!.Id, inscricao.Id, exigencia,
            pedido.TipoDeMidia, pedido.TamanhoBytes, timeProvider, PrazosDoArquivoEnviado.Envio);
        return arquivo.IsFailure
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(arquivo.Errors)
            : await PrepararGravacaoAsync(arquivo.Value!, apresentacao.Value!, nova, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> PrepararGravacaoAsync(
        ArquivoDaApresentacao arquivo, ApresentacaoDeDocumento apresentacao, bool apresentacaoNova, CancellationToken cancellationToken)
    {
        string url = await storage.GerarUrlUploadAsync(arquivo.ObjectKey, arquivo.TipoDeMidia, PrazosDoArquivoEnviado.Envio, cancellationToken).ConfigureAwait(false);
        if (apresentacaoNova)
        {
            await documentoRepository.AdicionarApresentacaoAsync(apresentacao, cancellationToken).ConfigureAwait(false);
        }
        await documentoRepository.AdicionarArquivoAsync(arquivo, cancellationToken).ConfigureAwait(false);
        return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Success(new IniciarEnvioDeDocumentoDaInscricaoDto(
            arquivo.Id, apresentacao.Id, new Uri(url, UriKind.Absolute), arquivo.TipoDeMidia, arquivo.ExpiraEm));
    }

    /// <summary>
    /// A exigência que se repete pede a ocorrência de uma das que a inscrição tem no grupo; a que não
    /// se repete não admite ocorrência.
    /// </summary>
    private static DomainError? OcorrenciaInvalida(Inscricao inscricao, string? grupoRepetido, string? ocorrenciaId)
    {
        bool valida = grupoRepetido is null
            ? string.IsNullOrWhiteSpace(ocorrenciaId)
            : inscricao.Formulario.Preenchimento.Grupos.TryGetValue(grupoRepetido, out IReadOnlyList<OcorrenciaDeGrupoInscricao>? ocorrencias)
                && ocorrencias.Any(o => string.Equals(o.Id, ocorrenciaId, StringComparison.Ordinal));
        return valida
            ? null
            : new DomainError(
                DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida,
                grupoRepetido is null
                    ? "Esta exigência não se repete: não informe a ocorrência."
                    : "Esta exigência vale por ocorrência: informe uma ocorrência que a inscrição tenha.");
    }

    private async Task<(Result<ApresentacaoDeDocumento>, bool)> ResolverApresentacaoAsync(
        PedidoDeEnvioCompleto pedido, Inscricao inscricao, ExigenciaDaInscricao.Localizada localizada, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        string? membro = localizada.GrupoRepetido is null ? null : pedido.OcorrenciaId;
        if (pedido.ApresentacaoId is { } id)
        {
            return (await ConferirApresentacaoAsync(inscricao, pedido.ExigenciaId, localizada.GrupoRepetido, membro, id, cancellationToken).ConfigureAwait(false), false);
        }
        return await ResolverApresentacaoVigenteAsync(pedido, inscricao, localizada, configuracao, membro, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result<ApresentacaoDeDocumento>, bool)> ResolverApresentacaoVigenteAsync(
        PedidoDeEnvioCompleto pedido, Inscricao inscricao, ExigenciaDaInscricao.Localizada localizada,
        ConfiguracaoAvaliavel configuracao, string? membro, CancellationToken cancellationToken)
    {
        ApresentacaoDeDocumento? existente = await documentoRepository.ObterApresentacaoVigenteAsync(
            inscricao.Id, pedido.ExigenciaId, localizada.GrupoRepetido, membro, cancellationToken).ConfigureAwait(false);
        if (existente is not null)
        {
            return (Result<ApresentacaoDeDocumento>.Success(existente), false);
        }
        Guid preenchimento = await ObterOuCriarPreenchimentoAsync(inscricao, localizada.Exigencia, configuracao, cancellationToken).ConfigureAwait(false);
        return (ApresentacaoDeDocumento.Criar(inscricao.Id, preenchimento, localizada.Exigencia, localizada.GrupoRepetido, membro), true);
    }

    private async Task<Guid> ObterOuCriarPreenchimentoAsync(
        Inscricao inscricao, DocumentoExigido exigencia, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        string codigo = exigencia.FormularioCodigo.Valor;
        Guid? existente = await documentoRepository.ObterPreenchimentoAsync(inscricao.Id, codigo, cancellationToken).ConfigureAwait(false);
        if (existente is { } id)
        {
            return id;
        }
        string fase = configuracao.Fases.Single(f => f.Id == exigencia.ExigidoNaFaseId).Chave.Valor;
        return await documentoRepository.CriarPreenchimentoAsync(
            inscricao.Id, codigo, fase, inscricao.Formulario.VersaoFormularioId, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ApresentacaoDeDocumento>> ConferirApresentacaoAsync(
        Inscricao inscricao, Guid exigenciaId, string? grupoCodigo, string? membroId, Guid id, CancellationToken cancellationToken)
    {
        ApresentacaoDeDocumento? existente = await documentoRepository.ObterApresentacaoAsync(id, cancellationToken).ConfigureAwait(false);
        return existente is not null && existente.InscricaoId == inscricao.Id && existente.ExigenciaId == exigenciaId
            && string.Equals(existente.GrupoCodigo, grupoCodigo, StringComparison.Ordinal)
            && string.Equals(existente.MembroId, string.IsNullOrWhiteSpace(membroId) ? null : membroId, StringComparison.Ordinal)
                ? Result<ApresentacaoDeDocumento>.Success(existente)
                : Result<ApresentacaoDeDocumento>.Failure(new DomainError(
                    DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada, "Apresentação não encontrada para esta exigência."));
    }

    // O que o pedido traz de cada campo, completo ou não: a conferência das recusas independentes é a mesma nos dois casos.
    private sealed record PedidoParcial(Guid? ExigenciaId, string? OcorrenciaId, Guid? ApresentacaoId, string? TipoDeMidia, long? TamanhoBytes)
    {
        internal static PedidoParcial De(PedidoDeEnvioCompleto pedido) =>
            new(pedido.ExigenciaId, pedido.OcorrenciaId, pedido.ApresentacaoId, pedido.TipoDeMidia, pedido.TamanhoBytes);
    }
}
