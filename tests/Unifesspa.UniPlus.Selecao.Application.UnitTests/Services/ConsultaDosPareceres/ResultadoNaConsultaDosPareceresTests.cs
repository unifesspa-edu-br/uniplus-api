namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResultadoNaConsultaDosPareceresTests
{
    [Fact(DisplayName = "Cada curso traz a posição, a nota final, a nota sem o acréscimo e se o acréscimo foi aplicado")]
    public async Task ListarAsync_Classificada_PosicaoNotasEAcrescimo()
    {
        CursoDaInscricaoAvaliadaDto curso = await CursoNaListaAsync(0);

        (curso.Posicao, curso.NotaFinal, curso.NotaSemAcrescimo, curso.AcrescimoAplicado).Should().Be((1, 805m, 700m, true));
    }

    [Fact(DisplayName = "Cada curso traz a situação, as modalidades na ordem do edital, a vaga ocupada e o critério de desempate")]
    public async Task ListarAsync_ComVagaRemanejada_SituacaoModalidadesVagaEDesempate()
    {
        CursoDaInscricaoAvaliadaDto curso = await CursoNaListaAsync(3);

        curso.Situacao!.Codigo.Should().Be("CLASSIFICADA");
        curso.Modalidades!.Select(static modalidade => modalidade.Codigo).Should().Equal("LI_EP", "AC");
        (curso.Vaga!.ModalidadeDaVaga.Codigo, curso.Vaga.ModalidadeUtilizada.Codigo, curso.Vaga.Remanejada).Should().Be(("LB_Q", "LI_EP", true));
        curso.Desempate!.Codigo.Should().Be("DESEMPATE_MAIOR_NOTA_AREA_ENEM");
        curso.ColocacoesNaListaDeEspera.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem espera vaga traz a colocação na lista de espera de cada modalidade, na ordem do edital")]
    public async Task ListarAsync_ListaDeEspera_ColocacaoPorModalidade()
    {
        CursoDaInscricaoAvaliadaDto curso = await CursoNaListaAsync(4);

        curso.Situacao!.Codigo.Should().Be("LISTA_DE_ESPERA");
        curso.ColocacoesNaListaDeEspera!.Select(static item => (item.Modalidade.Codigo, item.Colocacao)).Should().Equal(("LI_EP", 1), ("AC", 1));
        curso.Vaga.Should().BeNull();
    }

    [Fact(DisplayName = "Quem foi eliminado traz as causas de cada edição do ENEM no curso, sem posição nem nota")]
    public async Task ListarAsync_Eliminada_CausasPorEdicao()
    {
        CursoDaInscricaoAvaliadaDto curso = await CursoNaListaAsync(CenarioDoParecerDaClassificacao.Eliminada);

        curso.Causas.Select(static causa => (causa.Edicao, causa.Causas.Count)).Should().Equal(("2024", 2), ("2025", 1));
        (curso.Situacao!.Codigo, curso.Posicao, curso.NotaFinal).Should().Be(("ELIMINADA", null, null));
    }

    [Fact(DisplayName = "Cada curso traz o número do empate sem critério nas pessoas empatadas e nenhum nas demais")]
    public async Task ListarAsync_EmpateSemCriterio_NumeroSoNasEmpatadas()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        Guid[] empatadas = [c.Parecer.Pessoas[3], c.Parecer.Pessoas[4]];
        c.Parecer.Calcular(ComEmpate(c.Parecer.Pessoas[..6], empatadas));

        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;

        itens.Where(static item => item.Cursos.Single().EmpateSemCriterio == 1).Select(static item => item.InscricaoId).Should().BeEquivalentTo(empatadas);
        itens.Where(static item => item.Cursos.Single().EmpateSemCriterio is null).Should().HaveCount(4);
    }

    [Fact(DisplayName = "As edições do ENEM, com as notas por área, vêm na consulta de uma inscrição e não na lista")]
    public async Task RelerAsync_UmaInscricao_EdicoesSoNoDetalhe()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;

        ParecerRelidoDto relido = (await c.Releitura().RelerAsync(c.PedidoDaReleitura(1), default)).Value!;

        itens.SelectMany(static item => item.Cursos).Should().OnlyContain(static curso => curso.Edicoes == null);
        IReadOnlyList<EdicaoDaPessoaNoCalculoDto> edicoes = relido.Cursos.Single().Edicoes!;
        edicoes.Select(static edicao => edicao.Edicao).Should().Equal("2024", "2025");
        edicoes.Should().OnlyContain(static edicao => edicao.NotasDasAreas.Count == 5);
    }

    [Fact(DisplayName = "A resposta escrita pela API traz o nome e tudo o que o curso mostra, na lista e na consulta de uma inscrição")]
    public async Task ListarERelerAsync_RespostaEscrita_NomeEResultadoDoCurso()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        RespostaDaApiDeTeste resposta = new();
        c.Decisoes = resposta.Decisoes;

        JsonElement item = resposta.Escrever((await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens[0]);
        JsonElement relido = resposta.Escrever((await c.Releitura().RelerAsync(c.PedidoDaReleitura(4), default)).Value!);

        item.TryGetProperty("nome", out _).Should().BeTrue();
        relido.GetProperty("nome").GetString().Should().Be(CenarioDaConsultaDosPareceres.Nome(4));
        NomesDosCampos(relido.GetProperty("cursos")[0]).Should().Contain(
            ["situacao", "modalidades", "vaga", "colocacoesNaListaDeEspera", "desempate", "edicoes"]);
        NomesDosCampos(item.GetProperty("cursos")[0]).Should().Contain("situacao").And.NotContain("edicoes");
    }

    private static ClassificacaoConcluida ComEmpate(Guid[] inscricoes, Guid[] empatadas)
    {
        ClassificacaoConcluida concluida = ResultadosDaClassificacaoDeTeste.Concluida(inscricoes);
        ClassificacaoDaOferta oferta = concluida.Ofertas.Single();
        return new([oferta with { Participacoes = [.. oferta.Participacoes.Select(participacao => empatadas.Contains(participacao.InscricaoId)
            ? participacao with { Posicao = participacao.Posicao! with { EmpateSemCriterio = 1 } }
            : participacao)] }], concluida.ListasDeEspera);
    }

    private static IEnumerable<string> NomesDosCampos(JsonElement objeto) => objeto.EnumerateObject().Select(static campo => campo.Name);

    [Fact(DisplayName = "As respostas, convertidas em texto, mostram só o identificador")]
    public async Task ToString_RespostasDaConsulta_SemDadoPessoal()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();
        InscricaoComParecerDto item = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens
            .Single(linha => linha.InscricaoId == c.Parecer.Pessoas[CenarioDoParecerDaClassificacao.Eliminada]);

        ParecerRelidoDto relido = (await c.Releitura().RelerAsync(c.PedidoDaReleitura(CenarioDoParecerDaClassificacao.Eliminada), default)).Value!;

        item.ToString().Should().Be($"InscricaoComParecerDto {item.InscricaoId}");
        relido.ToString().Should().Be($"ParecerRelidoDto {relido.InscricaoId}");
        item.Parecer!.ToString().Should().Be($"ParecerDaInscricaoAvaliadaDto {item.Parecer.Id}");
        relido.Cursos.Single().ToString().Should().Be("CursoDaInscricaoAvaliadaDto 1");
    }

    [Fact(DisplayName = "Cada curso traz o identificador com que se aponta um erro nele")]
    public async Task ListarAsync_Curso_TrazOIdentificador()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();

        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;

        itens.SelectMany(static item => item.Cursos).Select(static curso => curso.OfertaCursoOrigemId).Distinct()
            .Should().Equal(c.Parecer.Calculo.Ofertas.Single().OfertaCursoOrigemId);
    }

    private static async Task<CursoDaInscricaoAvaliadaDto> CursoNaListaAsync(int pessoa)
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;
        return itens.Single(item => item.InscricaoId == c.Parecer.Pessoas[pessoa]).Cursos.Single();
    }
}
