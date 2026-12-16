namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class ListasDeEtapaNaRetificacaoTests
{
    [Theory]
    [InlineData("itensDeAvaliacao", "[]", "[{\"chave\":\"primeiro\"}]", TipoDaAlteracao.ParteIncluida, 0)]
    [InlineData("itensDeAvaliacao", "[{\"chave\":\"primeiro\"}]", "[]", TipoDaAlteracao.ParteRetirada, 0)]
    [InlineData("itensDeAvaliacao", "[{\"chave\":\"primeiro\"},{\"chave\":\"segundo\"}]", "[{\"chave\":\"segundo\"},{\"chave\":\"primeiro\"}]", TipoDaAlteracao.OrdemAlterada, 0)]
    [InlineData("escalaDeAtendimento", "[]", "[{\"chave\":\"primeiro\"}]", TipoDaAlteracao.ParteIncluida, 0)]
    [InlineData("escalaDeAtendimento", "[{\"chave\":\"primeiro\"}]", "[]", TipoDaAlteracao.ParteRetirada, 0)]
    [InlineData("escalaDeAtendimento", "[{\"chave\":\"primeiro\"},{\"chave\":\"segundo\"}]", "[{\"chave\":\"segundo\"},{\"chave\":\"primeiro\"}]", TipoDaAlteracao.OrdemAlterada, 0)]
    public void Entre_ListaDeEtapaExistenteAlterada_MantemCampoEPonteiro(string lista, string anterior, string enviado, TipoDaAlteracao tipo, int posicao)
    {
        AlteracoesDoDocumento alteracoes = Comparar(lista, anterior, enviado);
        alteracoes.Itens.Should().ContainSingle().Which.Should().Be(new AlteracoesDoDocumento.Alteracao(
            "/etapas", "etapa", lista, $"/etapas/0/{lista}/{posicao}", tipo));
    }

    [Theory]
    [InlineData("itensDeAvaliacao", "[]", "[{\"chave\":\"primeiro\"}]")]
    [InlineData("itensDeAvaliacao", "[{\"chave\":\"primeiro\"}]", "[]")]
    [InlineData("itensDeAvaliacao", "[{\"chave\":\"primeiro\"},{\"chave\":\"segundo\"}]", "[{\"chave\":\"segundo\"},{\"chave\":\"primeiro\"}]")]
    [InlineData("escalaDeAtendimento", "[]", "[{\"chave\":\"primeiro\"}]")]
    [InlineData("escalaDeAtendimento", "[{\"chave\":\"primeiro\"}]", "[]")]
    [InlineData("escalaDeAtendimento", "[{\"chave\":\"primeiro\"},{\"chave\":\"segundo\"}]", "[{\"chave\":\"segundo\"},{\"chave\":\"primeiro\"}]")]
    public void Conferir_ListaDeEtapaExistenteAlterada_RecusaNoItem(string lista, string anterior, string enviado)
    {
        FieldError recusa = AlteracoesAceitasNaRetificacao.Conferir(Comparar(lista, anterior, enviado)).Should().ContainSingle().Which;
        recusa.Field.Should().Be($"/etapas/0/{lista}/0");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    private static AlteracoesDoDocumento Comparar(string lista, string anterior, string enviado) =>
        DiferencasDoDocumento.Entre(Documento(lista, anterior), Documento(lista, enviado),
            new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);

    private static JsonObject Documento(string lista, string itens) =>
        JsonNode.Parse($$"""{"etapas":[{"chave":"etapa","{{lista}}":{{itens}}}]}""")!.AsObject();
}
