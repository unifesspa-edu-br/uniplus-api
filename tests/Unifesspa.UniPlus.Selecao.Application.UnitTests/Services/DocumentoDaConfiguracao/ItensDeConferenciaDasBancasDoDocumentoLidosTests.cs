namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>O documento declara os itens dentro da banca, com chave, texto e modalidades opcionais, e os códigos deles entram na leitura única do cadastro.</summary>
public sealed class ItensDeConferenciaDasBancasDoDocumentoLidosTests
{
    private const string Itens = """[{"chave":"integridade","texto":"Verificar o arquivo."},{"chave":"laudo","texto":"Verificar o laudo.","modalidadesDaConvocacao":["AC_PCD"]},{"chave":"nenhuma","texto":"Sem modalidade.","modalidadesDaConvocacao":[]}]""";

    private static DeclaracoesDoDocumento Declarar(string bancaDaFase, string bancaDaEtapa) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse($$"""
        {"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"FASE","bancasRequeridas":[{{bancaDaFase}}]}]},
         "etapas":[{"chave":"etapa","tipoEtapaCodigo":"ETAPA","bancas":[{{bancaDaEtapa}}]}]}
        """)!.AsObject());

    private static string Banca(string? complemento) =>
        $$"""{"chave":"banca","tipoBancaCodigo":"BANCA"{{complemento}}}""";

    [Fact(DisplayName = "Os itens da banca da fase e da etapa são lidos na ordem, e a lista de modalidades ausente é nula e a vazia é vazia")]
    public void Itens_LidosNaOrdem()
    {
        DeclaracoesDoDocumento declaracoes = Declarar(Banca($",\"itensDeConferencia\":{Itens}"), Banca($",\"itensDeConferencia\":{Itens}"));

        foreach (BancaNoDocumento banca in new[] { declaracoes.Fases.Single().Bancas.Single(), declaracoes.Etapas.Single().Bancas.Single() })
        {
            banca.ItensDeConferencia!.Select(static item => item.Chave).Should().Equal("integridade", "laudo", "nenhuma");
            banca.ItensDeConferencia!.Select(static item => item.Texto).Should().Equal("Verificar o arquivo.", "Verificar o laudo.", "Sem modalidade.");
            banca.ItensDeConferencia![0].ModalidadesDaConvocacao.Should().BeNull();
            banca.ItensDeConferencia![1].ModalidadesDaConvocacao.Should().Equal("AC_PCD");
            banca.ItensDeConferencia![2].ModalidadesDaConvocacao.Should().NotBeNull().And.BeEmpty();
        }
    }

    [Fact(DisplayName = "A banca sem o campo não declara itens, e a lista vazia declara nenhum")]
    public void Ausente_EVazia()
    {
        DeclaracoesDoDocumento declaracoes = Declarar(Banca(null), Banca(",\"itensDeConferencia\":[]"));

        declaracoes.Fases.Single().Bancas.Single().ItensDeConferencia.Should().BeNull();
        declaracoes.Etapas.Single().Bancas.Single().ItensDeConferencia.Should().NotBeNull().And.BeEmpty();
    }

    [Fact(DisplayName = "As modalidades dos itens entram nos códigos citados ao cadastro, sem repetição, junto das da banca")]
    public void CodigosDosItens_EntramNosCodigosCitados()
    {
        DeclaracoesDoDocumento declaracoes = Declarar(
            Banca($",\"modalidadesDaConvocacao\":[\"AC\",\"AC_PCD\"],\"itensDeConferencia\":{Itens}"), Banca(",\"itensDeConferencia\":[{\"chave\":\"a\",\"texto\":\"Texto.\",\"modalidadesDaConvocacao\":[\"LI_EP\"]}]"));

        CodigosCitadosNoDocumento.Em(declaracoes).Modalidades.Should().BeEquivalentTo("AC", "AC_PCD", "LI_EP");
    }
}
