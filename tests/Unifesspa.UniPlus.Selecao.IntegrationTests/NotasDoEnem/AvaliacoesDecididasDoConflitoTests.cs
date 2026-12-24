namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class AvaliacoesDecididasDoConflitoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task ListarVigentes_DecisaoSubstituida_RetornaAvaliacaoDaLinhaVigenteUmaVez()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao) { OfertaCursoId = curso });
        LoteDeNotasDoEnem lote = CriarLote(escopo, inscricao, curso);
        await SalvarAsync(fixture, lote);
        await RegistrarDecisoesAsync(escopo, lote, inscricao, curso);
        ConferirAvaliacao(await ListarAsync(escopo, inscricao));
    }

    [Fact]
    public async Task ListarVigentes_ConflitoSemDecisao_RetornaSemMediaESemAreas()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso);
        await SalvarAsync(fixture, CriarLote(escopo, inscricao, curso));
        IReadOnlyList<AvaliacaoVigente> resultado = await ListarAsync(escopo, inscricao);
        ConferirConflito(resultado.Should().ContainSingle().Which);
    }

    [Fact]
    public async Task ListarVigentes_DecisaoApenasNaPrimeiraOpcao_RetornaAmbasAsAvaliacoes()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid primeiroCurso = Guid.CreateVersion7();
        Guid segundoCurso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, primeiroCurso, segundoCurso);
        LoteDeNotasDoEnem lote = CriarLoteParaDoisCursos(escopo, inscricao, primeiroCurso, segundoCurso);
        await SalvarAsync(fixture, lote);
        await RegistrarDecisoesAsync(escopo, lote, inscricao, primeiroCurso);
        IReadOnlyList<AvaliacaoVigente> resultado = await ListarAsync(escopo, inscricao);
        resultado.Should().HaveCount(2);
        ConferirConflito(resultado.Single(a => a.OfertaCursoId == segundoCurso));
        await ConferirLinhaEscolhidaAsync(resultado.Single(a => a.OfertaCursoId == primeiroCurso), lote);
    }

    [Fact]
    public async Task ListarVigentes_LoteMaisRecenteSemConflito_NaoRetornaDecisaoAntiga()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso);
        LoteDeNotasDoEnem antigo = CriarLote(escopo, inscricao, curso);
        await SalvarAsync(fixture, antigo);
        await RegistrarDecisoesAsync(escopo, antigo, inscricao, curso);
        await SalvarAsync(fixture, CriarLoteSemConflito(escopo, inscricao, curso));
        AvaliacaoVigente avaliacao = (await ListarAsync(escopo, inscricao)).Should().ContainSingle().Which;
        avaliacao.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        avaliacao.Media!.SomaPonderada.Should().Be(600m);
        avaliacao.Media.SomaDosPesos.Should().Be(1m);
    }

    [Fact]
    public async Task ListarVigentes_CursoAlteradoAposDecisao_NaoRetornaAvaliacaoDoCursoAnterior()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso);
        LoteDeNotasDoEnem lote = CriarLote(escopo, inscricao, curso);
        await SalvarAsync(fixture, lote);
        await RegistrarDecisoesAsync(escopo, lote, inscricao, curso);
        Guid novoCurso = Guid.CreateVersion7();
        await AlterarCursoAsync(inscricao, novoCurso);
        AvaliacaoVigente avaliacao = (await ListarAsync(escopo, inscricao)).Should().ContainSingle().Which;
        avaliacao.OfertaCursoId.Should().Be(novoCurso);
        ConferirConflito(avaliacao);
    }

    [Fact]
    public async Task ListarVigentes_CursoAcrescentadoComLoteMaisRecenteSemConflito_NaoRetornaDecisaoAntiga()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid curso = Guid.CreateVersion7();
        Guid cursoAcrescentado = Guid.CreateVersion7();
        Guid inscricao = await InscreverAsync(escopo, curso);
        LoteDeNotasDoEnem antigo = CriarLote(escopo, inscricao, curso);
        await SalvarAsync(fixture, antigo);
        await AcrescentarCursoEDecidirLinhaAsync(escopo, antigo, inscricao, cursoAcrescentado);
        AvaliacaoVigente anterior = (await ListarAsync(escopo, inscricao)).Single(a => a.OfertaCursoId == cursoAcrescentado);
        anterior.Media!.SomaPonderada.Should().Be(1400m);
        await SalvarAsync(fixture, CriarLoteSemConflitoParaDoisCursos(escopo, inscricao, curso, cursoAcrescentado));
        ConferirAvaliacaoAtual(await ListarAsync(escopo, inscricao), cursoAcrescentado);
    }

    private async Task AcrescentarCursoEDecidirLinhaAsync(Escopo escopo, LoteDeNotasDoEnem antigo, Guid inscricao, Guid curso)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await contexto.Set<InscricaoRecord>().Where(i => i.Id == inscricao)
            .ExecuteUpdateAsync(i => i.SetProperty(r => r.OfertaCursoSegundaOpcaoId, curso));
        Guid ocorrencia = antigo.Ocorrencias.Single().Id;
        LinhaDoConflitoDoRetorno linha = await contexto.Set<LinhaDoConflitoDoRetorno>()
            .SingleAsync(l => l.OcorrenciaId == ocorrencia && l.NumeroDaLinha == 2);
        AvaliacaoDoConflito escolhida = AvaliacaoDoConflito.Criar(linha.Id, ocorrencia,
            new(inscricao, linha.NumeroDaLinha, curso, "GERAL", new(1400m, 2m)));
        contexto.Add(escolhida);
        contexto.Add(Decidir(escolhida, escopo, null));
        await contexto.SaveChangesAsync();
    }

    private static LoteDeNotasDoEnem CriarLoteSemConflitoParaDoisCursos(Escopo escopo, Guid inscricao, Guid curso, Guid cursoAcrescentado) =>
        NovoLote(escopo, ComNota((inscricao, "240000000001", 600m)), new string('b', 64),
            new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), avaliacoes:
            [new(inscricao, curso, "GERAL", SituacaoDaAvaliacao.Apurada, new MediaPonderada(600m, 1m)),
             new(inscricao, cursoAcrescentado, "GERAL", SituacaoDaAvaliacao.Apurada, new MediaPonderada(600m, 1m))]);

    private static void ConferirAvaliacaoAtual(IReadOnlyList<AvaliacaoVigente> resultado, Guid curso)
    {
        resultado.Should().HaveCount(2);
        AvaliacaoVigente atual = resultado.Single(a => a.OfertaCursoId == curso);
        atual.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        atual.Media!.SomaPonderada.Should().Be(600m);
        atual.Media.SomaDosPesos.Should().Be(1m);
    }

    private Task<Guid> InscreverAsync(Escopo escopo, Guid curso, Guid? segundoCurso = null) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao)
            { OfertaCursoId = curso, OfertaCursoSegundaOpcaoId = segundoCurso });

    private async Task<IReadOnlyList<AvaliacaoVigente>> ListarAsync(Escopo escopo, Guid inscricao)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        InscricaoRecord registro = await contexto.Set<InscricaoRecord>().SingleAsync(i => i.Id == inscricao);
        Guid[] cursos = [.. new Guid?[] { registro.OfertaCursoId, registro.OfertaCursoSegundaOpcaoId }.OfType<Guid>()];
        ConfiguracaoPublicada configuracao = ConfiguracaoDasAvaliacoesDeTeste.ParaCursos(cursos);
        var servico = new AvaliacoesVigentesDaEtapa(new AvaliacoesDaEtapaReader(contexto), new LeitorDosConflitosDoRetornoDoInep(contexto));
        return (await servico.ListarAsync(configuracao, escopo.ProcessoId, escopo.EtapaId, [inscricao])).Avaliacoes;
    }

    private static void ConferirConflito(AvaliacaoVigente avaliacao)
    {
        avaliacao.Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
        avaliacao.Media.Should().BeNull();
        avaliacao.Areas.Should().BeEmpty();
    }

    private async Task ConferirLinhaEscolhidaAsync(AvaliacaoVigente avaliacao, LoteDeNotasDoEnem lote)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid ocorrencia = lote.Ocorrencias.Single().Id;
        Guid linha = await contexto.Set<LinhaDoConflitoDoRetorno>().Where(l => l.OcorrenciaId == ocorrencia && l.NumeroDaLinha == 2)
            .Select(l => l.Id).SingleAsync();
        NotaDaLinhaDoConflito[] notas = await contexto.Set<NotaDaLinhaDoConflito>().Where(n => n.LinhaDoConflitoId == linha).ToArrayAsync();
        avaliacao.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        avaliacao.Media!.SomaPonderada.Should().Be(1400m);
        avaliacao.Media.SomaDosPesos.Should().Be(2m);
        notas.Should().HaveCount(5);
        avaliacao.Areas.Select(a => a.AreaCodigo).Should().Equal(AreaDoEnem.Todas);
        foreach (AreaDaAvaliacao area in avaliacao.Areas)
            ConferirNota(area, notas.Single(n => n.AreaCodigo == area.AreaCodigo));
    }

    private static void ConferirNota(AreaDaAvaliacao area, NotaDaLinhaDoConflito nota)
    {
        area.Nota.Should().Be(nota.Nota);
        area.Situacao.Should().Be(nota.Situacao);
    }

    private static LoteDeNotasDoEnem CriarLoteParaDoisCursos(Escopo escopo, Guid inscricao, Guid primeiro, Guid segundo) =>
        CriarLoteComCursos(escopo, inscricao, LinhasDiferentes(), primeiro, segundo);

    private static LoteDeNotasDoEnem CriarLoteComCursos(Escopo escopo, Guid inscricao, IReadOnlyList<LinhaEmConflito> linhas, params Guid[] cursos) =>
        LoteDeNotasDoEnem.Registrar(new(escopo.ProcessoId, escopo.EtapaId, Edicao),
            new("INEP_ENEM_RETORNO", "v1", Hash, Hash), new("conta-admin", null, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            linhas.Count, escopo.VersaoId, new([], [], [new(inscricao, linhas)]),
            new([.. cursos.Select(curso => new AvaliacaoApurada(inscricao, curso, "GERAL", SituacaoDaAvaliacao.EmConflito, null))],
                AvaliarLinhas(inscricao, cursos)));

    private static LinhaEmConflito[] LinhasDiferentes() =>
        [new(1, "240000000001", Areas(500m)), new(2, "240000000002", Areas(700m))];

    private static LoteDeNotasDoEnem CriarLoteSemConflito(Escopo escopo, Guid inscricao, Guid curso) =>
        NovoLote(escopo, ComNota((inscricao, "240000000001", 600m)), new string('b', 64),
            new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), avaliacoes:
            [new(inscricao, curso, "GERAL", SituacaoDaAvaliacao.Apurada, new MediaPonderada(600m, 1m))]);

    private async Task AlterarCursoAsync(Guid inscricao, Guid novoCurso)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await contexto.Set<InscricaoRecord>().Where(i => i.Id == inscricao)
            .ExecuteUpdateAsync(i => i.SetProperty(r => r.OfertaCursoId, novoCurso));
    }

    private static void ConferirAvaliacao(IReadOnlyList<AvaliacaoVigente> resultado)
    {
        AvaliacaoVigente avaliacao = resultado.Should().ContainSingle().Which;
        avaliacao.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        avaliacao.Media!.SomaPonderada.Should().Be(1400m);
        avaliacao.Media.SomaDosPesos.Should().Be(2m);
        avaliacao.Areas.Select(a => a.AreaCodigo).Should().Equal(AreaDoEnem.Todas);
    }

    private static LoteDeNotasDoEnem CriarLote(Escopo escopo, Guid inscricao, Guid curso) =>
        CriarLoteComCursos(escopo, inscricao, LinhasEmConflito(1, 2), curso);

    private async Task RegistrarDecisoesAsync(Escopo escopo, LoteDeNotasDoEnem lote, Guid inscricao, Guid curso)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid ocorrencia = lote.Ocorrencias.Single().Id;
        AvaliacaoDoConflito[] avaliacoes = await contexto.Set<AvaliacaoDoConflito>()
            .Where(a => a.OcorrenciaId == ocorrencia && a.OfertaCursoId == curso)
            .OrderBy(a => a.SomaPonderada).ToArrayAsync();
        AvaliacaoDoConflito primeira = avaliacoes[0];
        AvaliacaoDoConflito segunda = avaliacoes[1];
        await SalvarDecisoesAsync(contexto, escopo, primeira, segunda);
    }

    private static async Task SalvarDecisoesAsync(UniPlusDbContext contexto, Escopo escopo,
        AvaliacaoDoConflito primeira, AvaliacaoDoConflito segunda)
    {
        DecisaoDoConflitoDoInep anterior = Decidir(primeira, escopo, null);
        contexto.Add(anterior);
        await contexto.SaveChangesAsync();
        contexto.Add(Decidir(segunda, escopo, anterior.Id));
        await contexto.SaveChangesAsync();
    }

    private static AvaliacaoDaLinhaEmConflito[] AvaliarLinhas(Guid inscricao, params Guid[] cursos) =>
        [.. cursos.SelectMany(curso => new[]
        {
            new AvaliacaoDaLinhaEmConflito(inscricao, 1, curso, "GERAL", new(600m, 2m)),
            new AvaliacaoDaLinhaEmConflito(inscricao, 2, curso, "GERAL", new(1400m, 2m)),
        })];

    private static DecisaoDoConflitoDoInep Decidir(AvaliacaoDoConflito avaliacao, Escopo escopo, Guid? anterior) =>
        DecisaoDoConflitoDoInep.Registrar(avaliacao, escopo.VersaoId, Guid.CreateVersion7(),
            TextoSensivelCifrado.Reidratar([1, 2, 3]), new("conta-ficticia", null, DateTimeOffset.UnixEpoch), anterior).Value!;
}
