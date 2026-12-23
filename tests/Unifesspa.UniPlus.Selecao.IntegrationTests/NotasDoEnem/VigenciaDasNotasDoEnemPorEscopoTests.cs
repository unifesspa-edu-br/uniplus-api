namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

/// <summary>Quais importações contam para uma inscrição: só as do mesmo processo, etapa e edição, e só as que trazem a inscrição.</summary>
[Trait("Category", "Integration")]
public sealed class VigenciaDasNotasDoEnemPorEscopoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Importação posterior de outra edição não substitui a anterior")]
    public async Task InscricoesVigentes_PosteriorDeOutraEdicao_MantemAnterior()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        await ConferirQueAsDuasValemAsync(escopo, escopo, "2024");
    }

    [Fact(DisplayName = "Importação posterior de outra etapa não substitui a anterior")]
    public async Task InscricoesVigentes_PosteriorDeOutraEtapa_MantemAnterior()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        await ConferirQueAsDuasValemAsync(escopo, escopo with { EtapaId = Guid.CreateVersion7() }, Edicao);
    }

    [Fact(DisplayName = "Importação posterior de outro processo não substitui a anterior")]
    public async Task InscricoesVigentes_PosteriorDeOutroProcesso_MantemAnterior()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Escopo outroProcesso = await NovoEscopoAsync(fixture);
        await ConferirQueAsDuasValemAsync(escopo, outroProcesso with { EtapaId = escopo.EtapaId }, Edicao);
    }

    [Fact(DisplayName = "Só quem veio no arquivo deixa de contar como ainda sem linha")]
    public async Task SemPresencaNoEscopo_UmaComNotaELinhaSemInscricao_DevolveSoAAusente()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        Guid ausente = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[1]);
        ResultadoDoCruzamento cruzamento = ComNota((inscricao, "240000000001", 600m)) with
        {
            LinhasSemInscrito = [new LinhaSemInscritoNoCruzamento(2, "***.***.***-**", "Pessoa fictícia", null)],
        };
        await SalvarAsync(fixture, NovoLote(escopo, cruzamento, Hash, Instante));

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        List<Guid> semPresenca = await VigenciaDasNotasDoEnem.SemPresencaNoEscopo(
                contexto, contexto.Inscricoes.Where(i => i.ProcessoSeletivoId == escopo.ProcessoId), escopo.ProcessoId, escopo.EtapaId, Edicao)
            .Select(i => i.Id).ToListAsync();

        semPresenca.Should().Equal(ausente);
    }

    [Fact(DisplayName = "Quem só veio no arquivo de outra etapa ou de outra edição continua como ainda sem linha")]
    public async Task SemPresencaNoEscopo_ImportadaEmOutraEtapaEOutraEdicao_DevolveAInscricao()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        ResultadoDoCruzamento cruzamento = ComNotaEConflito(inscricao);
        await SalvarAsync(fixture,
            NovoLote(escopo with { EtapaId = Guid.CreateVersion7() }, cruzamento, Hash, Instante),
            NovoLote(escopo, cruzamento, new string('b', 64), Instante.AddDays(1), edicao: "2024"));

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        List<Guid> semPresenca = await VigenciaDasNotasDoEnem.SemPresencaNoEscopo(
                contexto, contexto.Inscricoes.Where(i => i.ProcessoSeletivoId == escopo.ProcessoId), escopo.ProcessoId, escopo.EtapaId, Edicao)
            .Select(i => i.Id).ToListAsync();

        semPresenca.Should().Equal(inscricao);
    }

    [Fact(DisplayName = "Inscrição com nota e com conflito na mesma importação aparece uma vez, em conflito, e sem repetir as notas")]
    public async Task InscricoesVigentes_NotaEConflitoNaMesmaImportacao_ApareceUmaVezEmConflito()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        LoteDeNotasDoEnem importacao = NovoLote(escopo, ComNotaEConflito(inscricao), Hash, Instante);
        await SalvarAsync(fixture, importacao);

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        List<PresencaNoLote> presencas = await VigenciaDasNotasDoEnem.InscricoesVigentes(contexto)
            .Where(p => p.InscricaoId == inscricao).ToListAsync();
        IReadOnlyList<LancamentoVigente> notas = await new LancamentosDeNotaReader(contexto).ListarVigentesAsync(escopo.EtapaId, [inscricao]);

        presencas.Should().Equal(new PresencaNoLote { LoteId = importacao.Id, InscricaoId = inscricao, Conflito = true });
        notas.Select(n => n.ItemCodigo).Should().HaveCount(importacao.Lancamentos.Count).And.OnlyHaveUniqueItems();
    }

    private static ResultadoDoCruzamento ComNotaEConflito(Guid inscricao) =>
        ComNota((inscricao, "240000000001", 600m)) with { Conflitos = [new ConflitoDeLinhas(inscricao, LinhasEmConflito(2, 3))] };

    private async Task ConferirQueAsDuasValemAsync(Escopo escopoDaAnterior, Escopo escopoDaPosterior, string edicaoDaPosterior)
    {
        Guid inscricao = await InscreverAsync(fixture, escopoDaAnterior, PersonasDeTeste.Candidatas[0]);
        ResultadoDoCruzamento cruzamento = ComNota((inscricao, "240000000001", 600m));
        LoteDeNotasDoEnem anterior = NovoLote(escopoDaAnterior, cruzamento, Hash, Instante);
        LoteDeNotasDoEnem posterior = NovoLote(
            escopoDaPosterior, cruzamento, new string('b', 64), Instante.AddDays(1), edicao: edicaoDaPosterior);
        await SalvarAsync(fixture, anterior, posterior);

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        List<Guid> vigentes = await VigenciaDasNotasDoEnem.InscricoesVigentes(contexto)
            .Where(p => p.InscricaoId == inscricao).Select(p => p.LoteId).ToListAsync();

        vigentes.Should().BeEquivalentTo([anterior.Id, posterior.Id]);
    }
}
