namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class DecisaoDoRecebimentoDoRetornoTests
{
    [Theory]
    [InlineData(SituacaoDoArquivoNaParte.JaRecebidoNaParte, true, EfeitoDoRecebimentoDoRetorno.SemEfeito)]
    [InlineData(SituacaoDoArquivoNaParte.JaRecebidoNaParte, false, EfeitoDoRecebimentoDoRetorno.SemEfeito)]
    [InlineData(SituacaoDoArquivoNaParte.ImportadoSemRecebimentoNaParte, true, EfeitoDoRecebimentoDoRetorno.RegistrarSoORecebimento)]
    [InlineData(SituacaoDoArquivoNaParte.NuncaImportado, true, EfeitoDoRecebimentoDoRetorno.RegistrarLoteERecebimento)]
    [InlineData(SituacaoDoArquivoNaParte.ImportadoSemRecebimentoNaParte, false, EfeitoDoRecebimentoDoRetorno.RecusarEnvioSuperado)]
    [InlineData(SituacaoDoArquivoNaParte.NuncaImportado, false, EfeitoDoRecebimentoDoRetorno.RecusarEnvioSuperado)]
    public void Decidir_SituacaoEAtualidadeDoEnvio_DevolveEfeitoPrevisto(
        SituacaoDoArquivoNaParte situacao, bool atual, EfeitoDoRecebimentoDoRetorno esperado) =>
        DecisaoDoRecebimentoDoRetorno.Decidir(situacao, atual).Should().Be(esperado);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decidir_SituacaoInvalida_Recusa(bool atual) =>
        ((Action)(() => DecisaoDoRecebimentoDoRetorno.Decidir((SituacaoDoArquivoNaParte)999, atual))).Should().Throw<ArgumentOutOfRangeException>();
}
