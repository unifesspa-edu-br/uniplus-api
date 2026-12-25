namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class AvaliacoesVigentesDaEtapaComEliminacaoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private sealed record Cenario(Escopo Escopo, Guid Inscricao, Guid PrimeiroCurso, Guid SegundoCurso, LoteDeNotasDoEnem Lote);

    [Fact]
    public async Task ListarAsync_DecisoesConcorremNasDuasOpcoes_RetornaNotasDecididas()
    {
        Cenario cenario = await PrepararAsync(500m, 700m);
        await DecidirAsync(cenario, cenario.PrimeiroCurso, 1);
        await DecidirAsync(cenario, cenario.SegundoCurso, 2);
        IReadOnlyList<AvaliacaoVigente> avaliacoes = (await ListarAsync(cenario)).Avaliacoes;
        ConferirApurada(avaliacoes.Single(a => a.OfertaCursoId == cenario.PrimeiroCurso), 500m);
        ConferirApurada(avaliacoes.Single(a => a.OfertaCursoId == cenario.SegundoCurso), 700m);
    }

    [Fact]
    public async Task ListarAsync_DecisaoEliminadaEOutraLinhaConcorrente_RetornaConflitoSemNotas()
    {
        Cenario cenario = await PrepararAsync(300m, 700m);
        await DecidirAsync(cenario, cenario.PrimeiroCurso, 1);
        AvaliacaoVigente avaliacao = (await ListarAsync(cenario)).Avaliacoes.Single(a => a.OfertaCursoId == cenario.PrimeiroCurso);
        avaliacao.Situacao.Should().Be(SituacaoDaAvaliacao.EmConflito);
        avaliacao.Media.Should().BeNull();
        avaliacao.Areas.Should().BeEmpty();
    }

    [Theory(DisplayName = "Com todas as linhas eliminadas, cada curso sai com a linha escolhida pela banca nele ou, sem escolha, com a de maior nota")]
    [InlineData(false, 300)]
    [InlineData(true, 200)]
    public async Task ListarAsync_TodasEliminadasComOuSemDecisao_SaiApurada(bool decidida, int notaNoPrimeiroCurso)
    {
        Cenario cenario = await PrepararAsync(200m, 300m);
        if (decidida) await DecidirAsync(cenario, cenario.PrimeiroCurso, 1);
        AvaliacoesVigentesLidas lidas = await ListarAsync(cenario);
        lidas.CursosSemLinhaConcorrente.Should().HaveCount(2);
        ConferirApurada(lidas.Avaliacoes.Single(a => a.OfertaCursoId == cenario.PrimeiroCurso), notaNoPrimeiroCurso);
        ConferirApurada(lidas.Avaliacoes.Single(a => a.OfertaCursoId == cenario.SegundoCurso), 300m);
    }

    private async Task<Cenario> PrepararAsync(decimal primeiraNota, decimal segundaNota)
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid primeiro = Guid.CreateVersion7();
        Guid segundo = Guid.CreateVersion7();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture,
            new(escopo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao)
            { OfertaCursoId = primeiro, OfertaCursoSegundaOpcaoId = segundo });
        LoteDeNotasDoEnem lote = CriarLote(escopo, inscricao, [primeiro, segundo], primeiraNota, segundaNota);
        await SalvarAsync(fixture, lote);
        return new(escopo, inscricao, primeiro, segundo, lote);
    }

    private static LoteDeNotasDoEnem CriarLote(Escopo escopo, Guid inscricao, Guid[] cursos, decimal primeiraNota, decimal segundaNota)
    {
        LinhaEmConflito[] linhas = [new(1, "240000000001", Areas(primeiraNota)), new(2, "240000000002", Areas(segundaNota))];
        AvaliacaoApurada[] avaliacoes = [.. cursos.Select(c => new AvaliacaoApurada(inscricao, c, "TECNOLOGICA", SituacaoDaAvaliacao.EmConflito, null))];
        AvaliacaoDaLinhaEmConflito[] avaliadas = [.. cursos.SelectMany(c => new[]
        {
            new AvaliacaoDaLinhaEmConflito(inscricao, 1, c, "TECNOLOGICA", new(primeiraNota, 1m)),
            new AvaliacaoDaLinhaEmConflito(inscricao, 2, c, "TECNOLOGICA", new(segundaNota, 1m)),
        })];
        return LoteDeNotasDoEnem.Registrar(new(escopo.ProcessoId, escopo.EtapaId, Edicao), new("INEP_ENEM_RETORNO", "v1", Hash, Hash),
            new("conta-ficticia", null, DateTimeOffset.UnixEpoch), 2, escopo.VersaoId, new([], [], [new(inscricao, linhas)]), new(avaliacoes, avaliadas));
    }

    private async Task DecidirAsync(Cenario cenario, Guid curso, int numeroDaLinha)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid ocorrencia = cenario.Lote.Ocorrencias.Single().Id;
        Guid linha = await contexto.Set<LinhaDoConflitoDoRetorno>().Where(l => l.OcorrenciaId == ocorrencia && l.NumeroDaLinha == numeroDaLinha)
            .Select(l => l.Id).SingleAsync();
        AvaliacaoDoConflito avaliacao = await contexto.Set<AvaliacaoDoConflito>().SingleAsync(a => a.LinhaDoConflitoId == linha && a.OfertaCursoId == curso);
        contexto.Add(DecisaoDoConflitoDoInep.Registrar(avaliacao, cenario.Escopo.VersaoId, Guid.CreateVersion7(),
            TextoSensivelCifrado.Reidratar([1, 2, 3]), new("conta-ficticia", null, DateTimeOffset.UnixEpoch), null).Value!);
        await contexto.SaveChangesAsync();
    }

    private async Task<AvaliacoesVigentesLidas> ListarAsync(Cenario cenario)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ConfiguracaoPublicada configuracao = ConfiguracaoDasAvaliacoesDeTeste.ParaCursos([cenario.PrimeiroCurso, cenario.SegundoCurso], comEliminacao: true);
        var servico = new AvaliacoesVigentesDaEtapa(new AvaliacoesDaEtapaReader(contexto), new LeitorDosConflitosDoRetornoDoInep(contexto));
        return await servico.ListarAsync(configuracao, cenario.Escopo.ProcessoId, cenario.Escopo.EtapaId, [cenario.Inscricao]);
    }

    private static void ConferirApurada(AvaliacaoVigente avaliacao, decimal nota)
    {
        avaliacao.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        avaliacao.Media!.Valor.Should().Be(nota);
        avaliacao.Areas.Select(a => a.AreaCodigo).Should().Equal(AreaDoEnem.Todas);
        avaliacao.Areas.Should().OnlyContain(a => a.Nota == nota && a.Situacao == SituacaoDaProvaNoEnem.Presente);
    }
}
