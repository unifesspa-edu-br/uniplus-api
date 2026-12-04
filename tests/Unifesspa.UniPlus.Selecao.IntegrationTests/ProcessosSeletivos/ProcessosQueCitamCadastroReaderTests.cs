namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Readers;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ProcessosQueCitamCadastroReaderTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarAsync_ComCitacoes_RetornaEmOrdemOrdinalAteOLimite()
    {
        Guid oferta = Guid.NewGuid();
        string prefixo = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(oferta, $"{prefixo}-z", publicado: true);
        await PersistirAsync(oferta, $"{prefixo}-a", publicado: true);
        await PersistirAsync(oferta, $"{prefixo}-b", publicado: true);
        await PersistirAsync(Guid.NewGuid(), $"{prefixo}-outra");
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessosQueCitamCadastro resultado = await new ProcessosQueCitamCadastroReader(contexto).ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, oferta, 2);
        resultado.Total.Should().Be(3);
        resultado.JaPublicadosListados.Should().Equal($"{prefixo}-a", $"{prefixo}-b");
        resultado.JaPublicadosListados.Should().OnlyHaveUniqueItems();
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_ComProcessoExcluido_IgnoraCitacao()
    {
        Guid oferta = Guid.NewGuid();
        string prefixo = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(oferta, $"{prefixo}-ativo", publicado: true);
        await PersistirAsync(oferta, $"{prefixo}-excluido", excluido: true);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessosQueCitamCadastro resultado = await new ProcessosQueCitamCadastroReader(contexto).ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, oferta, 5);
        resultado.Total.Should().Be(1);
        resultado.JaPublicadosListados.Should().Equal($"{prefixo}-ativo");
        (await new ProcessosQueCitamCadastroReader(contexto).ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, Guid.NewGuid(), 5)).Total.Should().Be(0);
    }

    [Fact]
    public async Task ListarAsync_ComRascunho_ContaSemIdentificar()
    {
        Guid oferta = Guid.NewGuid();
        string identificador = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(oferta, identificador);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessosQueCitamCadastro resultado = await new ProcessosQueCitamCadastroReader(contexto).ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, oferta, 5);
        resultado.NaoPublicados.Should().Be(1);
        resultado.JaPublicadosListados.Should().NotContain(identificador);
        resultado.TotalDeJaPublicados.Should().Be(0);
    }

    [Fact]
    public async Task ListarAsync_ComCancelados_IdentificaSomenteOQueTemVersao()
    {
        Guid oferta = Guid.NewGuid();
        string publicado = $"ps-{Guid.NewGuid():N}";
        string naoPublicado = $"ps-{Guid.NewGuid():N}";
        await CancelarAsync(await PersistirAsync(oferta, publicado), comVersao: true);
        await CancelarAsync(await PersistirAsync(oferta, naoPublicado), comVersao: false);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ProcessosQueCitamCadastro resultado = await new ProcessosQueCitamCadastroReader(contexto).ListarAsync(CadastroCitadoPorProcesso.OfertaDeCurso, oferta, 5);
        resultado.Total.Should().Be(2);
        resultado.TotalDeJaPublicados.Should().Be(1);
        resultado.NaoPublicados.Should().Be(1);
        resultado.JaPublicadosListados.Should().Equal(publicado).And.NotContain(naoPublicado);
    }

    private async Task CancelarAsync(Guid id, bool comVersao)
    {
        if (comVersao)
        {
            await using NpgsqlConnection conexao = new(fixture.ConnectionString);
            await conexao.OpenAsync();
            await using NpgsqlCommand comando = new(InsercaoDeVersaoConfiguracao.Criar(id, 1, Guid.NewGuid(), null), conexao);
            await comando.ExecuteNonQueryAsync();
        }

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await contexto.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.processos_seletivos SET situacao = 'CANCELADO' WHERE id = {id}");
    }

    private async Task<Guid> PersistirAsync(Guid oferta, string identificador, bool excluido = false, bool publicado = false)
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
        await PublicarAsync(contexto, processo.Id, publicado);
        return processo.Id;
    }

    internal static Task PublicarAsync(UniPlusDbContext contexto, Guid id, bool publicado) => publicado
        ? contexto.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.processos_seletivos SET situacao = 'PUBLICADO' WHERE id = {id}")
        : Task.CompletedTask;

    internal static ProcessoSeletivo NovoProcesso(string identificador, Guid? unidade = null) => ProcessoSeletivo.Criar(
        "Processo de teste", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, unidade ?? Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
}
