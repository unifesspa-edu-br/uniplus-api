namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IdentidadeDaBancaRetiradaTests
{
    private static IdentidadeDaBanca Identidade() => IdentidadesDasBancasDeTeste.Da(
        BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("banca").Value));

    [Fact]
    public void RetirarNaVersao_PrimeiraRetirada_RegistraVersao()
    {
        IdentidadeDaBanca identidade = Identidade();
        identidade.RetirarNaVersao(2);
        identidade.RetiradaNaVersao.Should().Be(2);
    }

    [Fact]
    public void RetirarNaVersao_JaRetirada_RecusaNovaRetirada()
    {
        IdentidadeDaBanca identidade = Identidade();
        identidade.RetirarNaVersao(2);
        Action retirar = () => identidade.RetirarNaVersao(3);
        retirar.Should().Throw<InvalidOperationException>();
        identidade.RetiradaNaVersao.Should().Be(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RetirarNaVersao_VersaoNaoPositiva_Recusa(int numero)
    {
        IdentidadeDaBanca identidade = Identidade();
        Action retirar = () => identidade.RetirarNaVersao(numero);
        retirar.Should().Throw<ArgumentOutOfRangeException>();
        identidade.RetiradaNaVersao.Should().BeNull();
    }

    [Fact]
    public void Planejar_IdentidadeRetirada_PreservaIdentidade()
    {
        IdentidadeDaBanca identidade = Identidade();
        identidade.RetirarNaVersao(2);
        Troca<IdentidadeDaBanca> troca = PlanoDasIdentidadesDasBancas.Planejar([identidade], [], [], new([]));
        troca.Saem.Should().BeEmpty();
        troca.Entram.Should().BeEmpty();
    }

    [Fact]
    public void DasIdentidades_IdentidadeRetirada_NaoIncluiConferencia()
    {
        IdentidadeDaBanca identidade = Identidade();
        identidade.RetirarNaVersao(2);
        ConferenciasDasBancasPorChave conferencias = ConferenciasDasBancasPorChave.DasIdentidades([identidade], LugarDaBanca.Fase);
        conferencias.Buscar(identidade.Chave).Should().BeNull();
    }
}
