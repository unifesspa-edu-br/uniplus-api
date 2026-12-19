namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class LinhasEmConflitoPersistenceTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task Lote_LinhasEmConflitoEDuplicata_PersisteLinhasNotasEAvaliacoes()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        Guid[] cursos = [Guid.CreateVersion7(), Guid.CreateVersion7()];
        ResultadoDoCruzamento cruzamento = Cruzar(inscricao, cursos);
        LoteDeNotasDoEnem lote = CriarLote(escopo, inscricao, cursos, cruzamento);
        await SalvarAsync(fixture, lote);
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        LoteDeNotasDoEnem gravado = await leitura.LotesDeNotasDoEnem
            .Include(l => l.Ocorrencias).ThenInclude(o => o.LinhasDoConflito).ThenInclude(l => l.Notas)
            .Include(l => l.Ocorrencias).ThenInclude(o => o.LinhasDoConflito).ThenInclude(l => l.Avaliacoes)
            .Include(l => l.Avaliacoes).SingleAsync(l => l.Id == lote.Id);
        Conferir(gravado, inscricao, cursos);
    }

    private static ResultadoDoCruzamento Cruzar(Guid inscricao, Guid[] cursos)
    {
        IReadOnlyList<LinhaEmConflito> linhas = LinhasEmConflito(2, 3);
        string cpf = PersonasDeTeste.Candidatas[0].Cpf;
        LinhaDeRetorno primeira = new(2, cpf, null, null, linhas[0].NumeroDeInscricaoNoEnem, linhas[0].Areas);
        LinhaDeRetorno segunda = new(3, cpf, null, null, linhas[1].NumeroDeInscricaoNoEnem, Areas(700m));
        IndiceCegoDoCpf indice = IndiceCegoDoCpf.De([1]);
        return CruzamentoDasNotasComInscritos.Cruzar(
            [primeira, segunda, primeira with { NumeroDaLinha = 4 }],
            new Dictionary<string, IndiceCegoDoCpf> { [cpf] = indice }, [new(inscricao, indice, cursos)]);
    }

    private static LoteDeNotasDoEnem CriarLote(Escopo escopo, Guid inscricao, Guid[] cursos, ResultadoDoCruzamento cruzamento)
    {
        AvaliacaoApurada[] gerais = [.. cursos.Select(curso => new AvaliacaoApurada(
            inscricao, curso, "TECNOLOGICA", SituacaoDaAvaliacao.EmConflito, null))];
        AvaliacaoDaLinhaEmConflito[] avaliacoes = [.. cruzamento.Conflitos[0].Linhas.SelectMany(linha =>
            cursos.Select((curso, indice) => new AvaliacaoDaLinhaEmConflito(
                inscricao, linha.NumeroDaLinha, curso, "TECNOLOGICA", new(linha.NumeroDaLinha * 100m + indice, 1m))))];
        return LoteDeNotasDoEnem.Registrar(new(escopo.ProcessoId, escopo.EtapaId, Edicao),
            new("INEP_ENEM_RETORNO", "v1", Hash, Hash), new("conta-admin", null, DateTimeOffset.UtcNow),
            3, escopo.VersaoId, cruzamento, new(gerais, avaliacoes));
    }

    private static void Conferir(LoteDeNotasDoEnem lote, Guid inscricao, Guid[] cursos)
    {
        lote.Avaliacoes.Should().HaveCount(2).And.OnlyContain(a => a.InscricaoId == inscricao && a.Situacao == SituacaoDaAvaliacao.EmConflito);
        lote.Avaliacoes.Select(a => a.OfertaCursoId).Should().BeEquivalentTo(cursos);
        OcorrenciaDoLoteDeNotas ocorrencia = lote.Ocorrencias.Should().ContainSingle().Subject;
        ocorrencia.InscricaoId.Should().Be(inscricao);
        ocorrencia.LinhasDoConflito.Select(l => l.NumeroDaLinha).Should().BeEquivalentTo([2, 3]);
        foreach (LinhaDoConflitoDoRetorno linha in ocorrencia.LinhasDoConflito)
        {
            ConferirLinha(linha, cursos);
        }
    }

    private static void ConferirLinha(LinhaDoConflitoDoRetorno linha, Guid[] cursos)
    {
        LinhaEmConflito esperada = LinhasEmConflito(linha.NumeroDaLinha)[0];
        linha.NumeroDeInscricaoNoEnem.Should().Be(esperada.NumeroDeInscricaoNoEnem);
        linha.Notas.Should().HaveCount(5);
        foreach (ResultadoDaAreaNoRetorno area in Areas(linha.NumeroDaLinha == 2 ? 600m : 700m))
        {
            NotaDaLinhaDoConflito nota = linha.Notas.Single(n => n.AreaCodigo == area.Area);
            nota.Nota.Should().Be(area.Nota);
            nota.Situacao.Should().Be(area.Situacao);
        }
        ConferirAvaliacoes(linha, cursos);
    }

    private static void ConferirAvaliacoes(LinhaDoConflitoDoRetorno linha, Guid[] cursos)
    {
        linha.Avaliacoes.Should().HaveCount(2);
        for (int indice = 0; indice < cursos.Length; indice++)
        {
            AvaliacaoDoConflito avaliacao = linha.Avaliacoes.Single(a => a.OfertaCursoId == cursos[indice]);
            avaliacao.GrupoAreaEnemCodigo.Should().Be("TECNOLOGICA");
            avaliacao.SomaPonderada.Should().Be(linha.NumeroDaLinha * 100m + indice);
            avaliacao.SomaDosPesos.Should().Be(1m);
        }
    }
}
