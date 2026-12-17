namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

/// <summary>Verifica a persistência dos envios e das inscrições em suas partes.</summary>
[Trait("Category", "Integration")]
public sealed class GeracoesDeEnvioAoInepPersistenceTests : IClassFixture<InscricaoDbFixture>
{
    private readonly InscricaoDbFixture _fixture;

    public GeracoesDeEnvioAoInepPersistenceTests(InscricaoDbFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ListarAsync_MesmoInstanteEIdentificadorMaiorGravadoPrimeiro_OrdenaPeloRegistro()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        GeracaoDeEnvioAoInep[] geracoes = [CriarGeracao(escopo, 0), CriarGeracao(escopo, 0)];
        GeracaoDeEnvioAoInep[] ordem = [.. geracoes.OrderByDescending(g => g.Id)];
        await SalvarAsync(ordem[0]);
        await SalvarAsync(ordem[1]);
        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        IReadOnlyList<GeracaoDeEnvioAoInep> resultado = await new GeracaoDeEnvioAoInepRepository(leitura)
            .ListarAsync(escopo.ProcessoId, escopo.EtapaId, Edicao);
        resultado.Select(g => g.Id).Should().Equal(ordem[1].Id, ordem[0].Id);
        resultado.Select(g => g.GeradoEm).Distinct().Should().ContainSingle();
    }

