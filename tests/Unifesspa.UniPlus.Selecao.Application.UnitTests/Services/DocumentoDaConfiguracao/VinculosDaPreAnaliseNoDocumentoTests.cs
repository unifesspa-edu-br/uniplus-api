namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As chaves da pré-análise do documento são copiadas como o autor escreveu, sem conferir; a ausência não declara vínculo.</summary>
public sealed class VinculosDaPreAnaliseNoDocumentoTests
{
    [Fact]
    public void Etapa_ComAsTresChaves_CopiaCadaUmaParaOSeuCampo()
    {
        IReadOnlyList<EtapaNoDocumento> etapas = EtapasDoDocumentoLidas.De(JsonNode.Parse(
            """[ { "chave": "a", "faseProdutoraChave": "fase_um", "etapaProdutoraChave": "etapa_um", "etapaDePreAnaliseChave": "etapa_dois" } ]"""));

        etapas.Single().Vinculos.Should().Be(new VinculosDaPreAnalise("fase_um", "etapa_um", "etapa_dois"));
    }

    [Fact]
    public void Etapa_SemAsChaves_NaoDeclaraVinculo()
    {
        IReadOnlyList<EtapaNoDocumento> etapas = EtapasDoDocumentoLidas.De(JsonNode.Parse("""[ { "chave": "a" } ]"""));

        etapas.Single().Vinculos.Declara.Should().BeFalse();
    }

    [Fact]
    public void Fases_ComESemChave_CopiamADeclaracao()
    {
        DeclaracoesDoDocumento lidas = DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(
            """{ "cronograma": { "fases": [ { "chave": "a", "tipoFaseCodigo": "INSCRICAO", "etapaDePreAnaliseChave": "conferir" }, { "chave": "b", "tipoFaseCodigo": "INSCRICAO" } ] } }""")!.AsObject());
        lidas.Fases.Select(static f => f.EtapaDePreAnaliseChave).Should().Equal("conferir", null);
    }

    [Fact]
    public void Formulario_ComEtapaProdutora_CopiaAChave()
    {
        DeclaracoesDoDocumento lidas = DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(
            """{ "formularios": [ { "codigo": "INSCRICAO", "etapaProdutoraChave": "etapa_um" }, { "codigo": "OUTRO" } ] }""")!.AsObject());

        lidas.Formularios.Select(static f => f.EtapaProdutoraChave).Should().Equal("etapa_um", null);
    }
}
