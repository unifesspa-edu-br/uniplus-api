namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class VigenciaDaDesignacaoNaBancaTests
{
    private static readonly DateTimeOffset Instante = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static PessoaDaBanca Pessoa() => new("emissor-de-teste", "conta-de-teste", "Pessoa de teste");

    private static DesignacaoNaBanca Nova(DateTimeOffset de, DateTimeOffset? ate) =>
        DesignacaoNaBanca.Criar(Guid.NewGuid(), Pessoa(), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, de, ate);

    private static DesignacaoNaBanca Registrada(DateTimeOffset de, DateTimeOffset? ate)
    {
        DesignacaoNaBanca designacao = Nova(de, ate);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), de.AddDays(-1));
        return designacao;
    }

    private static bool VigenteOuFutura(DesignacaoNaBanca designacao) =>
        DesignacaoNaBanca.RegistradaVigenteOuFutura(Instante).Compile()(designacao);

    private static bool Vigente(DesignacaoNaBanca designacao) =>
        DesignacaoNaBanca.VigenteNoInstante(Instante).Compile()(designacao);

    [Fact]
    public void RegistradaVigente_ConstaComoVigenteOuFutura()
    {
        DesignacaoNaBanca designacao = Registrada(Instante.AddDays(-5), Instante.AddDays(5));
        VigenteOuFutura(designacao).Should().BeTrue();
        Vigente(designacao).Should().BeTrue();
    }

    [Fact]
    public void RegistradaSemFim_ConstaComoVigenteOuFutura() =>
        VigenteOuFutura(Registrada(Instante.AddDays(-5), null)).Should().BeTrue();

    [Fact]
    public void RegistradaFutura_ConstaComoVigenteOuFutura_ENaoComoVigente()
    {
        DesignacaoNaBanca designacao = Nova(Instante.AddDays(5), Instante.AddDays(10));
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Instante.AddDays(-1));
        VigenteOuFutura(designacao).Should().BeTrue();
        Vigente(designacao).Should().BeFalse();
    }

    [Fact]
    public void RegistradaJaEncerrada_NaoConstaComoVigenteOuFutura()
    {
        DesignacaoNaBanca designacao = Registrada(Instante.AddDays(-10), Instante.AddDays(-1));
        VigenteOuFutura(designacao).Should().BeFalse();
        Vigente(designacao).Should().BeFalse();
    }

    [Fact]
    public void RegistradaQueTerminaNoInstante_NaoConstaComoVigenteOuFutura() =>
        VigenteOuFutura(Registrada(Instante.AddDays(-10), Instante)).Should().BeFalse();

    [Fact]
    public void Revogada_NaoConstaComoVigenteOuFutura()
    {
        DesignacaoNaBanca designacao = Registrada(Instante.AddDays(-5), Instante.AddDays(10));
        designacao.Revogar(Pessoa(), Instante.AddDays(-2)).IsSuccess.Should().BeTrue();
        VigenteOuFutura(designacao).Should().BeFalse();
        Vigente(designacao).Should().BeFalse();
    }

    [Fact]
    public void RevogadaDepoisDoInstante_AindaConstaComoVigenteOuFutura_ComoVigenteNoInstante()
    {
        DesignacaoNaBanca designacao = Registrada(Instante.AddDays(-5), Instante.AddDays(10));
        designacao.Revogar(Pessoa(), Instante.AddDays(2)).IsSuccess.Should().BeTrue();
        VigenteOuFutura(designacao).Should().BeTrue();
        Vigente(designacao).Should().BeTrue();
    }

    [Fact]
    public void RevogadaNoInstante_NaoConstaComoVigenteOuFutura()
    {
        DesignacaoNaBanca designacao = Registrada(Instante.AddDays(-5), Instante.AddDays(10));
        designacao.Revogar(Pessoa(), Instante).IsSuccess.Should().BeTrue();
        VigenteOuFutura(designacao).Should().BeFalse();
        Vigente(designacao).Should().BeFalse();
    }

    [Fact]
    public void DesignadaDepoisDoInstante_NaoConstaComoVigenteOuFutura()
    {
        DesignacaoNaBanca designacao = Nova(Instante.AddDays(-5), Instante.AddDays(10));
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Instante.AddDays(3));
        VigenteOuFutura(designacao).Should().BeFalse();
        Vigente(designacao).Should().BeFalse();
    }

    [Fact]
    public void DesignadaNoInstante_ConstaComoVigenteOuFutura()
    {
        DesignacaoNaBanca designacao = Nova(Instante.AddDays(-5), Instante.AddDays(10));
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Instante);
        VigenteOuFutura(designacao).Should().BeTrue();
    }

    [Fact]
    public void Rascunho_NaoConstaComoVigenteOuFutura_NemComoVigente()
    {
        DesignacaoNaBanca designacao = Nova(Instante.AddDays(-5), Instante.AddDays(5));
        VigenteOuFutura(designacao).Should().BeFalse();
        Vigente(designacao).Should().BeFalse();
    }
}
