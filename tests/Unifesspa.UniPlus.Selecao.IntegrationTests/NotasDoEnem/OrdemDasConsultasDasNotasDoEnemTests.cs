namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

/// <summary>
/// O resultado completo e a ordem das consultas que dependem de qual importação vale para cada inscrição. Em todos os casos
/// há uma importação que substitui a anterior só para parte das inscrições.
/// </summary>
[Trait("Category", "Integration")]
public sealed class OrdemDasConsultasDasNotasDoEnemTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private static readonly DateTimeOffset Fim = ApoioDaEvidenciaDoInepDeTeste.Encerramento;

    [Fact(DisplayName = "As avaliações saem por inscrição e curso, cada uma com a nota da importação que vale")]
    public async Task Avaliacoes_DuasOpcoesEImportacaoSubstituida_SaemPorInscricaoECurso()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid[] cursos = EmOrdem(Guid.CreateVersion7(), Guid.CreateVersion7());
        Guid[] inscricoes = EmOrdem(await InscreverComCursosAsync(escopo, 0, cursos), await InscreverComCursosAsync(escopo, 1, cursos));
        Guid semResultado = await InscreverComCursosAsync(escopo, 2, cursos);
        await SalvarAsync(fixture,
            ComAvaliacoes(escopo, 'a', 500m, cursos, inscricoes[1], inscricoes[0]),
            ComAvaliacoes(escopo, 'b', 700m, cursos, inscricoes[0]));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<AvaliacaoVigente> resultado = await new AvaliacoesDaEtapaReader(contexto)
            .ListarVigentesAsync(escopo.EtapaId, [semResultado, inscricoes[1], inscricoes[0]]);
        resultado.Select(a => (a.InscricaoId, a.OfertaCursoId, a.Media!.Valor)).Should().Equal(
            (inscricoes[0], cursos[0], 700m), (inscricoes[0], cursos[1], 700m),
            (inscricoes[1], cursos[0], 500m), (inscricoes[1], cursos[1], 500m));
    }

    [Fact(DisplayName = "Os conflitos que valem saem pelo número de inscrição, e as linhas de cada um, pelo número da linha")]
    public async Task Conflitos_ImportacaoSubstituida_SaemPeloNumeroDeInscricao()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid terceira = await InscreverComNumeroAsync(escopo, 0, "UNI-ORDEM-3");
        Guid segunda = await InscreverComNumeroAsync(escopo, 1, "UNI-ORDEM-2");
        Guid primeira = await InscreverComNumeroAsync(escopo, 2, "UNI-ORDEM-1");
        await SalvarAsync(fixture,
            NovoLote(escopo, EmConflito(terceira, segunda, primeira), Hash, Fim),
            NovoLote(escopo, ComNota((segunda, "240000000002", 600m)), new string('b', 64), Fim.AddDays(1)));

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ConflitoDoRetornoDoInep> resultado = await new LeitorDosConflitosDoRetornoDoInep(contexto)
            .ListarAsync(escopo.ProcessoId, escopo.EtapaId, Edicao);

        resultado.Select(c => c.Inscricao.Id).Should().Equal(primeira, terceira);
        resultado.SelectMany(c => c.Linhas).Select(l => l.NumeroDaLinha).Should().Equal(5, 6, 1, 2);
    }

    [Fact(DisplayName = "As inscrições ainda sem linha saem pelo identificador, sem quem já teve nota ou conflito em qualquer importação")]
    public async Task AindaSemLinha_NotaConflitoEOutraEdicao_SaemPeloIdentificador()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid[] inscricoes = await InscreverVariasAsync(escopo, 5);
        await SalvarAsync(fixture,
            NovoLote(escopo, ComNota((inscricoes[0], "240000000001", 600m)), Hash, Fim),
            NovoLote(escopo, EmConflito(inscricoes[2]), new string('b', 64), Fim.AddDays(1)),
            NovoLote(escopo, ComNota((inscricoes[4], "240000000005", 600m)), new string('c', 64), Fim.AddDays(2), edicao: "2024"));

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        PaginaDeInscricoesAindaSemLinha pagina = await new InscricoesAindaSemLinhaDoEnemReader(contexto).ListarAsync(
            new(escopo.ProcessoId, escopo.EtapaId, Edicao, AfterSortKey: null, AfterId: null, Limit: 10, PaginationDirection.Next, IncluirTotal: true));

        pagina.InscricaoIds.Should().Equal(inscricoes[1], inscricoes[3], inscricoes[4]);
        pagina.Total.Should().Be(3);
    }

    [Fact(DisplayName = "A situação do retorno do INEP sai pelo identificador da inscrição, segundo a importação que vale")]
    public async Task EvidenciaDoRetorno_ImportacaoSubstituida_SaiPeloIdentificador()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid[] inscricoes = await InscreverVariasAsync(escopo, 3);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(Fim.AddDays(1), inscricoes);
        LoteDeNotasDoEnem anterior = NovoLote(escopo, EmConflito(inscricoes[2], inscricoes[0]), Hash, Fim.AddDays(2));
        LoteDeNotasDoEnem posterior = NovoLote(escopo, ComNota((inscricoes[2], "240000000003", 600m)), new string('b', 64), Fim.AddDays(3));
        await SalvarAsync(fixture, anterior, posterior);
        await apoio.ReceberAsync(envio, 1, anterior);
        await apoio.ReceberAsync(envio, 1, posterior);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(4), [Edicao]);
        resultado.Select(r => (r.InscricaoId, r.Evidencias.Single())).Should().Equal(
            (inscricoes[0], EvidenciaDoRetornoDoInep.ConflitoPendente(2025)),
            (inscricoes[1], EvidenciaDoRetornoDoInep.SemResultado(2025)),
            (inscricoes[2], EvidenciaDoRetornoDoInep.ComResultado(2025)));
    }

    // O texto do identificador segue a mesma ordem em que o Postgres ordena o uuid.
    private static Guid[] EmOrdem(params Guid[] ids) => [.. ids.OrderBy(id => id.ToString(), StringComparer.Ordinal)];

    // As duas linhas de cada conflito são gravadas fora de ordem.
    private static ResultadoDoCruzamento EmConflito(params Guid[] inscricoes) =>
        new([], [], [.. inscricoes.Select((id, indice) => new ConflitoDeLinhas(id, LinhasEmConflito((indice * 2) + 2, (indice * 2) + 1)))]);

    private static LoteDeNotasDoEnem ComAvaliacoes(Escopo escopo, char hash, decimal nota, Guid[] cursos, params Guid[] inscricoes) =>
        NovoLote(escopo, ComNota([.. inscricoes.Select((id, indice) => (id, $"24{(uint)indice:D10}", nota))]), new string(hash, 64), Fim,
            avaliacoes: [.. inscricoes.SelectMany(id => cursos.Select(curso =>
                new AvaliacaoApurada(id, curso, "TECNOLOGICA", SituacaoDaAvaliacao.Apurada, new MediaPonderada(nota, 1m))))]);

    private async Task<Guid[]> InscreverVariasAsync(Escopo escopo, int quantidade)
    {
        List<Guid> inscricoes = [];
        foreach (PersonasDeTeste.PessoaFicticia pessoa in PersonasDeTeste.Candidatas.Take(quantidade))
            inscricoes.Add(await InscreverAsync(fixture, escopo, pessoa));
        return EmOrdem([.. inscricoes]);
    }

    private Task<Guid> InscreverComCursosAsync(Escopo escopo, int pessoa, Guid[] cursos) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[pessoa], SituacaoInscricao.Enviada, Edicao)
            { OfertaCursoId = cursos[1], OfertaCursoSegundaOpcaoId = cursos[0] });

    private Task<Guid> InscreverComNumeroAsync(Escopo escopo, int pessoa, string numero) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[pessoa], SituacaoInscricao.Enviada, Edicao) { NumeroDeInscricao = numero });
}
