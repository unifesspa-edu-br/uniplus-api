namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

public sealed class RepeticaoDoItemBasicoGravadoTests
{
    [Theory]
    [InlineData("Ajuda antiga", true)]
    [InlineData("Outra ajuda", false)]
    public void MesclarItens_ItemGravadoOuAlterado_ConfereEUsaConjunto(string ajuda, bool aceita)
    {
        DadoColetadoInput atual = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL");
        DadoColetadoInput antigo = atual with { Apresentacao = atual.Apresentacao! with { Ajuda = "Ajuda antiga" } };
        DadoColetadoInput enviado = antigo with { Apresentacao = antigo.Apresentacao! with { Ajuda = ajuda } };

        (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, List<FieldError> Erros) resultado = ConjuntoBasicoDaInscricao.MesclarItens([enviado], [], [antigo]);

        resultado.Erros.Any(static e => e.Error.Code == "EstruturaFormulario.DadoBasicoAlterado").Should().Be(!aceita);
        resultado.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL").Should().BeEquivalentTo(atual);
    }

    [Fact]
    public void MesclarItens_ItemAtualComGravadoAntigo_Aceita()
    {
        DadoColetadoInput atual = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL");
        DadoColetadoInput antigo = atual with { Apresentacao = atual.Apresentacao! with { Ajuda = "Ajuda antiga" } };
        ConjuntoBasicoDaInscricao.MesclarItens([atual], [], [antigo]).Erros.Should().BeEmpty();
    }
}
