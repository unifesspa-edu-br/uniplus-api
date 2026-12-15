namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DesignacaoNaBancaTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static PessoaDaBanca Pessoa() => new("emissor-de-teste", "conta-de-teste", "Pessoa de teste");
    private static DesignacaoNaBanca Criar() => DesignacaoNaBanca.Criar(Guid.NewGuid(), Pessoa(), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio);

    [Fact]
    public void Criar_ComposicaoEmMontagem_NaoRegistraAto()
    {
        DesignacaoNaBanca designacao = Criar();
        designacao.DesignadaEm.Should().BeNull();
        designacao.PortariaId.Should().BeNull();
        designacao.RevogadaEm.Should().BeNull();
    }

    [Fact]
    public void Designar_SemPortaria_RecusaAto()
    {
        DesignacaoNaBanca designacao = Criar();
        FluentActions.Invoking(() => designacao.Designar(Guid.Empty, Guid.NewGuid(), Pessoa(), Inicio)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Designar_SemVersao_RecusaAto()
    {
        DesignacaoNaBanca designacao = Criar();
        FluentActions.Invoking(() => designacao.Designar(Guid.NewGuid(), Guid.Empty, Pessoa(), Inicio)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Designar_ComDadosDoAto_RegistraInstanteEIdentidade()
    {
        DesignacaoNaBanca designacao = Criar();
        Guid portaria = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        designacao.Designar(portaria, versao, Pessoa(), Inicio);
        designacao.DesignadaEm.Should().Be(Inicio);
        designacao.PortariaId.Should().Be(portaria);
        designacao.VersaoConfiguracaoId.Should().Be(versao);
        designacao.DesignadaPorContaId.Should().Be("conta-de-teste");
    }

    [Fact]
    public void Designar_AtoJaRegistrado_RecusaNovoAto()
    {
        DesignacaoNaBanca designacao = Criar();
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Inicio);
        FluentActions.Invoking(() => designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Inicio)).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Revogar_AntesDoAto_RecusaRevogacao()
    {
        DesignacaoNaBanca designacao = Criar();
        designacao.Revogar(Pessoa(), Inicio).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Revogar_DepoisDoAto_RegistraInstanteEIdentidade()
    {
        DesignacaoNaBanca designacao = Criar();
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Inicio);
        designacao.Revogar(Pessoa(), Inicio);
        designacao.RevogadaEm.Should().Be(Inicio);
        designacao.RevogadaPorEmissor.Should().Be("emissor-de-teste");
    }

    [Fact]
    public void Revogar_PelaSegundaVez_RecusaRevogacao()
    {
        DesignacaoNaBanca designacao = Criar();
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa(), Inicio);
        designacao.Revogar(Pessoa(), Inicio);
        designacao.Revogar(Pessoa(), Inicio).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Criar_FimIgualAoInicio_RecusaVigencia()
    {
        FluentActions.Invoking(() => DesignacaoNaBanca.Criar(Guid.NewGuid(), Pessoa(), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio, Inicio)).Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public void Criar_PresidenciaOuViceSuplente_RecusaFuncao(FuncaoNaBanca funcao)
    {
        FluentActions.Invoking(() => DesignacaoNaBanca.Criar(Guid.NewGuid(), Pessoa(), TitularidadeNaBanca.Suplente, funcao, Inicio)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_NumeroDaPortaria_NormalizaEspacosECaixa()
    {
        PortariaDeDesignacao portaria = PortariaDeDesignacao.Criar(Guid.NewGuid(), "  portaria\t 01  ").Value!;
        portaria.Numero.Should().Be("PORTARIA 01");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("12\0")]
    public void Criar_NumeroDaPortariaVazioOuComCaractereNulo_RecusaComCodigoPublico(string? numero) =>
        PortariaDeDesignacao.Criar(Guid.NewGuid(), numero).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PortariaInvalida);

    [Fact]
    public void Criar_NumeroDaPortariaComMaisDeSessentaCaracteres_RecusaComCodigoPublico() =>
        PortariaDeDesignacao.Criar(Guid.NewGuid(), new string('1', 61)).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PortariaInvalida);

    [Fact]
    public void Criar_NumeroDaPortariaComSessentaCaracteres_Aceita() =>
        PortariaDeDesignacao.Criar(Guid.NewGuid(), new string('1', 60)).Value!.Numero.Should().HaveLength(60);
}
