namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static CenarioDosResultados;

public sealed class ConsultaDosResultadosTests
{
    private const string FaseDoResultado = "RESULTADO_FINAL";

    [Fact(DisplayName = "Antes da primeira publicação a lista vem vazia")]
    public async Task Consultar_SemPublicacao_ListaVazia()
    {
        CenarioDosResultados cenario = new();

        (await cenario.Consultar()).Value.Should().BeEmpty();

        cenario.Calculo.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A inscrição em rascunho não vê resultado, mesmo com o resultado publicado")]
    public async Task Consultar_Rascunho_ListaVazia()
    {
        CenarioDosResultados cenario = new(enviada: false);
        cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);

        (await cenario.Consultar()).Value.Should().BeEmpty();

        cenario.Calculo.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A conta que não é a dona da inscrição é recusada antes de o cálculo ser lido")]
    public async Task Consultar_OutraConta_NaoLeOCalculo()
    {
        CenarioDosResultados cenario = new();
        cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);
        cenario.EntrarComOutraConta();

        (await cenario.Consultar()).IsFailure.Should().BeTrue();

        cenario.Calculo.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem cálculo ligado à publicação, não se informa se a inscrição participou, e não há curso nem parecer")]
    public async Task Consultar_SemCalculoLigado_ParticipacaoNula()
    {
        CenarioDosResultados cenario = new();
        cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);

        ResultadoDaInscricaoDto resultado = (await cenario.Consultar()).Value!.Should().ContainSingle().Subject;

        resultado.Participou.Should().BeNull();
        resultado.Cursos.Should().BeEmpty();
        resultado.Parecer.Should().BeNull();
    }

    [Fact(DisplayName = "A inscrição que ficou fora do cálculo não participou, e não há curso nem parecer")]
    public async Task Consultar_ForaDoCalculo_NaoParticipou()
    {
        CenarioDosResultados cenario = new();
        cenario.CalculoDiz(cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm), []);

        ResultadoDaInscricaoDto resultado = (await cenario.Consultar()).Value!.Should().ContainSingle().Subject;

