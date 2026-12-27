namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;

public sealed class ResultadoContestadoDaClassificacaoTests
{
    private const int Eliminada = CenarioDoParecerDaClassificacao.Eliminada;

    [Fact(DisplayName = "No recurso contra a classificação, quem foi eliminado aparece com as causas por edição e o parecer sobre o cálculo")]
    public async Task Montagem_Eliminada_CursoEParecer()
    {
        CenarioDaClassificacaoContestada c = await CenarioDaClassificacaoContestada.CriarAsync();

        ResultadoContestadoParaABancaDto contestado = await c.ContestadoAsync(Eliminada);

        (contestado.Situacao.Codigo, contestado.Motivo!.Codigo, contestado.Justificativa)
            .Should().Be(("PARECER", "MOTIVO_1", CenarioDoParecerDaClassificacao.Texto));
        contestado.Resultado.Should().BeNull();
        contestado.ItensDoEdital.Should().Equal("4.2");
        contestado.Documentos.Should().BeEmpty();
        CursoDaInscricaoAvaliadaDto curso = contestado.Cursos!.Should().ContainSingle().Subject;
        (curso.Eliminada, curso.Posicao, curso.NotaFinal).Should().Be((true, null, null));
        curso.Causas.Select(static causa => (causa.Edicao, causa.Causas.Count)).Should().Equal(("2024", 2), ("2025", 1));
    }

    [Fact(DisplayName = "Do cálculo publicado, só a inscrição de quem recorreu é pedida e mostrada, com as edições do ENEM")]
    public async Task Montagem_Classificada_SoAInscricaoDeQuemRecorreu()
    {
        CenarioDaClassificacaoContestada c = await CenarioDaClassificacaoContestada.CriarAsync();

        ResultadoContestadoParaABancaDto contestado = await c.ContestadoAsync(1);

        CursoDaInscricaoAvaliadaDto curso = contestado.Cursos!.Should().ContainSingle().Subject;
        (curso.Opcao, curso.Posicao, curso.NotaFinal).Should().Be((1, 2, 800m));
        curso.Edicoes!.Select(static edicao => edicao.Edicao).Should().Equal("2024", "2025");
        await c.Banca.Calculos.Received(1).LerAsync(c.Banca.ProcessoId, c.Banca.Calculo.Id,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == c.Banca.Pessoas[1]), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A resposta escrita pela API traz a situação, as modalidades, a vaga, o desempate e as edições do curso")]
    public async Task Montagem_RespostaEscrita_TrazOQueOCursoMostra()
    {
        CenarioDaClassificacaoContestada c = await CenarioDaClassificacaoContestada.CriarAsync();

        JsonElement escrito = c.Resposta.Escrever(await c.ContestadoAsync(3));

        escrito.GetProperty("cursos")[0].EnumerateObject().Select(static campo => campo.Name).Should().Contain(
            ["situacao", "modalidades", "vaga", "colocacoesNaListaDeEspera", "desempate", "edicoes"]);
    }

    [Fact(DisplayName = "A resposta não traz quem calculou nem quem deu o parecer")]
    public async Task Montagem_RespostaEscrita_SemAutoria()
    {
        CenarioDaClassificacaoContestada c = await CenarioDaClassificacaoContestada.CriarAsync();

        string escrito = c.Resposta.Escrever(await c.ContestadoAsync(Eliminada)).GetRawText();

        escrito.Should().Contain(CenarioDoParecerDaClassificacao.Texto)
            .And.NotContain("Servidora de Teste").And.NotContain("conta-ficticia").And.NotContain("outra-conta");
    }

    [Fact(DisplayName = "O parecer dado sobre outro cálculo não acompanha o resultado publicado, que sai como sem parecer")]
    public async Task Montagem_ParecerDeOutroCalculo_FicaDeFora()
    {
        CenarioDaClassificacaoContestada c = await CenarioDaClassificacaoContestada.CriarAsync();

        ResultadoContestadoParaABancaDto contestado = await c.ContestadoAsync(0);

        (contestado.Situacao.Codigo, contestado.Motivo, contestado.Justificativa).Should().Be(("SEM_PARECER", null, null));
        contestado.ItensDoEdital.Should().BeEmpty();
        contestado.Cursos.Should().ContainSingle();
    }

    [Theory(DisplayName = "Sem cálculo publicado pelo ato, ou com a inscrição fora dele, responde sem curso nem parecer e não decifra nada")]
    [InlineData(false, Eliminada)]
    [InlineData(true, CenarioDoParecerDaClassificacao.ForaDoCalculo)]
    public async Task Montagem_SemCalculoDaInscricao(bool comCalculoPublicado, int pessoa)
    {
        CenarioDaClassificacaoContestada c = await CenarioDaClassificacaoContestada.CriarAsync(comCalculoPublicado);

        ResultadoContestadoParaABancaDto contestado = await c.ContestadoAsync(pessoa);

        (contestado.Situacao.Codigo, contestado.Motivo, contestado.Justificativa).Should().Be(("SEM_CALCULO", null, null));
        contestado.Cursos.Should().BeNull();
        contestado.ItensDoEdital.Should().BeEmpty();
        await c.Banca.Pareceres.DidNotReceiveWithAnyArgs().ObterVigentesAsync(default!, default!, default);
        await c.Banca.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }
}
