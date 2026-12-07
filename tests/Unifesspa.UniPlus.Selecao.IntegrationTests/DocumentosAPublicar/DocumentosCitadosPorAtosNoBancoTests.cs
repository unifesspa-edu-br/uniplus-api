namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class DocumentosCitadosPorAtosNoBancoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarAnexosNaoPublicadosAsync_ExcluiDocumentosDeAtosDoProcessoEOrdenaOsRestantes()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Cenario cenario = await GravarAsync(contexto);
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        IReadOnlyList<DocumentoAPublicar> anexos = await new DocumentoAPublicarRepository(leitura).ListarAnexosNaoPublicadosAsync(cenario.ProcessoId);
        anexos.Select(static documento => documento.Id).Should().Equal(cenario.NaoCitado.Id, cenario.CitadoPorOutroProcesso.Id);
    }

    [Fact]
    public async Task ListarDocumentosJaUsadosAsync_RetornaSomenteDocumentosPedidosCitadosPorAtosDoProcesso()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Cenario cenario = await GravarAsync(contexto);
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        Guid[] pedidos = [cenario.Principal.Id, cenario.Anexo.Id, cenario.NaoCitado.Id, cenario.CitadoPorOutroProcesso.Id];
        IReadOnlySet<Guid> usados = await new AtoDoProcessoRepository(leitura).ListarDocumentosJaUsadosAsync(cenario.ProcessoId, pedidos);
        usados.Should().BeEquivalentTo([cenario.Principal.Id, cenario.Anexo.Id]);
    }

    private static async Task<Cenario> GravarAsync(UniPlusDbContext contexto)
    {
        ProcessoSeletivo processo = await ProcessoSeletivoDeTeste.GravarAsync(contexto, "Processo fictício A");
        ProcessoSeletivo outroProcesso = await ProcessoSeletivoDeTeste.GravarAsync(contexto, "Processo fictício B");
        Cenario cenario = CriarCenario(processo.Id);
        DocumentoAPublicar naoPedido = Criar(processo.Id);
        cenario.NaoCitado.DefinirApresentacaoNoEdital(0, "Primeiro");
        contexto.DocumentosAPublicar.AddRange(cenario.Principal, cenario.Anexo, cenario.NaoCitado, cenario.CitadoPorOutroProcesso, naoPedido);
        contexto.AtosDoProcesso.Add(AtoDoProcessoDeTeste.Criar(processo.Id, cenario.Principal.Id, cenario.Anexo.Id));
        contexto.AtosDoProcesso.Add(AtoDoProcessoDeTeste.Criar(processo.Id, naoPedido.Id, null));
        contexto.AtosDoProcesso.Add(AtoDoProcessoDeTeste.Criar(outroProcesso.Id, cenario.CitadoPorOutroProcesso.Id, null));
        await contexto.SaveChangesAsync();
        return cenario;
    }

    private static Cenario CriarCenario(Guid processoId) =>
        new(processoId, Criar(processoId), Criar(processoId), Criar(processoId), Criar(processoId));

    private static DocumentoAPublicar Criar(Guid processoId) =>
        EnviosPendentesDeTeste.Documento(processoId, finalidade: FinalidadeDoDocumento.AnexoDoEdital);

    private sealed record Cenario(
        Guid ProcessoId,
        DocumentoAPublicar Principal,
        DocumentoAPublicar Anexo,
        DocumentoAPublicar NaoCitado,
        DocumentoAPublicar CitadoPorOutroProcesso);
}
