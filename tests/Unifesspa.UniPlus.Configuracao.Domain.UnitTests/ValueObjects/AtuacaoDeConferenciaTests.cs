namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class AtuacaoDeConferenciaTests
{
    [Fact]
    public void Validar_ConferenciaSemDecisoes_Aceita()
    {
        Result<AtuacaoDoTipoDeBanca> resultado = AtuacaoDoTipoDeBanca.Validar(
            new DeclaracaoDoTipoDeBanca("Banca", Papel: "CONFERE_E_PEDE_REENVIO",
                ExigeDuasOuMaisBancas: false, EncerraRecursoNaPrimeiraInstancia: false, TiposDeDecisaoJulgados: []));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Papel.Should().Be(PapelDaBanca.ConfereEPedeReenvio);
        resultado.Value.TiposDeDecisaoJulgados.Should().BeEmpty();
    }

    [Fact]
    public void Validar_ConferenciaComDecisao_Recusa()
    {
        Result<AtuacaoDoTipoDeBanca> resultado = AtuacaoDoTipoDeBanca.Validar(
            new DeclaracaoDoTipoDeBanca("Banca", Papel: "CONFERE_E_PEDE_REENVIO",
                ExigeDuasOuMaisBancas: false, EncerraRecursoNaPrimeiraInstancia: false, TiposDeDecisaoJulgados: ["ANALISE_DOCUMENTAL"]));

        resultado.Error!.Code.Should().Be(TipoBancaErrorCodes.TiposDeDecisaoIncoerentesComOPapel);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Validar_ConferenciaComMarcaLigada_Recusa(bool exigeBancas, bool encerraRecurso)
    {
        Result<AtuacaoDoTipoDeBanca> resultado = AtuacaoDoTipoDeBanca.Validar(
            new DeclaracaoDoTipoDeBanca("Banca", Papel: "CONFERE_E_PEDE_REENVIO",
                ExigeDuasOuMaisBancas: exigeBancas, EncerraRecursoNaPrimeiraInstancia: encerraRecurso,
                TiposDeDecisaoJulgados: []));

        resultado.Errors.Should().HaveCount((exigeBancas ? 1 : 0) + (encerraRecurso ? 1 : 0));
        resultado.Errors.Should().OnlyContain(erro => erro.Error.Code == TipoBancaErrorCodes.MarcaIncompativelComConferencia);
    }
}
