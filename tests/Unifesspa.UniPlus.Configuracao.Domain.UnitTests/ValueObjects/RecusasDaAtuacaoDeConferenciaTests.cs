namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class RecusasDaAtuacaoDeConferenciaTests
{
    [Fact]
    public void Validar_ConferenciaComMarcasEDecisao_AcumulaRecusasNaOrdem()
    {
        Result<AtuacaoDoTipoDeBanca> resultado = AtuacaoDoTipoDeBanca.Validar(new DeclaracaoDoTipoDeBanca(
            "Banca", Papel: "CONFERE_E_PEDE_REENVIO", ExigeDuasOuMaisBancas: true,
            EncerraRecursoNaPrimeiraInstancia: true, TiposDeDecisaoJulgados: ["ANALISE_DOCUMENTAL"]));

        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("exigeDuasOuMaisBancas", TipoBancaErrorCodes.MarcaIncompativelComConferencia),
            ("encerraRecursoNaPrimeiraInstancia", TipoBancaErrorCodes.MarcaIncompativelComConferencia),
            ("tiposDeDecisaoJulgados", TipoBancaErrorCodes.TiposDeDecisaoIncoerentesComOPapel));
    }
}
