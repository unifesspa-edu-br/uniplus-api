namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Apoio;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.ApoioDoPedido;

/// <summary>
/// Depois da primeira designação, a revogação não deixa a instituição sem Representante do controlador vigente
/// (UNI-REQ-0394). Só a designação vigente da instituição reduz o papel; a designação anterior à regra de prazo é provada na integração.
/// Isabella é a Representante; Leandro, o outro beneficiário.
/// </summary>
public sealed class ContinuidadeDoRepresentanteTests
{
    [Fact(DisplayName = "A designação vigente de Representante na instituição reduz o papel quando revogada")]
    public void EDesignacaoVigente_RepresentanteAtivo() =>
        ContinuidadeDoRepresentante.EDesignacaoVigente(Designacao(), Agora).Should().BeTrue();

    [Fact(DisplayName = "A designação já revogada não reduz o papel")]
    public void EDesignacaoVigente_Revogada_NaoConta()
    {
        Concessao revogada = Designacao();
        revogada.Revogar(new AtoDoAgente(Diogo.Identidade, Agora), "Deixou a função.").IsSuccess.Should().BeTrue();

        ContinuidadeDoRepresentante.EDesignacaoVigente(revogada, Agora.AddMinutes(1)).Should().BeFalse();
    }

    [Theory(DisplayName = "A concessão de outro perfil não reduz o papel de Representante")]
    [InlineData(TipoDeGovernanca.GestorDeAcessos)]
    [InlineData(TipoDeGovernanca.GestorDeProtecaoDeDados)]
    public void EDesignacaoVigente_OutroPerfil_NaoConta(TipoDeGovernanca governanca)
    {
        Concessao outra = ConcessaoBuilder.DoPerfil(Perfil.DaCargaInicial(governanca), Catalogo).Para(Isabella.Identidade).Em(Agora).Construir();

        ContinuidadeDoRepresentante.EDesignacaoVigente(outra, Agora).Should().BeFalse();
    }

    [Theory(DisplayName = "A revogação da designação vigente só deixa sem Representante quando ninguém mais é vigente")]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void RevogacaoDeixariaSemRepresentante_PelaOutraPessoaVigente(bool haOutraPessoaVigente, bool deixaria) =>
        ContinuidadeDoRepresentante.RevogacaoDeixariaSemRepresentante(Designacao(), Agora, haOutraPessoaVigente).Should().Be(deixaria);

    [Fact(DisplayName = "A conferência recusa a concessão nula")]
    public void EDesignacaoVigente_ConcessaoNula_Lanca() =>
        FluentActions.Invoking(() => ContinuidadeDoRepresentante.EDesignacaoVigente(null!, Agora)).Should().Throw<ArgumentNullException>();

    private static Concessao Designacao() =>
        ConcessaoBuilder.DoPerfil(Representante(), Catalogo).Para(Isabella.Identidade).Em(Agora).Construir();

    private static Perfil Representante() => Perfil.DaCargaInicial(TipoDeGovernanca.RepresentanteDoControlador);
}
