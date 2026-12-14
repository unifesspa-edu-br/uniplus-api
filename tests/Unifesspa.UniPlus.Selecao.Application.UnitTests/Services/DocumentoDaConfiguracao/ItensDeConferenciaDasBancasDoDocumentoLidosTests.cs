namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>O documento declara os itens dentro da banca, com chave e texto.</summary>
public sealed class ItensDeConferenciaDasBancasDoDocumentoLidosTests
{
    private const string Itens = """[{"chave":"integridade","texto":"Verificar o arquivo."},{"chave":"laudo","texto":"Verificar o laudo."},{"chave":"nenhuma","texto":"Sem modalidade."}]""";

    private static DeclaracoesDoDocumento Declarar(string bancaDaFase, string bancaDaEtapa) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse($$"""
        {"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"FASE","bancasRequeridas":[{{bancaDaFase}}]}]},
         "etapas":[{"chave":"etapa","tipoEtapaCodigo":"ETAPA","bancas":[{{bancaDaEtapa}}]}]}
        """)!.AsObject());

    private static string Banca(string? complemento) =>
        $$"""{"chave":"banca","tipoBancaCodigo":"BANCA"{{complemento}}}""";

    [Fact(DisplayName = "Os itens da banca da fase e da etapa são lidos na ordem")]
    public void Itens_LidosNaOrdem()
    {
        DeclaracoesDoDocumento declaracoes = Declarar(Banca($",\"itensDeConferencia\":{Itens}"), Banca($",\"itensDeConferencia\":{Itens}"));

        foreach (BancaNoDocumento banca in new[] { declaracoes.Fases.Single().Bancas.Single(), declaracoes.Etapas.Single().Bancas.Single() })
        {
            banca.ItensDeConferencia!.Select(static item => item.Chave).Should().Equal("integridade", "laudo", "nenhuma");
            banca.ItensDeConferencia!.Select(static item => item.Texto).Should().Equal("Verificar o arquivo.", "Verificar o laudo.", "Sem modalidade.");
        }
    }

    [Fact(DisplayName = "A banca sem o campo não declara itens, e a lista vazia declara nenhum")]
    public void Ausente_EVazia()
    {
        DeclaracoesDoDocumento declaracoes = Declarar(Banca(null), Banca(",\"itensDeConferencia\":[]"));

        declaracoes.Fases.Single().Bancas.Single().ItensDeConferencia.Should().BeNull();
        declaracoes.Etapas.Single().Bancas.Single().ItensDeConferencia.Should().NotBeNull().And.BeEmpty();
    }

}
