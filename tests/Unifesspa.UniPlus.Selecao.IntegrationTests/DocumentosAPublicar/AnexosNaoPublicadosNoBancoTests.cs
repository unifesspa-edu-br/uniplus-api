namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class AnexosNaoPublicadosNoBancoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarAnexosNaoPublicadosAsync_ExcluiDocumentosDeAtosEOrdenaOsRestantes()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessoSeletivo processo = await ProcessoSeletivoDeTeste.GravarAsync(contexto, "Processo fictício");
        (DocumentoAPublicar primeiro, DocumentoAPublicar semOrdem) = await GravarAsync(contexto, processo.Id);
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        IReadOnlyList<DocumentoAPublicar> anexos = await new DocumentoAPublicarRepository(leitura).ListarAnexosNaoPublicadosAsync(processo.Id);
        anexos.Select(static documento => documento.Id).Should().Equal(primeiro.Id, semOrdem.Id);
    }

    private static async Task<(DocumentoAPublicar, DocumentoAPublicar)> GravarAsync(UniPlusDbContext contexto, Guid processoId)
    {
        DocumentoAPublicar primeiro = Criar(processoId);
        DocumentoAPublicar semOrdem = Criar(processoId);
        DocumentoAPublicar principal = Criar(processoId);
        DocumentoAPublicar publicado = Criar(processoId);
        primeiro.DefinirApresentacaoNoEdital(0, "Primeiro");
        contexto.DocumentosAPublicar.AddRange(primeiro, semOrdem, principal, publicado);
        contexto.AtosDoProcesso.Add(AtoDoProcessoDeTeste.Criar(processoId, principal.Id, publicado.Id));
        await contexto.SaveChangesAsync();
        return (primeiro, semOrdem);
    }

    private static DocumentoAPublicar Criar(Guid processoId) =>
        EnviosPendentesDeTeste.Documento(processoId, finalidade: FinalidadeDoDocumento.AnexoDoEdital);

}
