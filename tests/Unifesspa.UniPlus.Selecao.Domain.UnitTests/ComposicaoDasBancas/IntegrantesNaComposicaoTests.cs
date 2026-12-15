namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IntegrantesNaComposicaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta");

    [Fact]
    public void Incluir_ComposicaoVazia_CriaLinhaEmMontagem()
    {
        ComposicaoDaBanca composicao = new(Guid.NewGuid(), [], []);
        Result<DesignacaoNaBanca> resultado = composicao.Incluir(Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio, null);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.DesignadaEm.Should().BeNull();
        composicao.Retirar(resultado.Value.Id).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Incluir_PeriodoSobreposto_RecusaPessoaRepetida()
    {
        Guid banca = Guid.NewGuid();
        DesignacaoNaBanca anterior = DesignacaoNaBanca.Criar(banca, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio);
        ComposicaoDaBanca composicao = new(banca, [anterior], []);
        Result<DesignacaoNaBanca> resultado = composicao.Incluir(Pessoa, TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante, Inicio.AddDays(1), null);
        resultado.Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PessoaRepetidaNaComposicao);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Incluir_PeriodoInvalidoComPessoaRepetida_RetornaSomenteErroDeVigencia(int diasAteFim)
    {
        Guid banca = Guid.NewGuid();
        DesignacaoNaBanca anterior = DesignacaoNaBanca.Criar(banca, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio);
        ComposicaoDaBanca composicao = new(banca, [anterior], []);
        DateTimeOffset inicio = Inicio.AddDays(2);
        Result<DesignacaoNaBanca> resultado = composicao.Incluir(Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, inicio, inicio.AddDays(diasAteFim));
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.VigenciaInvalida);
    }

    [Fact]
    public void Retirar_DesignacaoRegistrada_RecusaRetirada()
    {
        Guid banca = Guid.NewGuid();
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(banca, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Inicio);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Pessoa, Inicio);
        ComposicaoDaBanca composicao = new(banca, [designacao], []);
        composicao.Retirar(designacao.Id).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.DesignacaoJaRegistrada);
    }
}
