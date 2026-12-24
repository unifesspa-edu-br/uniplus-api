namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Trait("Category", "Integration")]
public sealed class LeitorDoCalculoDasInscricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Traz todas as opções, edições, eliminações, vaga e colocações das inscrições pedidas, e nada das outras")]
    public async Task Ler_ParteDasInscricoes_TrazTudoDelasENadaDasOutras()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverAsync(contexto, 8);
        CalculoDaClassificacao gravado = await cenario.GravarAsync(contexto, ComDuasOpcoes(inscricoes));
        Guid[] pedidas = [inscricoes[1], inscricoes[4], inscricoes[5], inscricoes[7]];

        CalculoDaClassificacao lido = (await LerAsync(cenario.ProcessoId, gravado.Id, pedidas))!;

        lido.Inscricoes.Select(static inscricao => inscricao.InscricaoId).Should().BeEquivalentTo(pedidas);
        Participacoes(lido, pedidas).Should().BeEquivalentTo(Participacoes(gravado, pedidas)).And.HaveCount(8);
        lido.Ofertas.SelectMany(static oferta => oferta.Participacoes).Should().OnlyContain(participacao => pedidas.Contains(participacao.InscricaoId));
        foreach (Guid pedida in pedidas)
            SituacaoDaPessoaNoCalculo.DasPessoas(lido, [pedida]).Single().Causas.Should().BeEquivalentTo(SituacaoDaPessoaNoCalculo.DasPessoas(gravado, [pedida]).Single().Causas);
    }

    [Fact(DisplayName = "A lista da banca traz de quem foi eliminado as causas que o cálculo dá, somadas as duas opções, e nenhuma dos demais")]
    public async Task Listar_TodasAsInscricoes_TrazAsCausasSoDeQuemFoiEliminado()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverAsync(contexto, 8);
        CalculoDaClassificacao gravado = await cenario.GravarAsync(contexto, ComDuasOpcoes(inscricoes));
        await using UniPlusDbContext leitura = fixture.CreateDbContext();

        IReadOnlyList<InscricaoComCausas> lidas = await new LeitorDasInscricoesNoCalculo(leitura).ListarAsync(gravado.Id);

        lidas.Select(static lida => lida.Inscricao.InscricaoId).Should().BeEquivalentTo(inscricoes);
        lidas.Should().Contain(static lida => lida.Causas.Count > 0).And.Contain(static lida => lida.Causas.Count == 0);
        foreach (InscricaoComCausas lida in lidas)
            lida.Causas.Should().BeEquivalentTo(CausasSeEliminada(gravado, lida.Inscricao.InscricaoId));
    }

    private static IEnumerable<CausaDaEliminacao> CausasSeEliminada(CalculoDaClassificacao calculo, Guid inscricao)
    {
        SituacaoDaPessoaNoCalculo situacao = SituacaoDaPessoaNoCalculo.DasPessoas(calculo, [inscricao]).Single();
        return situacao.Sentido == SentidoDoMotivo.Desfavoravel ? situacao.Causas : [];
    }

    [Fact(DisplayName = "Traz todas as ofertas com as vagas, mesmo sem inscrição pedida, e diz o que faltou calcular")]
    public async Task Ler_CalculoInterrompidoSemInscricoes_TrazAsVagas()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverAsync(contexto, ResultadosDaClassificacaoDeTeste.InscricoesDaInterrompida);
        CalculoDaClassificacao gravado = await cenario.GravarAsync(contexto, ResultadosDaClassificacaoDeTeste.Interrompida(inscricoes));

        CalculoDaClassificacao lido = (await LerAsync(cenario.ProcessoId, gravado.Id, []))!;

        lido.Ofertas.Should().HaveCount(2);
        lido.Inscricoes.Should().BeEmpty();
        lido.RecusaPorNaoTerChegadoAoFim()!.Message.Should().Be("Há 1 curso(s) com empate sem decisão na última vaga e 1 vaga(s) não calculada(s).");
    }

    [Fact(DisplayName = "O cálculo de outro processo não é lido")]
    public async Task Ler_CalculoDeOutroProcesso_DevolveNulo()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CalculoDaClassificacao gravado = await cenario.GravarConcluidoAsync(contexto);

        (await LerAsync(Guid.NewGuid(), gravado.Id, [])).Should().BeNull();
        (await LerAsync(cenario.ProcessoId, Guid.NewGuid(), [])).Should().BeNull();
    }

    // A segunda opção repete a primeira em outro curso, sem vaga nenhuma, com a eliminação só pela Redação para quem foi eliminado.
    private static ClassificacaoConcluida ComDuasOpcoes(Guid[] inscricoes)
    {
        ClassificacaoConcluida primeira = ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(inscricoes);
        ClassificacaoDaOferta segunda = primeira.Ofertas.Single() with
        {
            OfertaCursoOrigemId = Guid.CreateVersion7(),
            Participacoes = [.. ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(inscricoes, soPelaRedacao: 2).Ofertas.Single().Participacoes
                .Select(static participacao => participacao with { NumeroDaOpcao = 2, Modalidades = ["AC"] })],
            Vagas = [new("AC", 1, 0, 1, 0, 0, null)],
            Preenchidas = [],
        };
        return new([.. primeira.Ofertas, segunda], [.. primeira.ListasDeEspera, new ListaDeEsperaMontada(segunda.OfertaCursoOrigemId, [])]);
    }

    private static IEnumerable<object> Participacoes(CalculoDaClassificacao calculo, Guid[] inscricoes) => calculo.Ofertas
        .SelectMany(static oferta => oferta.Participacoes).Where(participacao => inscricoes.Contains(participacao.InscricaoId))
        .Select(static participacao => new
        {
            participacao.OfertaCursoOrigemId,
            participacao.InscricaoId,
            Vaga = participacao.Vaga?.ModalidadeUtilizada,
            Colocacoes = participacao.Colocacoes.Select(static item => new { item.Modalidade, item.Colocacao }).ToArray(),
            Edicoes = participacao.Edicoes.Select(static edicao => new
            {
                edicao.EdicaoCodigo,
                edicao.Situacao,
                Eliminacoes = edicao.Eliminacoes.Select(static eliminacao => eliminacao.PosicaoDaRegra).ToArray(),
            }).ToArray(),
        });

    private async Task<CalculoDaClassificacao?> LerAsync(Guid processoId, Guid calculoId, Guid[] inscricoes)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await new LeitorDoCalculoDasInscricoes(contexto).LerAsync(processoId, calculoId, inscricoes);
    }
}
