namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

public sealed class AtuacaoAnteriorADecisaoTests
{
    private const int Antes = 1;
    private const int Decisao = 2;

    [Fact]
    public void Atribuir_DecisaoPosteriorAoInstanteDaAtuacao_Recusa()
    {
        JulgamentoDeTeste teste = IndividualDecidido();
        Result<AtribuicaoDoJulgamento> resultado = teste.Julgamento.Atribuir(teste.Atuacao(teste.Presidencia, Antes), teste.Integrante,
            teste.Julgamento.AtribuicaoVigente!.Id, JulgamentoDeTeste.JustificativaCifrada);
        ExigirJulgamentoConcluido(resultado);
    }

    [Fact]
    public void Assumir_DecisaoPosteriorAoInstanteDaAtuacao_Recusa()
    {
        JulgamentoDeTeste teste = IndividualDecidido();
        ExigirJulgamentoConcluido(teste.Julgamento.Assumir(teste.Atuacao(teste.Integrante, Antes)));
    }

    [Fact]
    public void Propor_DecisaoPosteriorAoInstanteDaAtuacao_Recusa()
    {
        JulgamentoDeTeste teste = ColegiadoDecidido();
        ExigirJulgamentoConcluido(teste.RegistrarProposta(Antes));
    }

    [Fact]
    public void Votar_DecisaoPosteriorAoInstanteDaAtuacao_Recusa()
    {
        JulgamentoDeTeste teste = ColegiadoDecidido();
        ExigirJulgamentoConcluido(teste.Votar(teste.Vice, SentidoDoMotivo.Favoravel, Antes));
    }

    [Fact]
    public void Encerrar_DecisaoPosteriorAoInstanteDaAtuacao_Recusa()
    {
        JulgamentoDeTeste teste = ColegiadoDecidido();
        ExigirJulgamentoConcluido(teste.Encerrar(teste.Presidencia, Antes));
    }

    [Fact]
    public void Devolver_DecisaoPosteriorAoInstanteDaAtuacao_Recusa()
    {
        JulgamentoDeTeste teste = ColegiadoDecidido();
        ExigirJulgamentoConcluido(teste.Devolver(dia: Antes));
    }

    [Fact]
    public void Decidir_DecisaoPosteriorAoInstanteDaAtuacao_Recusa()
    {
        JulgamentoDeTeste teste = ColegiadoDecidido();
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(SentidoDoMotivo.Favoravel);
        ExigirJulgamentoConcluido(teste.Decidir(teste.Pedido(motivo), [motivo], Antes));
    }

    private static JulgamentoDeTeste IndividualDecidido()
    {
        JulgamentoDeTeste teste = new(JulgamentoDeTeste.UmaSoPessoaDecide);
        teste.Assumir(teste.Presidencia).IsSuccess.Should().BeTrue();
        teste.Propor();
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(SentidoDoMotivo.Favoravel);
        teste.Decidir(teste.Pedido(motivo), [motivo], Decisao).Value!.DecididaEm.Should().Be(BancaDeTeste.Dia(Decisao));
        return teste;
    }

    private static JulgamentoDeTeste ColegiadoDecidido()
    {
        JulgamentoDeTeste teste = new();
        teste.Concluir().DecididaEm.Should().Be(BancaDeTeste.Dia(Decisao));
        return teste;
    }

    private static void ExigirJulgamentoConcluido<T>(Result<T> resultado) =>
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Contain(Codigos.JulgamentoConcluido);
}
