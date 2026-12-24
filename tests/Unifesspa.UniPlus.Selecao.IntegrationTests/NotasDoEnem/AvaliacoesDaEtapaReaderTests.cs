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
    public async Task ListarAsync_DuasEdicoes_RetornaAmbasComAreasOrdenadas()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid oferta = Guid.CreateVersion7();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, "2024") { OfertaCursoId = oferta });
        await AdicionarEdicaoAsync(inscricao, "2026");
        await SalvarAsync(fixture, Lote(escopo, inscricao, oferta, "2026", 700m), Lote(escopo, inscricao, oferta, "2024", 600m));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        AvaliacoesDaEtapaLidas lidas = await new AvaliacoesDaEtapaReader(contexto).ListarAsync(escopo.EtapaId, [inscricao]);
        lidas.Conflitos.Should().BeEmpty();
        lidas.Apuradas.Select(a => a.Edicao.Ano).Should().Equal(2024, 2026);
        lidas.Apuradas.Select(a => a.Media!.Valor).Should().Equal(600m, 700m);
        foreach (AvaliacaoVigente avaliacao in lidas.Apuradas)
            avaliacao.Areas.Select(a => a.AreaCodigo).Should().Equal(AreaDoEnem.Todas);
    }

    [Fact]
    public async Task ListarAsync_EmConflito_RetornaInscricaoEEdicao()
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
        AvaliacoesDaEtapaLidas lidas = await new AvaliacoesDaEtapaReader(contexto).ListarAsync(escopo.EtapaId, [inscricao]);
        lidas.Apuradas.Should().BeEmpty();
        ConflitoDaInscricao conflito = lidas.Conflitos.Should().ContainSingle().Which;
        conflito.InscricaoId.Should().Be(inscricao);
        conflito.Edicao.Codigo.Should().Be(Edicao);
    }

    [Fact]
    public async Task ListarAsync_CursoTrocado_RetornaConflitoDaInscricao()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso, Edicao);
        await SalvarAsync(fixture, ArquivoComConflito(escopo, inscricao, curso));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await contexto.Set<InscricaoRecord>().Where(i => i.Id == inscricao)
            .ExecuteUpdateAsync(i => i.SetProperty(r => r.OfertaCursoId, Guid.CreateVersion7()));
        AvaliacoesDaEtapaLidas lidas = await new AvaliacoesDaEtapaReader(contexto).ListarAsync(escopo.EtapaId, [inscricao]);
        lidas.Conflitos.Should().ContainSingle(c => c.InscricaoId == inscricao);
    }

    [Fact]
    public async Task ListarAsync_ConflitoDeArquivoAnterior_NaoRetornaConflito()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso, Edicao);
        await SalvarAsync(fixture, ArquivoComConflito(escopo, inscricao, curso));
        await SalvarAsync(fixture, Lote(escopo, inscricao, curso, Edicao, 600m));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        AvaliacoesDaEtapaLidas lidas = await new AvaliacoesDaEtapaReader(contexto).ListarAsync(escopo.EtapaId, [inscricao]);
        lidas.Conflitos.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_EdicaoNaoEscolhida_NaoRetornaConflito()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso, "2023");
        await SalvarAsync(fixture, ArquivoComConflito(escopo, inscricao, curso));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        AvaliacoesDaEtapaLidas lidas = await new AvaliacoesDaEtapaReader(contexto).ListarAsync(escopo.EtapaId, [inscricao]);
        lidas.Conflitos.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_InscricaoNaoSolicitada_NaoRetornaConflito()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso, Edicao);
        await SalvarAsync(fixture, ArquivoComConflito(escopo, inscricao, curso));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        AvaliacoesDaEtapaLidas lidas = await new AvaliacoesDaEtapaReader(contexto).ListarAsync(escopo.EtapaId, [Guid.CreateVersion7()]);
        lidas.Conflitos.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarAsync_DuasOcorrenciasDaMesmaInscricao_RetornaUmaChave()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso, Edicao);
        LoteDeNotasDoEnem arquivo = ArquivoComConflito(escopo, inscricao, curso);
        await SalvarAsync(fixture, arquivo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.Add(OcorrenciaDoLoteDeNotas.Conflito(arquivo.Id, new(inscricao, LinhasEmConflito(3, 4)), []));
        await contexto.SaveChangesAsync();
        AvaliacoesDaEtapaLidas lidas = await new AvaliacoesDaEtapaReader(contexto).ListarAsync(escopo.EtapaId, [inscricao]);
        lidas.Conflitos.Should().ContainSingle(c => c.InscricaoId == inscricao);
    }

    private Task<Guid> InscreverAsync(Escopo escopo, Guid curso, string edicao) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, edicao) { OfertaCursoId = curso });

    private static LoteDeNotasDoEnem ArquivoComConflito(Escopo escopo, Guid inscricao, Guid curso) =>
        NovoLote(escopo, new([], [], [new ConflitoDeLinhas(inscricao, LinhasEmConflito(1, 2))]), Hash,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            avaliacoes: [new AvaliacaoApurada(inscricao, curso, "TECNOLOGICA", SituacaoDaAvaliacao.EmConflito, null)]);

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
