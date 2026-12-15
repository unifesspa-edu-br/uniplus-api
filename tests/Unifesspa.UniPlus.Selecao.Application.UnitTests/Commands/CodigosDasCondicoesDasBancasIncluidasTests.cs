namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

public sealed class CodigosDasCondicoesDasBancasIncluidasTests
{
    private const string Banca = """
        {"chave":"banca_nova","tipoBancaCodigo":"BANCA_ANALISE_DOCUMENTAL",
         "itensDeConferencia":[{"chave":"item","texto":"Verificar condição.",
          "condicoes":[[{"codigoDoDado":"DADO_CITADO","operador":"IGUAL","valor":true}]]}]}
        """;

    [Fact]
    public void NasInclusoes_FaseNovaComCondicaoNaBanca_IncluiDadoDoCandidato()
    {
        DeclaracoesDoDocumento documento = DeclaracoesDoDocumentoLidas.De(JsonNode.Parse($$$"""
            {"cronograma":{"fases":[{"chave":"fase_nova","tipoFaseCodigo":"FASE","bancasRequeridas":[{{{Banca}}}]}]}}
            """)!.AsObject());

        CodigosCitadosNoDocumento.NasInclusoes(documento, PublicacaoDeTeste.NovoProcessoConforme().Declaracao())
            .DadosDoCandidato.Should().Equal("DADO_CITADO");
    }

    [Fact]
    public void NasInclusoes_EtapaNovaComCondicaoNaBanca_IncluiDadoDoCandidato()
    {
        DeclaracoesDoDocumento documento = DeclaracoesDoDocumentoLidas.De(JsonNode.Parse($$$"""
            {"etapas":[{"chave":"etapa_nova","tipoEtapaCodigo":"ETAPA","bancas":[{{{Banca}}}]}]}
            """)!.AsObject());

        CodigosCitadosNoDocumento.NasInclusoes(documento, PublicacaoDeTeste.NovoProcessoConforme().Declaracao())
            .DadosDoCandidato.Should().Equal("DADO_CITADO");
    }
}
