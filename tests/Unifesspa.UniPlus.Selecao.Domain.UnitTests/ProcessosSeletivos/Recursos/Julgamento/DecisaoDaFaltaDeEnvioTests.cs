namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

public sealed class DecisaoDaFaltaDeEnvioTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decidir_NegativaSemMotivo_GravaOMotivoDaFalta(bool individual)
    {
        JulgamentoDeTeste teste = Preparar(individual);
        MotivoDeDecisaoDoProcesso motivo = Falta(teste, "FALTA");
        Result<DecisaoDeRecurso> resultado = Decidir(teste, teste.Pedido(null) with { Sentido = Desfavoravel }, [motivo]);
        resultado.Value!.MotivoId.Should().Be(motivo.MotivoDeDecisaoOrigemId);
        resultado.Value.Sentido.Should().Be(Desfavoravel);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    [InlineData(false, 2)]
    public void Decidir_SemMotivoUnico_RecusaSemGravar(bool individual, int quantidade)
    {
        JulgamentoDeTeste teste = Preparar(individual);
        MotivoDeDecisaoDoProcesso[] motivos = quantidade == 0 ? [] : [Falta(teste, "A"), Falta(teste, "B")];
        Result<DecisaoDeRecurso> resultado = Decidir(teste, teste.Pedido(null) with { Sentido = Desfavoravel }, motivos);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.MotivoDeFaltaDeEnvioIndisponivel);
        teste.Julgamento.Decisao.Should().BeNull();
    }

    [Fact]
    public void Decidir_SentidoInvalido_RecusaNoCampoSentido()
    {
        JulgamentoDeTeste teste = Preparar(true);
        Result<DecisaoDeRecurso> resultado = Decidir(teste, teste.Pedido(null) with { Sentido = (SentidoDoMotivo)(-1) }, [Falta(teste, "FALTA")]);
        resultado.Errors.Should().Contain(erro => erro.Field == "sentido" && erro.Error.Code == VotacaoDaBancaErrors.SentidoInvalido().Code);
        teste.Julgamento.Decisao.Should().BeNull();
    }

    [Fact]
    public void Decidir_SemMotivoNemSentido_RecusaSemGravar()
    {
        JulgamentoDeTeste teste = Preparar(true);
        Result<DecisaoDeRecurso> resultado = Decidir(teste, teste.Pedido(null), [Falta(teste, "FALTA")]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado);
        teste.Julgamento.Decisao.Should().BeNull();
    }

    [Fact]
    public void Decidir_VotoDesfavoravelSemSentidoNoPedido_RecusaSemGravar()
    {
        JulgamentoDeTeste teste = Preparar(false);
        Result<DecisaoDeRecurso> resultado = Decidir(teste, teste.Pedido(null), [Falta(teste, "FALTA")]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado);
        teste.Julgamento.Decisao.Should().BeNull();
    }

    [Fact]
    public void Decidir_SentidoFavoravelSemMotivo_RecusaSemGravar()
    {
        JulgamentoDeTeste teste = Preparar(true);
        Result<DecisaoDeRecurso> resultado = Decidir(teste, teste.Pedido(null) with { Sentido = Favoravel }, [Falta(teste, "FALTA")]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.MotivoNaoInformado);
        teste.Julgamento.Decisao.Should().BeNull();
    }

    [Fact]
    public void Decidir_MotivoDesfavoravelEscolhidoNaFaltaDeEnvio_Recusa()
    {
        JulgamentoDeTeste teste = Preparar(true);
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Desfavoravel);
        Result<DecisaoDeRecurso> resultado = Decidir(teste, teste.Pedido(motivo), [motivo]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.MotivoNaoAceito);
        teste.Julgamento.Decisao.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decidir_SentidoContrarioAoMotivo_Recusa(bool individual)
    {
        JulgamentoDeTeste teste = Preparar(individual);
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Favoravel);
        Result<DecisaoDeRecurso> resultado = Decidir(teste, teste.Pedido(motivo) with { Sentido = Desfavoravel }, [motivo]);
        resultado.IsFailure.Should().BeTrue();
        teste.Julgamento.Decisao.Should().BeNull();
    }

    private static JulgamentoDeTeste Preparar(bool individual)
    {
        JulgamentoDeTeste teste = new(individual ? JulgamentoDeTeste.UmaSoPessoaDecide : null);
        if (individual) { teste.Assumir(teste.Presidencia).IsSuccess.Should().BeTrue(); }
        teste.Propor();
        if (!individual) { teste.EncerrarVotacao(Desfavoravel); }
        return teste;
    }

    private static Result<DecisaoDeRecurso> Decidir(JulgamentoDeTeste teste, PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos) =>
        teste.Julgamento.Decidir(teste.Atuacao(teste.Presidencia, 2), pedido, new(motivos, true), JulgamentoDeTeste.JustificativaCifrada);

    private static MotivoDeDecisaoDoProcesso Falta(JulgamentoDeTeste teste, string codigo)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new CamposDoMotivo(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), codigo, $"Motivo {codigo}", "SEM_ENVIO", Desfavoravel)).Value!;
        return MotivoDeDecisaoDoProcesso.Copiar(teste.Julgamento.ProcessoSeletivoId, teste.Julgamento.Contestada.Lugar, origem, 1, null);
    }
}
