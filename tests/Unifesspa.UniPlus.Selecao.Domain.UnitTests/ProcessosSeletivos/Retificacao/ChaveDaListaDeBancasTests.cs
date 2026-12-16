namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class ChaveDaListaDeBancasTests
{
    [Theory]
    [InlineData(null, false, false)]
    [InlineData("", true, false)]
    [InlineData("lugar", true, true)]
    public void Reconhecimento_ChaveDoLugar_PreservaRegrasDaInclusaoEDaRetirada(string? chave, bool incluida, bool retirada)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new("/etapas", chave, "bancas", "/etapas/0/bancas", TipoDaAlteracao.ParteIncluida);
        AlteracoesAceitasNaRetificacao.BancaIncluida(alteracao).Should().Be(incluida);
        BancaRetirada.Corresponde(alteracao with { Tipo = TipoDaAlteracao.ParteRetirada }).Should().Be(retirada);
    }
}
