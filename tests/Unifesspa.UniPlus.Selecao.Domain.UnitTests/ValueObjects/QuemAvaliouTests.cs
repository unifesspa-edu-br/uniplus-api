namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A banca não julga o recurso de quem algum integrante em exercício dela avaliou.</summary>
public sealed class QuemAvaliouTests
{
    private const int Hoje = 2;

    private readonly BancaDeTeste _banca = new();
    private readonly DesignacaoNaBanca _presidencia;
    private readonly DesignacaoNaBanca _vice;
    private readonly DesignacaoNaBanca _suplente;

    public QuemAvaliouTests()
    {
        _presidencia = _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        _vice = _banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        _banca.Titular("integrante");
        _suplente = _banca.Suplente("suplente");
    }

    [Theory(DisplayName = "Basta um titular em exercício ter avaliado, na presidência ou fora dela")]
    [InlineData("presidencia")]
    [InlineData("vice")]
    [InlineData("integrante")]
    public void TitularEmExercicio_Integra(string conta) => Integra(conta).Should().BeTrue();

    [Fact(DisplayName = "O suplente que não está substituindo ninguém não faz parte de quem julga")]
    public void SuplenteParado_NaoIntegra() => Integra("suplente").Should().BeFalse();

    [Fact(DisplayName = "Enquanto substitui, o suplente faz parte de quem julga e o titular substituído, não")]
    public void Substituicao_ContaQuemSubstitui()
    {
        _banca.Substituir(_presidencia, _suplente, de: 1, ate: 4);

        Integra("suplente").Should().BeTrue();
        Integra("presidencia").Should().BeFalse();
    }

    [Theory(DisplayName = "Fora do período da substituição vale de novo o titular")]
    [InlineData("presidencia", true)]
    [InlineData("suplente", false)]
    public void SubstituicaoEncerrada_ValeOTitular(string conta, bool integra)
    {
        _banca.Substituir(_presidencia, _suplente, de: 0, ate: 1);

        Integra(conta).Should().Be(integra);
    }

    [Fact(DisplayName = "O vice que substitui a presidência continua em exercício, mesmo com o lugar dele substituído")]
    public void ViceSubstituindoESubstituido_Integra()
    {
        _banca.Substituir(_presidencia, _vice, de: 1, ate: 4);
        _banca.Substituir(_vice, _suplente, de: 1, ate: 4);

        Integra("vice").Should().BeTrue();
        Integra("presidencia").Should().BeFalse();
    }

    [Theory(DisplayName = "A designação revogada ou ainda não iniciada não conta")]
    [InlineData("revogada")]
    [InlineData("futura")]
    public void ForaDaComposicaoVigente_NaoIntegra(string conta)
    {
        _banca.Revogar(_banca.Titular("revogada"), dia: 1);
        _banca.Titular("futura", de: Hoje + 1);

        Integra(conta).Should().BeFalse();
    }

    [Fact(DisplayName = "Quem avaliou e não é da banca não impede")]
    public void PessoaDeForaDaBanca_NaoIntegra() => Integra("outra").Should().BeFalse();

    [Fact(DisplayName = "A mesma conta em outro emissor é outra pessoa")]
    public void ContaDeOutroEmissor_NaoIntegra() =>
        QuemAvaliou.Conhecido([new PessoaDaBanca("outro", "vice")]).IntegraABanca(_banca.LugaresNoDia(Hoje)).Should().BeFalse();

    [Fact(DisplayName = "Sem avaliação a fazer, quem avaliou é conhecido e não impede ninguém")]
    public void NinguemAvaliou_ConhecidoEVazio()
    {
        QuemAvaliou quem = QuemAvaliou.Conhecido([]);

        quem.EhConhecido.Should().BeTrue();
        quem.IntegraABanca(_banca.LugaresNoDia(Hoje)).Should().BeFalse();
    }

    [Fact(DisplayName = "O desconhecido não vale como lista vazia: continua sem se saber quem avaliou")]
    public void Desconhecido_NaoEhConhecido() => QuemAvaliou.Desconhecido.EhConhecido.Should().BeFalse();

    [Fact(DisplayName = "Com registro incompleto, quem foi registrado conta e o todo continua desconhecido")]
    public void Incompleto_ContaOsRegistrados()
    {
        QuemAvaliou quem = QuemAvaliou.Incompleto([new PessoaDaBanca("emissor", "vice")]);

        quem.EhConhecido.Should().BeFalse();
        quem.IntegraABanca(_banca.LugaresNoDia(Hoje)).Should().BeTrue();
    }

    private bool Integra(string conta) =>
        QuemAvaliou.Conhecido([new PessoaDaBanca("emissor", conta)]).IntegraABanca(_banca.LugaresNoDia(Hoje));
}
