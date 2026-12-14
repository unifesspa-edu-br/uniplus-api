namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DesignacaoNaBancaOperacaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static PessoaDaBanca Pessoa() => new("emissor-de-teste", "conta-de-teste", "Pessoa de teste");
    private static DesignacaoNaBanca Criar(TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular, DateTimeOffset? fim = null) =>
        DesignacaoNaBanca.Criar(Guid.NewGuid(), Pessoa(), titularidade, FuncaoNaBanca.Integrante, Inicio, fim);
    private static void Designar(DesignacaoNaBanca designacao) => designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Inicio);

    [Fact]
    public void Designar_DuasLinhasNoMesmoAto_RegistraMesmoInstante()
    {
        DesignacaoNaBanca primeira = Criar();
        DesignacaoNaBanca segunda = Criar();
        Guid portaria = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        primeira.Designar(portaria, versao, Pessoa(), Inicio);
        segunda.Designar(portaria, versao, Pessoa(), Inicio);
        primeira.DesignadaEm.Should().Be(Inicio);
        segunda.DesignadaEm.Should().Be(primeira.DesignadaEm);
    }

    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public void AlterarFuncao_EmMontagem_AtualizaFuncao(FuncaoNaBanca nova)
    {
        DesignacaoNaBanca designacao = Criar();
        designacao.AlterarFuncao(nova);
        designacao.FuncaoNaBanca.Should().Be(nova);
    }

    [Fact]
    public void AlterarFuncao_Designada_RecusaAlteracao()
    {
        DesignacaoNaBanca designacao = Criar();
        Designar(designacao);
        FluentActions.Invoking(() => designacao.AlterarFuncao(FuncaoNaBanca.Presidencia)).Should().Throw<InvalidOperationException>();
        designacao.FuncaoNaBanca.Should().Be(FuncaoNaBanca.Integrante);
    }

    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public void AlterarFuncao_SuplenteComFuncaoDeTitular_RecusaAlteracao(FuncaoNaBanca nova)
    {
        DesignacaoNaBanca designacao = Criar(TitularidadeNaBanca.Suplente);
        FluentActions.Invoking(() => designacao.AlterarFuncao(nova)).Should().Throw<ArgumentException>();
        designacao.FuncaoNaBanca.Should().Be(FuncaoNaBanca.Integrante);
    }

    [Fact]
    public void AlterarFuncao_FuncaoInvalida_RecusaAlteracao()
    {
        DesignacaoNaBanca designacao = Criar();
        FluentActions.Invoking(() => designacao.AlterarFuncao((FuncaoNaBanca)(-1))).Should().Throw<ArgumentException>();
        designacao.FuncaoNaBanca.Should().Be(FuncaoNaBanca.Integrante);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(5, true)]
    [InlineData(10, false)]
    [InlineData(11, false)]
    public void VigenteEm_ComFimDefinido_RespeitaLimites(int minutos, bool esperada)
    {
        DesignacaoNaBanca designacao = Criar(fim: Inicio.AddMinutes(10));
        Designar(designacao);
        designacao.VigenteEm(Inicio.AddMinutes(minutos)).Should().Be(esperada);
    }

    [Fact]
    public void VigenteEm_AtoPosteriorAoInicio_ExigeAtoRegistrado()
    {
        DesignacaoNaBanca designacao = Criar();
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Inicio.AddDays(9));
        designacao.VigenteEm(Inicio.AddDays(4)).Should().BeFalse();
        designacao.VigenteEm(Inicio.AddDays(9)).Should().BeTrue();
    }

    [Fact]
    public void VigenteEm_SemFim_PermaneceVigente()
    {
        DesignacaoNaBanca designacao = Criar();
        Designar(designacao);
        designacao.VigenteEm(Inicio.AddYears(1)).Should().BeTrue();
    }

    [Fact]
    public void VigenteEm_Revogada_InterrompeNoInstanteDaRevogacao()
    {
        DesignacaoNaBanca designacao = Criar();
        Designar(designacao);
        designacao.Revogar(Pessoa(), Inicio.AddMinutes(5));
        designacao.VigenteEm(Inicio.AddMinutes(5).AddTicks(-1)).Should().BeTrue();
        designacao.VigenteEm(Inicio.AddMinutes(5)).Should().BeFalse();
        designacao.VigenteEm(Inicio.AddMinutes(6)).Should().BeFalse();
    }

    [Fact]
    public void VigenteEm_EmMontagem_NaoEstaVigente()
    {
        Criar().VigenteEm(Inicio).Should().BeFalse();
    }

    [Fact]
    public void Revogar_InstanteAnteriorAoAto_RecusaRevogacao()
    {
        DesignacaoNaBanca designacao = Criar();
        Designar(designacao);
        FluentActions.Invoking(() => designacao.Revogar(Pessoa(), Inicio.AddTicks(-1))).Should().Throw<InvalidOperationException>();
        designacao.RevogadaEm.Should().BeNull();
    }
}
