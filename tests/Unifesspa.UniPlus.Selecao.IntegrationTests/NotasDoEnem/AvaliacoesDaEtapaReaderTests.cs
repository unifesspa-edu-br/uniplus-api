namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class AvaliacoesDaEtapaReaderTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task ListarVigentes_DuasEdicoes_RetornaAmbasComAreasOrdenadas()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid oferta = Guid.CreateVersion7();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, "2024") { OfertaCursoId = oferta });
        await AdicionarEdicaoAsync(inscricao, "2026");
        await SalvarAsync(fixture, Lote(escopo, inscricao, oferta, "2026", 700m), Lote(escopo, inscricao, oferta, "2024", 600m));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<AvaliacaoVigente> avaliacoes = await new AvaliacoesDaEtapaReader(contexto).ListarVigentesAsync(escopo.EtapaId, [inscricao]);
        avaliacoes.Select(a => a.Edicao.Ano).Should().Equal(2024, 2026);
        avaliacoes.Select(a => a.Media!.Valor).Should().Equal(600m, 700m);
        foreach (AvaliacaoVigente avaliacao in avaliacoes)
            avaliacao.Areas.Select(a => a.AreaCodigo).Should().Equal(AreaDoEnem.Todas);
    }

    [Fact]
    public async Task ListarVigentes_EmConflito_RetornaSemMediaESemAreas()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid oferta = Guid.CreateVersion7();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao) { OfertaCursoId = oferta });
        ResultadoDoCruzamento cruzamento = new([], [], [new ConflitoDeLinhas(inscricao, LotesDoEnemDeTeste.LinhasEmConflito(1, 2))]);
        LoteDeNotasDoEnem lote = NovoLote(escopo, cruzamento, Hash, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            avaliacoes: [new AvaliacaoApurada(inscricao, oferta, "TECNOLOGICA", SituacaoDaAvaliacao.EmConflito, null)]);
        await SalvarAsync(fixture, lote);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<AvaliacaoVigente> avaliacoes = await new AvaliacoesDaEtapaReader(contexto).ListarVigentesAsync(escopo.EtapaId, [inscricao]);
        AvaliacaoVigente avaliacao = avaliacoes.Should().ContainSingle().Which;
        avaliacao.Media.Should().BeNull();
        avaliacao.Areas.Should().BeEmpty();
    }

    private async Task AdicionarEdicaoAsync(Guid inscricao, string codigo)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        RespostaDaInscricaoRecord original = await contexto.RespostasDaInscricao.SingleAsync(r => r.InscricaoId == inscricao && r.DadoCodigo == EdicoesDoEnem.Dado);
        contexto.RespostasDaInscricao.Add(new RespostaDaInscricaoRecord
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricao,
            PreenchimentoId = original.PreenchimentoId,
            DadoCodigo = original.DadoCodigo,
            Posicao = 1,
            Origem = original.Origem,
            Tipo = original.Tipo,
            ValorCodigo = codigo,
        });
        await contexto.SaveChangesAsync();
    }

    private static LoteDeNotasDoEnem Lote(Escopo escopo, Guid inscricao, Guid oferta, string edicao, decimal nota) =>
        NovoLote(escopo, new([new InscritoComNota(inscricao, "240000000001", [.. Areas(nota).Reverse()])], [], []), new string(edicao[^1], 64), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            avaliacoes: [new AvaliacaoApurada(inscricao, oferta, "TECNOLOGICA", SituacaoDaAvaliacao.Apurada, new MediaPonderada(nota, 1m))], edicao: edicao);
}
