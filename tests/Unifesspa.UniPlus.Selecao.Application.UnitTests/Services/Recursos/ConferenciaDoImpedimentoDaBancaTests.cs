namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDoImpedimentoDaBancaTests
{
    [Fact]
    public void Calcular_QuemAvaliouEstaEmExercicio_ImpedeABanca()
    {
        BancaDeTeste banca = new();
        banca.Titular("integrante");
        QuemAvaliou quem = QuemAvaliou.Incompleto([new PessoaDaBanca("emissor", "integrante")]);

        ConferenciaDoImpedimentoDaBanca.Calcular(quem, banca.LugaresNoDia(1)).Should().Be(ImpedimentoDaBanca.Impedida);
    }

    [Fact]
    public void Calcular_AvaliadoresDesconhecidos_InformaConhecimentoIncompleto()
    {
        BancaDeTeste banca = new();

        ConferenciaDoImpedimentoDaBanca.Calcular(QuemAvaliou.Desconhecido, banca.LugaresNoDia(1))
            .Should().Be(ImpedimentoDaBanca.SemSaberQuemAvaliou);
    }

    [Fact]
    public void Calcular_NenhumAvaliadorEmExercicio_NaoImpedeABanca()
    {
        BancaDeTeste banca = new();
        banca.Titular("integrante");

        ConferenciaDoImpedimentoDaBanca.Calcular(QuemAvaliou.Conhecido([]), banca.LugaresNoDia(1))
            .Should().Be(ImpedimentoDaBanca.Nenhum);
    }
}
