namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Readers;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ProcessosQueCitamOfertaDeCursoReaderTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarAsync_ComCitacoes_RetornaEmOrdemOrdinalAteOLimite()
    {
        Guid oferta = Guid.NewGuid();
        string prefixo = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(oferta, $"{prefixo}-z");
        await PersistirAsync(oferta, $"{prefixo}-a");
        await PersistirAsync(oferta, $"{prefixo}-b");
        await PersistirAsync(Guid.NewGuid(), $"{prefixo}-outra");
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessosQueCitamOfertaDeCurso resultado = await new ProcessosQueCitamOfertaDeCursoReader(contexto).ListarAsync(oferta, 2);
        resultado.Total.Should().Be(3);
        resultado.IdentificadoresLegiveis.Should().Equal($"{prefixo}-a", $"{prefixo}-b");
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_ComProcessoExcluido_IgnoraCitacao()
    {
        Guid oferta = Guid.NewGuid();
        string prefixo = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(oferta, $"{prefixo}-ativo");
        await PersistirAsync(oferta, $"{prefixo}-excluido", excluido: true);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessosQueCitamOfertaDeCurso resultado = await new ProcessosQueCitamOfertaDeCursoReader(contexto).ListarAsync(oferta, 5);
        resultado.Total.Should().Be(1);
        resultado.IdentificadoresLegiveis.Should().Equal($"{prefixo}-ativo");
        (await new ProcessosQueCitamOfertaDeCursoReader(contexto).ListarAsync(Guid.NewGuid(), 5)).Total.Should().Be(0);
    }

    private async Task PersistirAsync(Guid oferta, string identificador, bool excluido = false)
    {
        ProcessoSeletivo processo = NovoProcesso(identificador);
        processo.DefinirDistribuicaoVagas([ExemploDeProcessoSeletivoVagas.DistribuicaoLei12711(oferta)], DadosDeModalidadeDeTeste.DoCatalogo)
            .IsSuccess.Should().BeTrue();
        if (excluido)
        {
            processo.MarkAsDeleted("teste", DateTimeOffset.UtcNow);
        }

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.Add(processo);
        await contexto.SaveChangesAsync();
    }

    private static ProcessoSeletivo NovoProcesso(string identificador) => ProcessoSeletivo.Criar(
        "Processo de teste", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
}
