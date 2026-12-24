namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DocumentosForaDeRecursoTests
{
    private static readonly Guid Inscricao = Guid.CreateVersion7();
    private static readonly DocumentoExigido Exigencia = DocumentoExigidoDeTeste.Novo().ComTipo("DOC", "Documento", "CAT").Criar().Value!;

    private readonly ApresentacaoDeDocumento _daInscricao = Documento();
    private readonly ApresentacaoDeDocumento _doRecurso = Documento();

    public DocumentosForaDeRecursoTests()
    {
        using MonolitoDbContext contexto = new(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql("Host=sem-conexao;Database=modelo").Options);
        contexto.Entry(_doRecurso).Property(static d => d.RecursoId).CurrentValue = Guid.CreateVersion7();
    }

    [Fact(DisplayName = "O arquivo ligado a um documento de recurso não está entre os arquivos da inscrição")]
    public void Arquivos_LigadoADocumentoDeRecurso_FicaFora()
    {
        ArquivoDaApresentacao daInscricao = Arquivo(_daInscricao);

        ArquivoDaApresentacao[] arquivos = [.. new[] { daInscricao, Arquivo(_doRecurso) }.AsQueryable()
            .ForaDeRecurso(new[] { _daInscricao, _doRecurso }.AsQueryable())];

        arquivos.Should().Equal(daInscricao);
    }

    [Fact(DisplayName = "O arquivo retirado de um documento de recurso guarda o recurso e não está entre os arquivos da inscrição")]
    public void Arquivos_RetiradoDeDocumentoDeRecurso_FicaFora()
    {
        ArquivoDaApresentacao retirado = Arquivo(_doRecurso);
        retirado.Retirar(_doRecurso);

        new[] { retirado }.AsQueryable().ForaDeRecurso(Array.Empty<ApresentacaoDeDocumento>().AsQueryable()).Should().BeEmpty();
    }

    private static ApresentacaoDeDocumento Documento() =>
        ApresentacaoDeDocumento.Criar(Inscricao, Guid.CreateVersion7(), Exigencia, null, null).Value!;

    private static ArquivoDaApresentacao Arquivo(ApresentacaoDeDocumento documento) =>
        ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), Inscricao, Exigencia,
            "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
}
