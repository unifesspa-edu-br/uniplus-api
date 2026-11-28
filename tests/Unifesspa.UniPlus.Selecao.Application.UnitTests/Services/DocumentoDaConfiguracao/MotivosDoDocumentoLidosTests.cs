namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// Os motivos de decisão do documento são copiados como declarações, cada um com a posição que tinha na lista enviada, o lugar pela
/// chave da fase ou da etapa e o tipo de decisão e o código como foram escritos; os campos só de leitura não são lidos.
/// </summary>
public sealed class MotivosDoDocumentoLidosTests
{
    private const string DoisMotivos = """
        {
          "motivosDeDecisao": [
            { "faseChave": "inscricao", "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "codigo": "DOCUMENTO_LEGIVEL" },
            { "etapaChave": "prova_objetiva", "tipoDeDecisaoCodigo": "ANALISE_DOCUMENTAL", "codigo": "FORA_DO_PRAZO", "justificativaDaInclusao": "Justificativa digitada" }
          ]
        }
        """;

    private const string ComCamposSoDeLeitura = """
        {
          "motivosDeDecisao": [
            { "faseChave": "inscricao", "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "tipoDeDecisaoCodigoRotulo": "Isenção alterada à mão", "codigo": "DOCUMENTO_LEGIVEL",
              "descricao": "Descrição alterada à mão", "subclassificacao": "OUTRA", "sentido": "DESFAVORAVEL", "sentidoRotulo": "Rótulo alterado à mão",
              "versaoDoEditalDeEntrada": 9 }
          ]
        }
        """;

    private static DeclaracoesDoDocumento Ler(string documento) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(documento)!.AsObject());

    [Fact(DisplayName = "Os motivos viram declarações com a posição de origem, o lugar pela chave, o tipo de decisão, o código e a justificativa")]
    public void Motivos_ViramDeclaracoes()
    {
        DeclaracoesDoDocumento declaracoes = Ler(DoisMotivos);

        declaracoes.MotivosDeDecisao.Should().Equal(
            new MotivoNoDocumento(0, "inscricao", null, "ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL", null),
            new MotivoNoDocumento(1, null, "prova_objetiva", "ANALISE_DOCUMENTAL", "FORA_DO_PRAZO", "Justificativa digitada"));
    }

    [Fact(DisplayName = "Os campos só de leitura são ignorados: valem o código e o catálogo")]
    public void CamposSoDeLeitura_SaoIgnorados() =>
        Ler(ComCamposSoDeLeitura).MotivosDeDecisao.Should().Equal(
            new MotivoNoDocumento(0, "inscricao", null, "ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL", null));

    [Fact(DisplayName = "O documento sem o bloco, ou com o bloco vazio, não tem motivo declarado")]
    public void BlocoAusenteOuVazio_NaoTemMotivo()
    {
        Ler("{ }").MotivosDeDecisao.Should().BeEmpty();
        Ler("""{ "motivosDeDecisao": [] }""").MotivosDeDecisao.Should().BeEmpty();
    }

    [Fact(DisplayName = "O motivo sem um dos campos mantém o campo ausente, e quem o confere é o domínio")]
    public void CampoAusente_FicaAusente() =>
        Ler("""{ "motivosDeDecisao": [ { "faseChave": "inscricao" } ] }""").MotivosDeDecisao.Should().Equal(
            new MotivoNoDocumento(0, "inscricao", null, null, null, null));
}
