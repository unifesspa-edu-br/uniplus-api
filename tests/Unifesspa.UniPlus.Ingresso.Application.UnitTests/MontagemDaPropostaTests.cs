namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

using static CenarioDaProposta;

public sealed class MontagemDaPropostaTests
{
    private readonly CenarioDaProposta _cenario = new();

    [Fact(DisplayName = "Os cursos vêm por código da oferta, com as vagas do resultado, e os convocados pela ordem de preenchimento")]
    public async Task Montar_ResultadoPublicado_OrdenaCursosEConvocados()
    {
        PropostaDaChamada proposta = (await MontarAsync()).Value!;

        proposta.Cursos.Select(curso => (curso.OfertaCursoId, curso.VagasOfertadas, curso.VagasSemCandidato))
            .Should().Equal((Engenharia, 30, 29), (Medicina, 40, 38));
        proposta.Cursos[1].Convocados.Select(convocado => (convocado.InscricaoId, convocado.Posicao))
            .Should().Equal((PrimeiraInscricao, 1), (SegundaInscricao, 2));
        proposta.Cursos.SelectMany(curso => curso.Convocados).Should().OnlyContain(convocado => convocado.Tipo == TipoDaConvocacao.Vaga);
        proposta.TotalDeConvocados.Should().Be(3);
        proposta.VersaoConfiguracaoId.Should().Be(_cenario.Versao);
    }

    [Fact(DisplayName = "O grupo é a modalidade pela qual a pessoa ocupou a vaga, ainda que a vaga seja de outra")]
    public async Task Montar_VagaRemanejada_AgrupaPelaModalidadeUtilizada()
    {
        PropostaDaChamada proposta = (await MontarAsync()).Value!;

        proposta.Cursos[1].Convocados.Select(convocado => convocado.Grupo.Modalidade.Codigo).Should().Equal("AC", "LB_PPI");
    }

    [Fact(DisplayName = "O curso sem classificado continua na proposta, sem convocados")]
    public async Task Montar_CursoSemClassificado_ApareceVazio()
    {
        _cenario.ComResultado(Classificacao() with
        {
            ClassificadosNasVagas = [Classificado(PrimeiraInscricao, Medicina, "AC", 1)],
        });

        PropostaDaChamada proposta = (await MontarAsync()).Value!;

        proposta.Cursos.Select(curso => (curso.OfertaCursoId, curso.Convocados.Count))
            .Should().Equal((Engenharia, 0), (Medicina, 1));
    }