        resultado.Participou.Should().BeFalse();
        resultado.Cursos.Should().BeEmpty();
        resultado.Parecer.Should().BeNull();
        resultado.Responsavel!.Unidade.Sigla.Should().Be("CEPS");
    }

    [Fact(DisplayName = "O resultado preliminar traz a participação, a situação no curso e o prazo de recurso")]
    public async Task Consultar_Preliminar_SituacaoEPrazo()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);
        PrazoDeRecurso prazo = cenario.AbrirPrazo(ato);
        cenario.CalculoDiz(ato, SituacaoNoCurso.ListaDeEspera);

        ResultadoDaInscricaoDto resultado = (await cenario.Consultar()).Value!.Should().ContainSingle().Subject;

        (resultado.Publicacao.AtoId, resultado.Publicacao.TipoCodigo, resultado.Publicacao.Ciclo, resultado.Publicacao.PublicadoEm, resultado.Publicacao.Papel.Codigo)
            .Should().Be((ato.Id, Classificacao, 1, PublicadoEm, "PRELIMINAR"));
        resultado.Participou.Should().BeTrue();
        resultado.Cursos.Should().ContainSingle().Which.Situacao.Codigo.Should().Be("LISTA_DE_ESPERA");
        resultado.PrazoDeRecurso.Should().Be(new PrazoDeRecursoDoResultadoDto(prazo.Id, new(prazo.InicioDaAdmissao, prazo.InicioDaContagem, prazo.FimExclusivo)));
    }

    [Fact(DisplayName = "O definitivo vem antes do preliminar e não tem prazo de recurso")]
    public async Task Consultar_PreliminarEDefinitivo_DefinitivoPrimeiro()
    {
        CenarioDosResultados cenario = new();
        cenario.AbrirPrazo(cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm));
        cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Definitivo, PublicadoEm.AddDays(5));

        IReadOnlyList<ResultadoDaInscricaoDto> resultados = (await cenario.Consultar()).Value!;

        resultados.Select(static r => r.Publicacao.Papel.Codigo).Should().Equal("DEFINITIVO", "PRELIMINAR");
        resultados[0].PrazoDeRecurso.Should().BeNull();
        resultados[1].PrazoDeRecurso.Should().NotBeNull();
    }

    [Fact(DisplayName = "A correção muda o ato e o cálculo lido; a data e o prazo continuam os da publicação original")]
    public async Task Consultar_Correcao_UltimoAtoComDataEPrazoDoOriginal()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso original = cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);
        PrazoDeRecurso prazo = cenario.AbrirPrazo(original);
        AtoDoProcesso correcao = cenario.Corrigir(original, PublicadoEm.AddHours(3));
        cenario.CalculoDiz(original, SituacaoNoCurso.Eliminada);
        cenario.CalculoDiz(correcao, SituacaoNoCurso.Classificada);

        ResultadoDaInscricaoDto resultado = (await cenario.Consultar()).Value!.Should().ContainSingle().Subject;

        (resultado.Publicacao.AtoId, resultado.Publicacao.PublicadoEm, resultado.Cursos[0].Situacao.Codigo, resultado.PrazoDeRecurso!.PrazoDeRecursoId)
            .Should().Be((correcao.Id, PublicadoEm, "CLASSIFICADA", prazo.Id));
    }

    [Fact(DisplayName = "Cada ciclo é uma entrada, lida com a configuração que vigorava na publicação")]
    public async Task Consultar_DoisCiclos_DuasEntradas()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso primeiro = cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);
        cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm.AddDays(10), substituido: primeiro);

        IReadOnlyList<ResultadoDaInscricaoDto> resultados = (await cenario.Consultar()).Value!;

        resultados.Select(static r => r.Publicacao.Ciclo).Should().Equal(2, 1);
        await cenario.Processos.Received(1).ObterVersaoVigenteAsync(cenario.ProcessoId, PublicadoEm, Arg.Any<CancellationToken>());
        await cenario.Processos.Received(1).ObterVersaoVigenteAsync(cenario.ProcessoId, PublicadoEm.AddDays(10), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A retificação que tira a decisão de classificação depois da publicação não faz o resultado sumir")]
    public async Task Consultar_DeixouDeDecidirDepois_ContinuaComOsDadosDaPublicacao()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);
        cenario.CalculoDiz(ato, SituacaoNoCurso.ListaDeEspera);
        cenario.RetificarDepoisDaPublicacao(cenario.Versao, cenario.NovaVersao(static c => EditalAjustadoNoTeste.SemDecisaoDeClassificacao(
            EditalAjustadoNoTeste.ComUnidadeRenomeada(c, FaseDoResultado), FaseDoResultado)));

        ResultadoDaInscricaoDto resultado = (await cenario.Consultar()).Value!.Should().ContainSingle().Subject;

        (resultado.Publicacao.AtoId, resultado.Cursos[0].Situacao.Codigo, resultado.Responsavel!.Unidade.Sigla)
            .Should().Be((ato.Id, "LISTA_DE_ESPERA", "CEPS"));
    }

    [Fact(DisplayName = "A retificação que passa a decidir a classificação depois da publicação não faz o resultado aparecer")]
    public async Task Consultar_PassouADecidirDepois_NaoAparece()
    {
        CenarioDosResultados cenario = new();
        cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);
        cenario.RetificarDepoisDaPublicacao(
            cenario.NovaVersao(static c => EditalAjustadoNoTeste.SemDecisaoDeClassificacao(c, FaseDoResultado)), cenario.Versao);

        (await cenario.Consultar()).Value.Should().BeEmpty();

        cenario.Calculo.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A publicação de item que não decide a classificação não aparece")]
    public async Task Consultar_ItemQueNaoDecide_NaoAparece()
    {
        CenarioDosResultados cenario = new();
        cenario.Publicar(Homologacao, PapelDaPublicacaoPrevista.Definitivo, PublicadoEm.AddDays(-7));

        Result<IReadOnlyList<ResultadoDaInscricaoDto>> resposta = await cenario.Consultar();

        resposta.Value.Should().BeEmpty();
        cenario.Calculo.ReceivedCalls().Should().BeEmpty();
    }
}
