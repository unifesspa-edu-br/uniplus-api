namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class DefinicaoFormularioSubitensTests
{
    [Fact]
    public void ComOsSubitensDosGrupos_GrupoSelecionado_PreservaADefinicaoEOrdem()
    {
        DefinicaoFormulario original = Formulario();
        DefinicaoPagina pagina = original.Paginas[0];
        DefinicaoGrupo grupo = pagina.Grupos[0];

        DefinicaoFormulario resultado = original.ComOsSubitensDosGrupos(new Dictionary<string, IReadOnlySet<string>> { ["FAMILIA"] = new HashSet<string> { "ULTIMO", "PRIMEIRO" } });

        resultado.Paginas[0].Should().BeEquivalentTo(pagina, opcoes => opcoes.Excluding(p => p.Grupos));
        resultado.Paginas[0].Grupos[0].Should().BeEquivalentTo(grupo, opcoes => opcoes.Excluding(g => g.Subitens));
        resultado.Paginas[0].Grupos[0].Subitens.Should().Equal(grupo.Subitens[0], grupo.Subitens[2]);
        resultado.Paginas[0].Grupos[1].Should().BeSameAs(pagina.Grupos[1]);
        resultado.Termos.Should().Equal(original.Termos);
        resultado.Derivacoes.Should().Equal(original.Derivacoes);
        resultado.Agregados.Should().Equal(original.Agregados);
    }
    private static DefinicaoFormulario Formulario()
    {
        PredicadoDnf exibicao = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar("ITEM", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        DefinicaoGrupo grupo = new("FAMILIA", exibicao, Obrigatoriedade.Sempre, 1, 3,
            [new("PRIMEIRO", null, Obrigatoriedade.Sempre, []), new("REMOVIDO", null, Obrigatoriedade.Sempre, []), new("ULTIMO", null, Obrigatoriedade.Sempre, [])], true);
        DefinicaoGrupo outro = new("OUTRO", null, Obrigatoriedade.Sempre, 0, null, [new("OUTRO_ITEM", null, Obrigatoriedade.Sempre, [])], false);
        DefinicaoPagina pagina = new("PAGINA", exibicao, [new("ITEM", null, Obrigatoriedade.Sempre, [])], [grupo, outro]);
        DefinicaoTermo termo = new("TERMO", exibicao, Obrigatoriedade.Sempre);
        DerivacaoDoDado derivacao = DerivacaoDoDado.CriarBooleana("DERIVADO", [RegraDerivacao.CriarBooleana(exibicao)], ["ITEM"]).Value!;
        DefinicaoAgregado agregado = new("AGREGADO", "FAMILIA", "PRIMEIRO", OperacaoAgregado.Existe);
        return new([pagina], [termo], [derivacao], [agregado]);

    }
}