    [Fact]
    public async Task InscricoesNasPartes_MilEUmaInscricoes_PersisteDuasPartesComReferenciasValidas()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid[] inscricoes = await CriarInscricoesAsync(escopo);
        GeracaoDeEnvioAoInep geracao = CriarGeracao(escopo, inscricoes.Length);
        geracao.DividirEmPartes(inscricoes);
        await SalvarAsync(geracao);
        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        GeracaoDeEnvioAoInep gravada = await leitura.GeracoesDeEnvioAoInep.Include(g => g.InscricoesNasPartes)
            .SingleAsync(g => g.Id == geracao.Id);
        gravada.InscricoesNasPartes.Select(i => i.InscricaoId).Should().Equal(inscricoes);
        gravada.InscricoesNasPartes.Should().OnlyContain(i => i.GeracaoDeEnvioId == geracao.Id);
        gravada.InscricoesNasPartes.Count(i => i.NumeroDaParte == 1).Should().Be(1000);
        gravada.InscricoesNasPartes.Count(i => i.NumeroDaParte == 2).Should().Be(1);
        (await leitura.Inscricoes.CountAsync(i => inscricoes.Contains(i.Id))).Should().Be(1001);
    }

    [Fact]
    public async Task ListarAsync_EnvioDividido_DevolvePartesCarregadas()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid[] inscricoes = await CriarInscricoesAsync(escopo);
        GeracaoDeEnvioAoInep geracao = CriarGeracao(escopo, inscricoes.Length);
        geracao.DividirEmPartes(inscricoes);
        await SalvarAsync(geracao);
        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        IReadOnlyList<GeracaoDeEnvioAoInep> resultado = await new GeracaoDeEnvioAoInepRepository(leitura)
            .ListarAsync(escopo.ProcessoId, escopo.EtapaId, Edicao);
        GeracaoDeEnvioAoInep gravada = resultado.Should().ContainSingle().Subject;
        gravada.TotalDePartes.Should().Be(2);
        gravada.Partes.Should().Equal(new ParteDoEnvio(1, 1000), new ParteDoEnvio(2, 1));
    }

    [Fact]
    public async Task InscricoesNasPartes_EnvioNaoDividido_PersisteColecaoVazia()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        GeracaoDeEnvioAoInep geracao = CriarGeracao(escopo, 0);
        await SalvarAsync(geracao);
        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        GeracaoDeEnvioAoInep gravada = await leitura.GeracoesDeEnvioAoInep.Include(g => g.InscricoesNasPartes)
            .SingleAsync(g => g.Id == geracao.Id);
        gravada.InscricoesNasPartes.Should().BeEmpty();
    }

    [Fact]
    public async Task ObterIdDoEnvioAtualAsync_MesmoInstante_DevolveUltimoRegistrado()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        GeracaoDeEnvioAoInep primeira = CriarGeracao(escopo, 0);
        GeracaoDeEnvioAoInep segunda = CriarGeracao(escopo, 0);
        await SalvarAsync(primeira);
        await SalvarAsync(segunda);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        (await new GeracaoDeEnvioAoInepRepository(contexto).ObterIdDoEnvioAtualAsync(escopo.ProcessoId, escopo.EtapaId, Edicao))
            .Should().Be(segunda.Id);
    }

    [Fact]
    public async Task ObterIdDoEnvioAtualAsync_SemEnvioNoEscopo_DevolveNulo()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        await SalvarAsync(CriarGeracao(escopo, 0));
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        (await new GeracaoDeEnvioAoInepRepository(contexto).ObterIdDoEnvioAtualAsync(escopo.ProcessoId, Guid.NewGuid(), Edicao))
            .Should().BeNull();
    }

    [Fact]
    public async Task ObterIdDoEnvioAtualAsync_DataInvertidaEOutroEscopo_DevolveUltimoDoEscopo()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Escopo outro = await NovoEscopoAsync(_fixture);
        GeracaoDeEnvioAoInep primeira = GeracaoDeEnvioAoInep.Registrar(
            new(escopo.ProcessoId, escopo.EtapaId, Edicao), "INEP_ENVIO", "v1", Hash,
            new("conta-ficticia", null, DateTimeOffset.UnixEpoch.AddDays(1)), 0);
        GeracaoDeEnvioAoInep segunda = CriarGeracao(escopo, 0);
        await SalvarAsync(primeira);
        await SalvarAsync(segunda);
        await SalvarAsync(CriarGeracao(outro, 0));
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        (await new GeracaoDeEnvioAoInepRepository(contexto).ObterIdDoEnvioAtualAsync(escopo.ProcessoId, escopo.EtapaId, Edicao))
            .Should().Be(segunda.Id);
    }

    private async Task<Guid[]> CriarInscricoesAsync(Escopo escopo)
    {
        Guid inscricao = await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[0]);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        InscricaoRecord modelo = await contexto.Inscricoes.SingleAsync(i => i.Id == inscricao);
        Guid[] identificadores = [.. Enumerable.Range(0, 1000).Select(_ => Guid.NewGuid())];
        contexto.Inscricoes.AddRange(identificadores.Select(id => CopiarInscricao(modelo, id)));
        await contexto.SaveChangesAsync();
        return [.. identificadores.Append(inscricao).Order()];
    }

    private static InscricaoRecord CopiarInscricao(InscricaoRecord modelo, Guid id) => new()
    {
        Id = id,
        ProcessoSeletivoId = modelo.ProcessoSeletivoId,
        CpfIndice = SHA256.HashData(id.ToByteArray()),
        ContaId = $"conta-{id:N}",
        EmissorToken = modelo.EmissorToken,
        Situacao = modelo.Situacao,
        VersaoFormularioId = modelo.VersaoFormularioId,
        NumeroInscricao = $"UNI-{id.ToString("N")[..16]}",
        Revisao = 1,
        CreatedAt = modelo.CreatedAt,
    };

    private static GeracaoDeEnvioAoInep CriarGeracao(Escopo escopo, int total) => GeracaoDeEnvioAoInep.Registrar(
        new(escopo.ProcessoId, escopo.EtapaId, Edicao), "INEP_ENVIO", "v1", Hash,
        new("conta-ficticia", null, DateTimeOffset.UnixEpoch), total);

    private async Task SalvarAsync(GeracaoDeEnvioAoInep geracao)
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        await new GeracaoDeEnvioAoInepRepository(contexto).AdicionarAsync(geracao);
        await contexto.SaveChangesAsync();
    }
}
