namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

public sealed class PermissaoParaAlterarArquivosResolver(
    IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs,
    PeriodoDaInscricaoResolver periodo, IResolvedorFusoInstitucional fusos)
{
    public async Task<PermissaoParaAlterarArquivos> ResolverAsync(
        Inscricao inscricao, CorrecoesDaInscricao correcoes, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        Result<EnvelopeReidratado> envelope = await VersaoAtualDoProcessoResolver.EnvelopeAtualAsync(inscricao.ProcessoSeletivoId, processos, codecs, cancellationToken).ConfigureAwait(false);
        if (envelope.IsFailure) return new(inscricao, correcoes, inscricao.ConferirNaoCancelada(), envelope.Error, envelope.Error, null);
        DomainError? recusaDoPeriodo = inscricao.EhRascunho ? periodo.Conferir(envelope.Value!, agora)?.Recusa : null;
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        IReadOnlyDictionary<string, DomainError?> recusas = PrazoDoFormularioResolver.PrazosDo(envelope.Value!)
            .ToDictionary(p => p.Key.Valor, p => fuso.IsFailure ? fuso.Error : PrazosDeEnvioDosFormularios.RecusaDoEnvio(p.Value, agora, fuso.Value!), StringComparer.Ordinal);
        return new(inscricao, correcoes, inscricao.ConferirNaoCancelada(), recusaDoPeriodo, null, recusas);
    }
}

public sealed class PermissaoParaAlterarArquivos : IPermissaoParaAlterarArquivos
{
    private readonly Inscricao _inscricao;
    private readonly CorrecoesDaInscricao _correcoes;
    private readonly DomainError? _cancelada;
    private readonly DomainError? _periodo;
    private readonly DomainError? _prazoIndisponivel;
    private readonly IReadOnlyDictionary<string, DomainError?>? _recusas;

    internal PermissaoParaAlterarArquivos(Inscricao inscricao, CorrecoesDaInscricao correcoes, DomainError? cancelada, DomainError? periodo, DomainError? prazoIndisponivel,
        IReadOnlyDictionary<string, DomainError?>? recusas)
    {
        _inscricao = inscricao;
        _correcoes = correcoes;
        _cancelada = cancelada;
        _periodo = periodo;
        _prazoIndisponivel = prazoIndisponivel;
        _recusas = recusas;
    }

    public bool RecebeArquivoNaFase(DocumentoExigido documento, string? grupoRepetido, FaseCronograma fase, ContextoDaVersaoFixada contexto)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(contexto);
        return documento.ExigidoNaFaseDeInscricao(fase) && contexto.GrupoEhDaInscricao(grupoRepetido);
    }

    public DomainError? RecusaDaAlteracao(string formulario) => _cancelada ?? _periodo ?? RecusaDoPrazo(formulario);

    // Na correção, a pessoa pode ser nova, ainda sem gravação. Se o grupo é da inscrição, quem chama confere na versão dela.
    public DomainError? RecusaDaOcorrencia(string formulario, string? grupoRepetido, string? ocorrenciaId) =>
        grupoRepetido is not null && _correcoes.RecebeCorrecao(formulario)
            && !string.IsNullOrWhiteSpace(ocorrenciaId)
                ? null : ExigenciaDaInscricao.RecusaDaOcorrencia(_inscricao.Formulario.Preenchimento.Grupos, grupoRepetido, ocorrenciaId);

    public DomainError? RecusaDoPrazo(string formulario) => _prazoIndisponivel ??
        (_recusas!.TryGetValue(formulario, out DomainError? recusa) ? recusa : PrazoDoFormularioResolver.FormularioSemPrazo);
}
