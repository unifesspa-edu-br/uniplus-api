namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Guarda os documentos do recurso e os arquivos deles, como o banco guardaria.</summary>
internal sealed class DocumentosDoRecursoEmMemoria : IDocumentosDoRecurso
{
    private readonly List<ApresentacaoDeDocumento> _documentos = [];
    private readonly List<ArquivoDaApresentacao> _arquivos = [];
    private Guid _prazo;

    public DocumentosDoRecursoEmMemoria()
    {
        Repositorio.AdicionarApresentacaoAsync(Arg.Do<ApresentacaoDeDocumento>(_documentos.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Repositorio.AdicionarArquivoAsync(Arg.Do<ArquivoDaApresentacao>(_arquivos.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Repositorio.RemoverArquivoAsync(Arg.Do<ArquivoDaApresentacao>(arquivo => _arquivos.Remove(arquivo)), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Repositorio.TentarReivindicarConfirmacaoAsync(default, default!, default, default, default).ReturnsForAnyArgs(true);
    }

    /// <summary>O repositório dos documentos, que o envio no recurso e o da inscrição usam para gravar.</summary>
    internal IDocumentoDaInscricaoRepository Repositorio { get; } = Substitute.For<IDocumentoDaInscricaoRepository>();

    internal PreenchimentoDoRecurso? Preenchimento { get; private set; }

    internal IReadOnlyList<ApresentacaoDeDocumento> Documentos => _documentos;

    internal IReadOnlyList<ArquivoDaApresentacao> Arquivos => _arquivos;

    public Task<PreenchimentoDoRecurso?> ObterPreenchimentoAsync(Guid inscricaoId, Guid prazoDeRecursoId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Preenchimento?.InscricaoId == inscricaoId && _prazo == prazoDeRecursoId ? Preenchimento : null);

    public Task<PreenchimentoDoRecurso> CriarPreenchimentoAsync(NovoPreenchimentoDoRecurso novo, CancellationToken cancellationToken = default)
    {
        _prazo = novo.Prazo.Id;
        Preenchimento = new(Guid.CreateVersion7(), novo.InscricaoId, novo.RecursoId);

        return Task.FromResult(Preenchimento);
    }

    public Task<ArquivosDoRecurso> ListarArquivosAsync(PreenchimentoDoRecurso preenchimento, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ArquivosDoRecurso([.. _documentos], [.. _arquivos]));

    public void RemoverDocumentoSemArquivo(ApresentacaoDeDocumento documento) => _documentos.Remove(documento);

    internal HashSet<(string GrupoCodigo, string MembroId)> Pessoas { get; } = [];

    public Task<IReadOnlySet<(string GrupoCodigo, string MembroId)>> ListarPessoasAsync(Guid inscricaoId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<(string GrupoCodigo, string MembroId)>>(Pessoas);
}