    [Fact(DisplayName = "A fase sem chamadas e o número inválido saem juntos, sem ler o resultado nem a reserva")]
    public async Task Montar_FaseSemChamadasENumeroInvalido_NaoLeOResultado()
    {
        Result<PropostaDaChamada> proposta = await MontarAsync(numero: 0, organizadaEmChamadas: false);

        Codigos(proposta).Should().Equal(ChamadaErrorCodes.FaseSemChamadas, ChamadaErrorCodes.NumeroInvalido);
        _cenario.Classificacoes.ReceivedCalls().Should().BeEmpty();
        _cenario.Fases.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "O número inválido soma-se ao que falta no resultado, sem perguntar pela reserva")]
    [InlineData(SituacaoDoDefinitivo.SemDefinitivo, ChamadaErrorCodes.ClassificacaoNaoPublicada)]
    [InlineData(SituacaoDoDefinitivo.SemCalculo, ChamadaErrorCodes.ClassificacaoSemCalculo)]
    public async Task Montar_NumeroInvalidoSemResultado_SomaAsDuas(SituacaoDoDefinitivo situacao, string esperado)
    {
        _cenario.SemResultado(situacao);

        Result<PropostaDaChamada> proposta = await MontarAsync(numero: 0);

        Codigos(proposta).Should().Equal(ChamadaErrorCodes.NumeroInvalido, esperado);
        _cenario.Fases.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A chamada posterior à primeira depende da lista de espera, e a recusa soma-se à do resultado")]
    public async Task Montar_SegundaChamadaSemResultado_SomaNaOrdem()
    {
        _cenario.SemResultado(SituacaoDoDefinitivo.SemDefinitivo);

        Result<PropostaDaChamada> proposta = await MontarAsync(numero: 2);

        Codigos(proposta).Should().Equal(
            ChamadaErrorCodes.ClassificacaoNaoPublicada, ChamadaErrorCodes.ListaDeEsperaIndisponivel);
    }

    [Fact(DisplayName = "A primeira chamada com cadastro de reserva é recusada, mesmo antes de haver resultado")]
    public async Task Montar_ComReservaSemResultado_SomaNaOrdem()
    {
        _cenario.ComReserva(2);
        _cenario.SemResultado(SituacaoDoDefinitivo.SemDefinitivo);

        Result<PropostaDaChamada> proposta = await MontarAsync();

        Codigos(proposta).Should().Equal(
            ChamadaErrorCodes.ClassificacaoNaoPublicada, ChamadaErrorCodes.ListaDeEsperaIndisponivel);
    }

    [Fact(DisplayName = "A reserva configurada recusa a proposta em vez de convocar menos gente")]
    public async Task Montar_ComReservaEResultado_RecusaSemCitarPessoa()
    {
        _cenario.ComReserva(1);

        Result<PropostaDaChamada> proposta = await MontarAsync();

        Codigos(proposta).Should().Equal(ChamadaErrorCodes.ListaDeEsperaIndisponivel);
        proposta.Error!.Message.Should().NotContain("LB_PPI").And.NotContain(PrimeiraInscricao.ToString());
    }

    [Fact(DisplayName = "O resultado que não classificou ninguém nas vagas não tem lista")]
    public async Task Montar_SemClassificados_ListaVazia()
    {
        _cenario.ComResultado(Classificacao() with { ClassificadosNasVagas = [] });

        Result<PropostaDaChamada> proposta = await MontarAsync();

        Codigos(proposta).Should().Equal(ChamadaErrorCodes.ListaVazia);
    }

    [Theory(DisplayName = "Curso ou modalidade que o resultado traz e a versão não tem é erro de programa")]
    [InlineData(true, "AC")]
    [InlineData(false, "MODALIDADE_DESCONHECIDA")]
    public async Task Montar_ResultadoForaDaVersao_Lanca(bool cursoDesconhecido, string modalidade)
    {
        Guid curso = cursoDesconhecido ? Guid.CreateVersion7() : Medicina;
        _cenario.ComResultado(new ClassificacaoDefinitiva(
            Guid.CreateVersion7(), [Classificado(PrimeiraInscricao, curso, modalidade, 1)], [new VagasDoCurso(curso, 1, 0)]));

        await FluentActions.Awaiting(() => MontarAsync()).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "Classificado em curso sem vagas no resultado é erro de programa, e não some da lista")]
    public async Task Montar_ClassificadoSemVagasDoCurso_Lanca()
    {
        _cenario.ComResultado(Classificacao() with { Vagas = [new VagasDoCurso(Medicina, 40, 38)] });

        await FluentActions.Awaiting(() => MontarAsync()).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "A representação em texto de quem tem vaga não traz nota, acréscimo nem modalidade")]
    public async Task ToString_Classificado_SoOTipo()
    {
        PropostaDaChamada proposta = (await MontarAsync()).Value!;

        ClassificadoParaAVaga classificado = Classificacao().ClassificadosNasVagas[0];
        classificado.ToString().Should().Be(nameof(ClassificadoParaAVaga));
        classificado.Desempenho.ToString().Should().Be(nameof(DesempenhoDoClassificado));
        proposta.Cursos[1].Convocados[0].ToString().Should().Be(nameof(ConvocadoNaProposta));
    }

    private static IEnumerable<string> Codigos(Result<PropostaDaChamada> proposta) =>
        proposta.Errors.Select(recusa => recusa.Error.Code);

    private Task<Result<PropostaDaChamada>> MontarAsync(int numero = 1, bool organizadaEmChamadas = true) =>
        new MontagemDaProposta(_cenario.Fases, _cenario.Classificacoes).MontarAsync(
            new PedidoDaProposta(Processo, Fase, numero), FaseLida(_cenario.Versao, organizadaEmChamadas), Agora,
            CancellationToken.None);
}
