namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class PontosPorVersaoDoEnvelopeTests
{
    [Theory]
    [InlineData("0.0.59", false)]
    [InlineData("0.0.60", false)]
    [InlineData("0.0.61", false)]
    [InlineData("0.0.62", false)]
    [InlineData("0.0.63", false)]
    [InlineData("0.0.64", false)]
    [InlineData("0.0.65", false)]
    [InlineData("0.0.66", false)]
    [InlineData("0.0.67", true)]
    [InlineData("0.0.68", true)]
    public void GuardaAUnidadeDasBancas_VersaoReconhecida_DevolveDecisao(string versao, bool esperada) =>
        VersoesDoEnvelope.GuardaAUnidadeDasBancas(versao).Should().Be(esperada);

    [Theory]
    [InlineData("0.0.58")]
    [InlineData("0.0.69")]
    public void GuardaAUnidadeDasBancas_VersaoDesconhecida_LancaExcecao(string versao)
    {
        Action consultar = () => VersoesDoEnvelope.GuardaAUnidadeDasBancas(versao);
        consultar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("0.0.59", false)]
    [InlineData("0.0.60", true)]
    [InlineData("0.0.61", true)]
    [InlineData("0.0.62", true)]
    [InlineData("0.0.63", true)]
    [InlineData("0.0.64", true)]
    [InlineData("0.0.65", true)]
    [InlineData("0.0.66", true)]
    [InlineData("0.0.67", true)]
    [InlineData("0.0.68", true)]
    public void GuardaAsDeclaracoesDaVersao0060_VersaoReconhecida_DevolveDecisao(string versao, bool esperada) =>
        VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(versao).Should().Be(esperada);

    [Theory]
    [InlineData("0.0.58")]
    [InlineData("0.0.69")]
    public void GuardaAsDeclaracoesDaVersao0060_VersaoDesconhecida_LancaExcecao(string versao)
    {
        Action consultar = () => VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(versao);
        consultar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("0.0.59", false)]
    [InlineData("0.0.60", false)]
    [InlineData("0.0.61", true)]
    [InlineData("0.0.62", true)]
    [InlineData("0.0.63", true)]
    [InlineData("0.0.64", true)]
    [InlineData("0.0.65", true)]
    [InlineData("0.0.66", true)]
    [InlineData("0.0.67", true)]
    [InlineData("0.0.68", true)]
    public void AceitaOrdemDeclaradaDosFormularios_VersaoReconhecida_DevolveDecisao(string versao, bool esperada) =>
        VersoesDoEnvelope.AceitaOrdemDeclaradaDosFormularios(versao).Should().Be(esperada);

    [Theory]
    [InlineData("0.0.58")]
    [InlineData("0.0.69")]
    public void AceitaOrdemDeclaradaDosFormularios_VersaoDesconhecida_LancaExcecao(string versao)
    {
        Action consultar = () => VersoesDoEnvelope.AceitaOrdemDeclaradaDosFormularios(versao);
        consultar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("0.0.59", false)]
    [InlineData("0.0.60", false)]
    [InlineData("0.0.61", false)]
    [InlineData("0.0.62", false)]
    [InlineData("0.0.63", false)]
    [InlineData("0.0.64", false)]
    [InlineData("0.0.65", true)]
    [InlineData("0.0.66", true)]
    [InlineData("0.0.67", true)]
    [InlineData("0.0.68", true)]
    public void GuardaOPreenchimentoDasVagas_VersaoReconhecida_DevolveDecisao(string versao, bool esperada) =>
        VersoesDoEnvelope.GuardaOPreenchimentoDasVagas(versao).Should().Be(esperada);

    [Theory]
    [InlineData("0.0.58")]
    [InlineData("0.0.69")]
    public void GuardaOPreenchimentoDasVagas_VersaoDesconhecida_LancaExcecao(string versao)
    {
        Action consultar = () => VersoesDoEnvelope.GuardaOPreenchimentoDasVagas(versao);
        consultar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("0.0.59", false)]
    [InlineData("0.0.60", false)]
    [InlineData("0.0.61", false)]
    [InlineData("0.0.62", false)]
    [InlineData("0.0.63", false)]
    [InlineData("0.0.64", false)]
    [InlineData("0.0.65", false)]
    [InlineData("0.0.66", true)]
    [InlineData("0.0.67", true)]
    [InlineData("0.0.68", true)]
    public void DeclaraExigenciaDeEnvio_VersaoReconhecida_DevolveDecisao(string versao, bool esperada) =>
        VersoesDoEnvelope.DeclaraExigenciaDeEnvio(versao).Should().Be(esperada);

    [Theory]
    [InlineData("0.0.58")]
    [InlineData("0.0.69")]
    public void DeclaraExigenciaDeEnvio_VersaoDesconhecida_LancaExcecao(string versao)
    {
        Action consultar = () => VersoesDoEnvelope.DeclaraExigenciaDeEnvio(versao);
        consultar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Chaves_Versao0061_SaoIguaisAsDaVersao0060()
    {
        const string anterior = "0.0.60";
        const string atual = "0.0.61";
        ChavesDaBancaNoEnvelope.DaEtapa(atual).Should().Equal(ChavesDaBancaNoEnvelope.DaEtapa(anterior));
        ChavesDaBancaNoEnvelope.DaFase(atual).Should().Equal(ChavesDaBancaNoEnvelope.DaFase(anterior));
        VinculosDaPreAnaliseNoEnvelope.DaEtapa(atual).Should().Equal(VinculosDaPreAnaliseNoEnvelope.DaEtapa(anterior));
        VinculosDaPreAnaliseNoEnvelope.DaFase(atual).Should().Equal(VinculosDaPreAnaliseNoEnvelope.DaFase(anterior));
        VinculosDaPreAnaliseNoEnvelope.DoFormulario(atual).Should().Equal(VinculosDaPreAnaliseNoEnvelope.DoFormulario(anterior));
        BancasDaPublicacaoPrevistaNoEnvelope.ChavesDaVersao(atual).Should().Equal(BancasDaPublicacaoPrevistaNoEnvelope.ChavesDaVersao(anterior));
        FormaDeAberturaDoRecursoNoEnvelope.ChavesDaVersao(atual).Should().Equal(FormaDeAberturaDoRecursoNoEnvelope.ChavesDaVersao(anterior));
        RegraDeDivisaoDeVotosNoEnvelope.ChavesDaVersao(atual).Should().Equal(RegraDeDivisaoDeVotosNoEnvelope.ChavesDaVersao(anterior));
    }
}
