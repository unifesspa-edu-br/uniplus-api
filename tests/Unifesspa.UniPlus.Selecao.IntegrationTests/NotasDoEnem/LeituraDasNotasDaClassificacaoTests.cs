namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

/// <summary>A leitura das notas da classificação com o Postgres real: do envio, do retorno e da importação gravados até as pessoas ou as pendências.</summary>
[Trait("Category", "Integration")]
public sealed class LeituraDasNotasDaClassificacaoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private static readonly DateTimeOffset Fim = ApoioDaEvidenciaDoInepDeTeste.Encerramento;
    private static readonly string OutroHash = new('b', 64);
    private static readonly Guid CursoA = Guid.CreateVersion7();
    private static readonly Guid CursoB = Guid.CreateVersion7();

    [Fact(DisplayName = "Numa consulta concluída, quem tem nota ou não tem resultado segue, e quem está em conflito é a pendência")]
    public async Task LerAsync_ConsultaConcluida_SeparaQuemTemPendencia()
    {
        Cenario cenario = await PrepararAsync(3);
        (Guid comNota, Guid emConflito, Guid semResultado) = (cenario.Inscricoes[0], cenario.Inscricoes[1], cenario.Inscricoes[2]);
        await ImportarNoEnvioAsync(cenario, 1, Lote(cenario, 2, Hash, [comNota], [emConflito]));

        NotasComPendencias lidas = (await LerAsync(cenario)).Should().BeOfType<NotasComPendencias>().Which;

        lidas.Pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(emConflito, CursoA), NoCurso(emConflito, CursoB));
        lidas.Pendencias.Inscricoes.Distinct().Should().Equal(emConflito);
        lidas.PessoasSemPendencia.Select(static pessoa => pessoa.Dados.InscricaoId).Should().Equal(comNota, semResultado);
        lidas.PessoasSemPendencia.Select(static pessoa => pessoa.EdicoesPorOferta[CursoB].Single().Media?.Valor).Should().Equal(600m, null);
    }

    [Fact(DisplayName = "Com o conflito decidido nos dois cursos, a pessoa segue com a linha escolhida")]
    public async Task LerAsync_ConflitoDecidido_SegueComALinhaEscolhida()
    {
        Cenario cenario = await PrepararAsync(1);
        LoteDeNotasDoEnem lote = Lote(cenario, 2, Hash, [], [cenario.Inscricoes[0]]);
        await ImportarNoEnvioAsync(cenario, 1, lote);
        await DecidirAsync(cenario, lote, CursoA);
        await DecidirAsync(cenario, lote, CursoB);

        NotasCompletas lidas = (await LerAsync(cenario)).Should().BeOfType<NotasCompletas>().Which;

        lidas.Pessoas.Single().EdicoesPorOferta.Values.Should().OnlyContain(static edicoes => edicoes.Single().Media!.Valor == 600m);
    }

    [Fact(DisplayName = "Com o conflito decidido num curso, a pendência é só do outro")]
    public async Task LerAsync_ConflitoDecididoNumCurso_PendenciaSoNoOutro()
    {
        Cenario cenario = await PrepararAsync(1);
        LoteDeNotasDoEnem lote = Lote(cenario, 2, Hash, [], [cenario.Inscricoes[0]]);
        await ImportarNoEnvioAsync(cenario, 1, lote);
        await DecidirAsync(cenario, lote, CursoA);

        NotasComPendencias lidas = (await LerAsync(cenario)).Should().BeOfType<NotasComPendencias>().Which;

        lidas.Pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(cenario.Inscricoes[0], CursoB));
        lidas.Pendencias.NotasAusentes.Should().BeEmpty();
        lidas.Pendencias.NotasDivergentes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com todas as linhas do conflito eliminadas, a pendência é própria em cada curso, sem conflito nem nota ausente")]
    public async Task LerAsync_TodasAsLinhasEliminadas_PendenciaPropriaNosDoisCursos()
    {
        Cenario cenario = await PrepararAsync(1);
        await ImportarNoEnvioAsync(cenario, 1, Lote(cenario, 2, Hash, [], [cenario.Inscricoes[0]], notaDoConflito: 200m));

        NotasComPendencias lidas = (await LerAsync(cenario, comEliminacao: true)).Should().BeOfType<NotasComPendencias>().Which;

        lidas.Pendencias.CursosSemLinhaConcorrente.Should().Equal(NoCurso(cenario.Inscricoes[0], CursoA), NoCurso(cenario.Inscricoes[0], CursoB));
        lidas.Pendencias.ConflitosSemDecisao.Should().BeEmpty();
        lidas.Pendencias.NotasAusentes.Should().BeEmpty();
        lidas.PessoasSemPendencia.Should().BeEmpty();
    }

    [Fact(DisplayName = "O curso trocado depois da importação fica com a nota ausente, só nele")]
    public async Task LerAsync_CursoTrocadoDepoisDaImportacao_NotaAusente()
    {
        Cenario cenario = await PrepararAsync(1);
        await ImportarNoEnvioAsync(cenario, 1, Lote(cenario, 2, Hash, [cenario.Inscricoes[0]], []));
        Guid cursoNovo = Guid.CreateVersion7();
        await using (UniPlusDbContext contexto = fixture.CreateDbContext())
            await contexto.Inscricoes.Where(i => i.Id == cenario.Inscricoes[0]).ExecuteUpdateAsync(s => s.SetProperty(i => i.OfertaCursoSegundaOpcaoId, cursoNovo));

        NotasComPendencias lidas = (await LerAsync(cenario, segundaOpcao: cursoNovo)).Should().BeOfType<NotasComPendencias>().Which;

        lidas.Pendencias.NotasAusentes.Should().Equal(new NotaAusente(cenario.Inscricoes[0], cursoNovo, EdicaoDoEnemDaNota.De(Edicao)));
        lidas.Pendencias.Inscricoes.Should().ContainSingle();
    }

    [Fact(DisplayName = "Quando um arquivo antigo responde ao envio novo, o conflito da importação mais recente continua sendo pendência")]
    public async Task LerAsync_ArquivoAntigoNoEnvioNovo_ConflitoDaImportacaoMaisRecente()
    {
        Cenario cenario = await PrepararAsync(1);
        LoteDeNotasDoEnem antigo = Lote(cenario, 2, Hash, [cenario.Inscricoes[0]], []);
        LoteDeNotasDoEnem recente = Lote(cenario, 3, OutroHash, [], [cenario.Inscricoes[0]]);
        await ImportarNoEnvioAsync(cenario, 1, antigo, recente);
        GeracaoDeEnvioAoInep novo = await cenario.Apoio.EnviarAsync(Fim.AddDays(4), [.. cenario.Inscricoes]);
        await cenario.Apoio.ReceberAsync(novo, 1, antigo);

        NotasComPendencias lidas = (await LerAsync(cenario)).Should().BeOfType<NotasComPendencias>().Which;

        (await cenario.Apoio.LerAsync(Fim.AddDays(9), [Edicao])).Single().Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ComResultado(2025));
        lidas.Pendencias.ConflitosSemDecisao.Should().Equal(NoCurso(cenario.Inscricoes[0], CursoA), NoCurso(cenario.Inscricoes[0], CursoB));
    }

    [Fact(DisplayName = "A média gravada com outros pesos é nota divergente nos dois cursos")]
    public async Task LerAsync_PesosMudaramDepoisDaImportacao_NotaDivergente()
    {
        Cenario cenario = await PrepararAsync(1);
        await ImportarNoEnvioAsync(cenario, 1, Lote(cenario, 2, Hash, [cenario.Inscricoes[0]], [], media: 650m));

        NotasComPendencias lidas = (await LerAsync(cenario)).Should().BeOfType<NotasComPendencias>().Which;

        lidas.Pendencias.NotasDivergentes.Select(static nota => nota.OfertaCursoOrigemId).Should().Equal(CursoA, CursoB);
    }

    private static PendenciaNoCurso NoCurso(Guid inscricao, Guid curso) => new(inscricao, curso, EdicaoDoEnemDaNota.De(Edicao));

    private sealed record Cenario(Escopo Escopo, EtapaProcesso Etapa, ApoioDaEvidenciaDoInepDeTeste Apoio, IReadOnlyList<Guid> Inscricoes);

    private async Task<Cenario> PrepararAsync(int pessoas)
    {
        EtapaProcesso etapa = ConfiguracaoDasAvaliacoesDeTeste.EtapaDoEnem();
        Escopo escopo = await NovoEscopoAsync(fixture) with { EtapaId = etapa.Id };
        List<Guid> inscricoes = [];
        foreach (PersonasDeTeste.PessoaFicticia pessoa in PersonasDeTeste.Candidatas.Take(pessoas))
            inscricoes.Add(await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture, new(escopo.ProcessoId, pessoa, SituacaoInscricao.Enviada, Edicao)
            { OfertaCursoId = CursoA, OfertaCursoSegundaOpcaoId = CursoB }));
        return new(escopo, etapa, new(fixture, escopo), inscricoes);
    }

    private async Task ImportarNoEnvioAsync(Cenario cenario, int dia, params LoteDeNotasDoEnem[] lotes)
    {
        GeracaoDeEnvioAoInep envio = await cenario.Apoio.EnviarAsync(Fim.AddDays(dia), [.. cenario.Inscricoes]);
        await SalvarAsync(fixture, lotes);
        foreach (LoteDeNotasDoEnem lote in lotes) await cenario.Apoio.ReceberAsync(envio, 1, lote);
    }

    private static LoteDeNotasDoEnem Lote(Cenario cenario, int dia, string hash, Guid[] comNota, Guid[] emConflito, decimal media = 600m, decimal notaDoConflito = 600m) => NovoLote(cenario.Escopo,
        new([.. comNota.Select(static (id, i) => new InscritoComNota(id, $"24{i + 1:D10}", Areas()))], [],
            [.. emConflito.Select((id, i) => new ConflitoDeLinhas(id, [.. LinhasEmConflito(100 + (2 * i), 101 + (2 * i)).Select(linha => linha with { Areas = Areas(notaDoConflito) })]))]), hash, Fim.AddDays(dia),
        avaliacoes: [.. comNota.SelectMany(id => Avaliacoes(id, SituacaoDaAvaliacao.Apurada, new MediaPonderada(media, 1m))),
            .. emConflito.SelectMany(static id => Avaliacoes(id, SituacaoDaAvaliacao.EmConflito, null))]);

    private static IEnumerable<AvaliacaoApurada> Avaliacoes(Guid inscricao, SituacaoDaAvaliacao situacao, MediaPonderada? media) =>
        new[] { CursoA, CursoB }.Select(curso => new AvaliacaoApurada(inscricao, curso, "TECNOLOGICA", situacao, media));

    private async Task DecidirAsync(Cenario cenario, LoteDeNotasDoEnem lote, Guid curso)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid ocorrencia = lote.Ocorrencias.Single(static o => o.Tipo == TipoDeOcorrenciaDoLote.Conflito).Id;
        Guid linha = await contexto.Set<LinhaDoConflitoDoRetorno>().Where(l => l.OcorrenciaId == ocorrencia).OrderBy(static l => l.NumeroDaLinha).Select(static l => l.Id).FirstAsync();
        AvaliacaoDoConflito avaliacao = await contexto.Set<AvaliacaoDoConflito>().SingleAsync(a => a.LinhaDoConflitoId == linha && a.OfertaCursoId == curso);
        contexto.Add(DecisaoDoConflitoDoInep.Registrar(avaliacao, cenario.Escopo.VersaoId, Guid.CreateVersion7(),
            TextoSensivelCifrado.Reidratar([1, 2, 3]), new("conta-ficticia", null, DateTimeOffset.UnixEpoch), null).Value!);
        await contexto.SaveChangesAsync();
    }

    private async Task<ResultadoDaConferenciaDasNotas> LerAsync(Cenario cenario, Guid? segundaOpcao = null, bool comEliminacao = false)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid segunda = segundaOpcao ?? CursoB;
        LeitorDosConflitosDoRetornoDoInep conflitos = new(contexto);
        LeituraDasNotasDaClassificacao leitura = new(new LeitorDaEvidenciaDoRetornoDoInep(contexto, new LeitorDasEdicoesDoEnem(contexto)),
            new ConfirmacaoDoConflitoPendente(conflitos), new AvaliacoesVigentesDaEtapa(new AvaliacoesDaEtapaReader(contexto), conflitos));
        return await leitura.LerAsync(cenario.Escopo.ProcessoId, ConfiguracaoDasAvaliacoesDeTeste.ParaCursos([CursoA, segunda], comEliminacao, cenario.Etapa),
            ApoioDaEvidenciaDoInepDeTeste.Periodo, Fim.AddDays(9), [.. cenario.Inscricoes.Select(id => Dados(id, segunda))], CancellationToken.None);
    }

    private static DadosDaInscricaoNoCalculo Dados(Guid inscricao, Guid segunda) => new(inscricao, "00000001", OpcoesDeCursoDaInscricao.Reidratar(CursoA, segunda),
        new Dictionary<Guid, IReadOnlySet<string>>(), [EdicaoDoEnemDaNota.De(Edicao)], null, new Dictionary<string, DadoResolvido>());
}
