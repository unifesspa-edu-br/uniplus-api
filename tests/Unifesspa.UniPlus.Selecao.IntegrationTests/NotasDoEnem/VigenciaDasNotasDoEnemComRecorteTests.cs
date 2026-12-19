namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class VigenciaDasNotasDoEnemComRecorteTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task InscricoesVigentes_ComESemRecorte_ConsideraSomenteImportacoesSelecionadas()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        DateTimeOffset instante = ApoioDaEvidenciaDoInepDeTeste.Encerramento;
        LoteDeNotasDoEnem anterior = NovoLote(escopo, ComNota((inscricao, "240000000001", 600m)), Hash, instante);
        LoteDeNotasDoEnem posterior = NovoLote(
            escopo, new([], [], [new ConflitoDeLinhas(inscricao, LotesDoEnemDeTeste.LinhasEmConflito(1, 2))]), new string('b', 64), instante.AddDays(1));
        await SalvarAsync(fixture, anterior, posterior);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        PresencaNoLote semRecorte = await VigenciaDasNotasDoEnem.InscricoesVigentes(contexto).SingleAsync(p => p.InscricaoId == inscricao);
        PresencaNoLote comRecorte = await VigenciaDasNotasDoEnem.InscricoesVigentes(contexto, contexto.LotesDeNotasDoEnem.Where(l => l.Id == anterior.Id)).SingleAsync(p => p.InscricaoId == inscricao);
        semRecorte.LoteId.Should().Be(posterior.Id);
        semRecorte.Conflito.Should().BeTrue();
        comRecorte.LoteId.Should().Be(anterior.Id);
        comRecorte.Conflito.Should().BeFalse();
    }

    [Fact]
    public async Task InscricoesVigentes_RecorteSemPresenca_NaoIncluiPresencaDeOutraImportacao()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        DateTimeOffset instante = ApoioDaEvidenciaDoInepDeTeste.Encerramento;
        LoteDeNotasDoEnem anterior = NovoLote(escopo, ComNota((inscricao, "240000000001", 600m)), Hash, instante);
        LoteDeNotasDoEnem posterior = NovoLote(escopo, new([], [new LinhaSemInscritoNoCruzamento(1, "***.***.***-**", "Pessoa fictícia", null)], []), new string('b', 64), instante.AddDays(1));
        await SalvarAsync(fixture, anterior, posterior);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<PresencaNoLote> presentes = await VigenciaDasNotasDoEnem.InscricoesVigentes(contexto, contexto.LotesDeNotasDoEnem.Where(l => l.Id == posterior.Id)).ToListAsync();
        presentes.Should().BeEmpty();
        (await VigenciaDasNotasDoEnem.InscricoesVigentes(contexto).SingleAsync(p => p.InscricaoId == inscricao)).LoteId.Should().Be(anterior.Id);
    }
}
