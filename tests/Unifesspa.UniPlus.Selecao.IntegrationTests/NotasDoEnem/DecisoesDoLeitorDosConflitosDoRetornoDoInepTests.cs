namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class DecisoesDoLeitorDosConflitosDoRetornoDoInepTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private static readonly byte[] JustificativaCifrada = [1, 2, 3];
    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ListarAsync_DecisoesPorCurso_OrdenaPorInscricaoERetornaSomenteDecisaoVigente()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = NovoCurso();
        Guid decidido = await InscreverNoCursoAsync(escopo, curso, 0, "UNI-001");
        Guid pendente = await InscreverNoCursoAsync(escopo, curso, 1, "UNI-002");
        LoteDeNotasDoEnem lote = NovoLote(escopo, new([], [], [new(decidido, LinhasEmConflito(2, 3)),
            new(pendente, LinhasEmConflito(4, 5))]), Hash, Instante);
        await SalvarAsync(fixture, lote);
        (Guid Anterior, Guid Atual) decisoes = await RegistrarDecisoesAsync(escopo, lote, decidido, pendente, curso);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ConflitoDoRetornoDoInep> resultado = await new LeitorDosConflitosDoRetornoDoInep(contexto)
            .ListarAsync(escopo.ProcessoId, escopo.EtapaId, Edicao);
        resultado.Select(c => c.Inscricao.Id).Should().Equal(decidido, pendente);
        ConferirDecisoes(resultado, decisoes.Anterior, decisoes.Atual);
    }

    private static Guid NovoCurso() => Guid.CreateVersion7();

    private static void ConferirDecisoes(IReadOnlyList<ConflitoDoRetornoDoInep> resultado, Guid anterior, Guid atual)
    {
        resultado[1].Decisoes.Should().BeEmpty();
        resultado[0].Decisoes.Should().ContainSingle().Which.Id.Should().Be(atual);
        resultado[0].Decisoes.Single().Justificativa.ParaBytes().Should().Equal(JustificativaCifrada);
        JsonSerializer.Serialize(resultado).Should().NotContain(anterior.ToString())
            .And.NotContain(string.Join(",", JustificativaCifrada))
            .And.NotContain(Convert.ToBase64String(JustificativaCifrada));
    }

    private Task<Guid> InscreverNoCursoAsync(Escopo escopo, Guid curso, int pessoa, string numero) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture, new(escopo.ProcessoId, PersonasDeTeste.Candidatas[pessoa],
            SituacaoInscricao.Enviada, Edicao)
        { OfertaCursoId = curso, NumeroDeInscricao = numero });

    private async Task<(Guid Anterior, Guid Atual)> RegistrarDecisoesAsync(Escopo escopo, LoteDeNotasDoEnem lote,
        Guid decidido, Guid pendente, Guid curso)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid ocorrencia = lote.Ocorrencias.Single(o => o.InscricaoId == decidido).Id;
        Guid outraOcorrencia = lote.Ocorrencias.Single(o => o.InscricaoId == pendente).Id;
        LinhaDoConflitoDoRetorno[] linhas = await contexto.Set<LinhaDoConflitoDoRetorno>()
            .Where(l => l.OcorrenciaId == ocorrencia || l.OcorrenciaId == outraOcorrencia).ToArrayAsync();
        AvaliacaoDoConflito primeira = Avaliar(linhas.First(l => l.OcorrenciaId == ocorrencia), decidido, curso);
        AvaliacaoDoConflito outra = Avaliar(linhas.Last(l => l.OcorrenciaId == ocorrencia), decidido, curso);
        AvaliacaoDoConflito outroCurso = Avaliar(linhas.First(l => l.OcorrenciaId == outraOcorrencia), pendente, Guid.CreateVersion7());
        contexto.AddRange(primeira, outra, outroCurso);
        await contexto.SaveChangesAsync();
        return await SalvarDecisoesAsync(contexto, escopo, primeira, outra, outroCurso);
    }

    private static async Task<(Guid Anterior, Guid Atual)> SalvarDecisoesAsync(UniPlusDbContext contexto, Escopo escopo,
        AvaliacaoDoConflito primeira, AvaliacaoDoConflito outra, AvaliacaoDoConflito outroCurso)
    {
        DecisaoDoConflitoDoInep anterior = Decidir(primeira, escopo, anterior: null);
        contexto.Add(anterior);
        await contexto.SaveChangesAsync();
        DecisaoDoConflitoDoInep atual = Decidir(outra, escopo, anterior.Id);
        contexto.AddRange(atual, Decidir(outroCurso, escopo, anterior: null));
        await contexto.SaveChangesAsync();
        return (anterior.Id, atual.Id);
    }

    private static AvaliacaoDoConflito Avaliar(LinhaDoConflitoDoRetorno linha, Guid inscricao, Guid curso) =>
        AvaliacaoDoConflito.Criar(linha.Id, linha.OcorrenciaId, new(inscricao, linha.NumeroDaLinha, curso, "GERAL", new(600m, 1m)));

    private static DecisaoDoConflitoDoInep Decidir(AvaliacaoDoConflito avaliacao, Escopo escopo, Guid? anterior) =>
        DecisaoDoConflitoDoInep.Registrar(avaliacao, escopo.VersaoId, Guid.CreateVersion7(),
            TextoSensivelCifrado.Reidratar(JustificativaCifrada), new("conta-ficticia", registradoPorNome: null, Instante), anterior).Value!;
}
