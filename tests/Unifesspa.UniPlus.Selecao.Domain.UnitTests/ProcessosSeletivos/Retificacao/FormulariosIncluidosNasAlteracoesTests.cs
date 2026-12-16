namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Xunit;

public sealed class FormulariosIncluidosNasAlteracoesTests
{
    [Fact]
    public void ChavesDosFormulariosIncluidos_AlteracoesDiversas_RetornaSomenteInclusoes()
    {
        AlteracoesDoDocumento alteracoes = new([
            new("/formularios", "A", null, "/formularios/0", TipoDaAlteracao.ParteIncluida),
            new("/formularios", "B", null, "/formularios/1", TipoDaAlteracao.ParteIncluidaForaDoFim),
            new("/formularios", "C", null, "/formularios", TipoDaAlteracao.ParteRetirada),
            new("/formularios", "D", "titulo", "/formularios/2/titulo", TipoDaAlteracao.CampoAlterado),
            new("/outro", "E", null, "/outro/0", TipoDaAlteracao.ParteIncluida),
            new("/formularios", null, null, "/formularios/3", TipoDaAlteracao.ParteIncluida),
        ]);
        alteracoes.ChavesDosFormulariosIncluidos().Should().BeEquivalentTo(["A", "B"]);
    }
}
