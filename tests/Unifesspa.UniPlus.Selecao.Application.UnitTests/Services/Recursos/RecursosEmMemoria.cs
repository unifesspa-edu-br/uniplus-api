namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Guarda os recursos do teste, como o banco guardaria.</summary>
internal sealed class RecursosEmMemoria : IRecursosApresentados
{
    private readonly List<RecursoApresentado> _recursos = [];

    internal List<DocumentoReenviadoNoRecurso> Reenviados { get; } = [];

    internal IEnumerable<VersaoDoRecurso> Versoes => _recursos.Select(static recurso => recurso.VersaoAtual);

    public void AdicionarReenviados(IReadOnlyList<DocumentoReenviadoNoRecurso> documentos) => Reenviados.AddRange(documentos);

    public Task AdicionarAsync(RecursoApresentado recurso, CancellationToken cancellationToken = default)
    {
        _recursos.Add(recurso);
        return Task.CompletedTask;
    }

    public Task AcrescentarVersaoAsync(RecursoApresentado recurso, VersaoDoRecurso versao, CancellationToken cancellationToken = default) =>
        _recursos.Contains(recurso) ? Task.CompletedTask : throw new InvalidOperationException("O recurso não foi lido daqui.");

    public Task<RecursoApresentado?> ObterAsync(Guid inscricaoId, Guid prazoDeRecursoId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_recursos.SingleOrDefault(r => r.InscricaoId == inscricaoId && r.PrazoDeRecursoId == prazoDeRecursoId));

    public Task<IReadOnlyList<RecursoApresentado>> ListarDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RecursoApresentado>>([.. _recursos.Where(r => r.InscricaoId == inscricaoId)]);

    public Task<IReadOnlyList<RecursoApresentado>> ListarDasDecisoesAsync(
        Guid inscricaoId, IReadOnlyCollection<Guid> decisaoRecorridaIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RecursoApresentado>>(
            [.. _recursos.Where(r => r.InscricaoId == inscricaoId && r.Decisoes.Any(d => decisaoRecorridaIds.Contains(d.Id)))]);
}
