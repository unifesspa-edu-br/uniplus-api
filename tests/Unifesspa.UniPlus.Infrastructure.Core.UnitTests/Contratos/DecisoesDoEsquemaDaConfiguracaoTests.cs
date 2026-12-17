namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Contratos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Contratos.ContratoDaConfiguracao;

/// <summary>
/// As decisões no esquema da configuração: os tipos de decisão da fase e da etapa, os motivos que o processo escolhe, a
/// regra de homologação das inscrições e os assinantes da fase, citados pelo identificador da conta e nunca por dado pessoal.
/// </summary>
public sealed class DecisoesDoEsquemaDaConfiguracaoTests
{
    private const string Comuns = "comuns.schema.json";
    private const string Cronograma = "cronograma.schema.json";
    private const string Homologacao = "homologacao.schema.json";
    private const string Motivo = "motivo.schema.json";

    [Theory(DisplayName = "O identificador da conta aceita texto opaco, com ou sem a forma de UUID")]
    [InlineData("0196b3c2-7d4e-7a51-9c2f-3e8b5a1d6f40")]
    [InlineData("conta_9f3a")]
    [InlineData("a b")]
    public void ContaId_TextoOpaco_Valida(string conta) =>
        CaminhosComErro(JsonNode.Parse($"\"{conta}\"")!, $"{Comuns}#/$defs/identificadorDaConta").Should().BeEmpty();

    [Theory(DisplayName = "O identificador da conta recusa o vazio, o espaço nas pontas e o que passa de 255 caracteres")]
    [InlineData("")]
    [InlineData(" conta")]
    [InlineData("conta ")]
    public void ContaId_Vazio_OuComEspacoNasPontas_Recusa(string conta) =>
        CaminhosComErro(JsonNode.Parse($"\"{conta}\"")!, $"{Comuns}#/$defs/identificadorDaConta").Should().NotBeEmpty();

    [Fact(DisplayName = "O identificador da conta com 256 caracteres é recusado e com 255 é aceito")]
    public void ContaId_LimiteDeTamanho()
    {
        CaminhosComErro(JsonNode.Parse($"\"{new string('a', 255)}\"")!, $"{Comuns}#/$defs/identificadorDaConta").Should().BeEmpty();
        CaminhosComErro(JsonNode.Parse($"\"{new string('a', 256)}\"")!, $"{Comuns}#/$defs/identificadorDaConta").Should().NotBeEmpty();
    }

    [Fact(DisplayName = "O esquema aceita contas repetidas e recusa assinante que não é texto")]
    public void Assinantes_ContasRepetidas_ValidaEItemNaoTextualRecusa()
    {
        JsonNode valida = Documento("""{ "chave": "fase_resultado_final", "tipoFaseCodigo": "RESULTADO_FINAL", "assinantes": ["0196b3c2-7d4e-7a51-9c2f-3e8b5a1d6f40", "conta-2"] }""");
        JsonNode repetida = Documento("""{ "chave": "fase_resultado_final", "tipoFaseCodigo": "RESULTADO_FINAL", "assinantes": ["conta-1", "conta-1"] }""");
        JsonNode itemNaoTextual = Documento("""{ "chave": "fase_resultado_final", "tipoFaseCodigo": "RESULTADO_FINAL", "assinantes": [123] }""");

        CaminhosComErro(valida, $"{Cronograma}#/$defs/fase").Should().BeEmpty();
        CaminhosComErro(repetida, $"{Cronograma}#/$defs/fase").Should().BeEmpty();
        CaminhosComErro(itemNaoTextual, $"{Cronograma}#/$defs/fase").Should().Contain("/assinantes/0");
    }

    [Fact(DisplayName = "Os tipos de decisão da fase e da etapa são do vocabulário e cada um aparece uma vez")]
    public void TiposDeDecisao_DoVocabulario_SemRepeticao()
    {
        JsonNode valida = Documento("""{ "chave": "f", "tipoFaseCodigo": "INSCRICAO", "tiposDeDecisao": ["HOMOLOGACAO_DAS_INSCRICOES", "ANALISE_DOCUMENTAL"] }""");
        JsonNode repetida = Documento("""{ "chave": "f", "tipoFaseCodigo": "INSCRICAO", "tiposDeDecisao": ["ANALISE_DOCUMENTAL", "ANALISE_DOCUMENTAL"] }""");
        JsonNode desconhecida = Documento("""{ "chave": "f", "tipoFaseCodigo": "INSCRICAO", "tiposDeDecisao": ["ANALISE_DOCUMENTAL", "SORTEIO"] }""");

        CaminhosComErro(valida, $"{Cronograma}#/$defs/fase").Should().BeEmpty();
        CaminhosComErro(repetida, $"{Cronograma}#/$defs/fase").Should().Contain("/tiposDeDecisao");
        CaminhosComErro(desconhecida, $"{Cronograma}#/$defs/fase").Should().Contain("/tiposDeDecisao/1");
        CaminhosComErro(desconhecida, "etapas.schema.json").Should().Contain("/tiposDeDecisao/1");
    }

    [Fact(DisplayName = "O motivo na fase ou na etapa, com tipo e código do catálogo, valida; a justificativa só vem se houver texto")]
    public void Motivo_NoLugar_Valida()
    {
        JsonNode naFase = Documento("""
            { "faseChave": "homologacao", "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "codigo": "RENDA_ACIMA_DO_LIMITE", "descricao": "Renda acima do limite",
              "sentido": "DESFAVORAVEL", "sentidoRotulo": "desfavorável", "justificativaDaInclusao": "Motivo previsto no edital retificado", "versaoDoEditalDeEntrada": 2 }
            """);
        JsonNode naEtapa = Documento("""{ "etapaChave": "etapa_prova_objetiva", "tipoDeDecisaoCodigo": "CLASSIFICACAO", "codigo": "NOTA_ZERADA" }""");

        CaminhosComErro(naFase, Motivo).Should().BeEmpty();
        CaminhosComErro(naEtapa, Motivo).Should().BeEmpty();
    }

    [Fact(DisplayName = "O rótulo do sentido é só de leitura e opcional")]
    public void Motivo_RotuloDoSentido_EReadOnlyEOpcional()
    {
        JsonNode esquema = Esquema(Motivo);

        esquema["properties"]!["sentidoRotulo"]!["readOnly"]!.GetValue<bool>().Should().BeTrue();
        esquema["required"]!.AsArray().Select(static item => item!.GetValue<string>()).Should().NotContain("sentidoRotulo");
    }

    [Fact(DisplayName = "O motivo sem lugar ou com fase e etapa juntas é recusado, e a chave e a versão de entrada seguem o formato")]
    public void Motivo_ComLugarInvalido_Recusa()
    {
        JsonNode semLugar = Documento("""{ "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "codigo": "RENDA" }""");
        JsonNode comOsDois = Documento("""{ "faseChave": "homologacao", "etapaChave": "prova", "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "codigo": "RENDA" }""");
        JsonNode foraDoFormato = Documento("""{ "faseChave": "Homologação", "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "codigo": "RENDA", "versaoDoEditalDeEntrada": 0 }""");

        CaminhosComErro(semLugar, Motivo).Should().Contain("");
        CaminhosComErro(comOsDois, Motivo).Should().Contain("");
        CaminhosComErro(foraDoFormato, Motivo).Should().Contain(["/faseChave", "/versaoDoEditalDeEntrada"]);
    }

    [Fact(DisplayName = "O motivo sem tipo, com código fora do formato, tipo desconhecido e sentido inválido é recusado com o caminho")]
    public void Motivo_ForaDoFormato_Recusa()
    {
        JsonNode motivo = Documento("""{ "faseChave": "homologacao", "tipoDeDecisaoCodigo": "SORTEIO", "codigo": "renda", "sentido": "NEUTRO", "justificativaDaInclusao": "" }""");

        CaminhosComErro(motivo, Motivo).Should().Contain(["/tipoDeDecisaoCodigo", "/codigo", "/sentido", "/justificativaDaInclusao"]);
        CaminhosComErro(Documento("""{ "faseChave": "homologacao", "codigo": "RENDA" }"""), Motivo).Should().Contain("");
    }

    [Fact(DisplayName = "A regra de homologação por alternativas e condições valida e a sem alternativa homologa toda inscrição enviada")]
    public void Homologacao_PorAlternativas_Valida()
    {
        JsonNode comAlternativas = Documento("""
            { "resultadoAtoCodigo": "RESULTADO_INSCRICOES_HOMOLOGADAS",
              "alternativas": [ { "condicoes": [
                { "tipo": "RESULTADO_NO_RETORNO_DO_INEP", "edicaoDoExame": 2026, "motivoDesfavoravelCodigo": "SEM_RESULTADO_NO_INEP",
                  "enquadramento": [ [ { "codigoDoDado": "CONCLUIU_ENSINO_MEDIO_EM", "operador": "IGUAL", "valor": 2026 } ] ] },
                { "tipo": "RESULTADO_NO_RETORNO_DO_INEP", "edicaoDoExame": 2025, "motivoDesfavoravelCodigo": "SEM_RESULTADO_NO_INEP", "enquadramento": null } ] } ] }
            """);

        CaminhosComErro(comAlternativas, Homologacao).Should().BeEmpty();
        CaminhosComErro(Documento("""{ "resultadoAtoCodigo": "RESULTADO_FINAL", "alternativas": [] }"""), Homologacao).Should().BeEmpty();
    }

    [Fact(DisplayName = "O resultado fora do formato, a edição fora do intervalo, o tipo mal formado e a alternativa sem condição são recusados com o caminho")]
    public void Homologacao_ForaDaRegra_Recusa()
    {
        JsonNode regra = Documento("""
            { "resultadoAtoCodigo": "resultado", "alternativas": [
              { "condicoes": [ { "tipo": "nota mínima", "edicaoDoExame": 1997, "motivoDesfavoravelCodigo": "sem" } ] } ] }
            """);

        CaminhosComErro(regra, Homologacao).Should().Contain(
            ["/resultadoAtoCodigo", "/alternativas/0/condicoes/0/tipo", "/alternativas/0/condicoes/0/edicaoDoExame", "/alternativas/0/condicoes/0/motivoDesfavoravelCodigo"]);
        CaminhosComErro(Documento("""{ "alternativas": [ { "condicoes": [] } ] }"""), Homologacao).Should().Contain("/alternativas/0/condicoes");
    }

    [Fact(DisplayName = "O tipo de condição bem formado que o sistema ainda não apura passa pelo esquema: a recusa é do domínio")]
    public void Homologacao_TipoBemFormadoQueNaoSeApura_Valida()
    {
        JsonNode regra = Documento("""
            { "resultadoAtoCodigo": "RESULTADO_FINAL", "alternativas": [
              { "condicoes": [ { "tipo": "NOTA_MINIMA", "edicaoDoExame": 2026, "motivoDesfavoravelCodigo": "SEM_NOTA" } ] } ] }
            """);

        CaminhosComErro(regra, Homologacao).Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento com os motivos do processo e a regra de homologação na fase valida")]
    public void Documento_ComMotivosERegraNaFase_Valida()
    {
        JsonNode documento = Documento("""
            { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
              "cronograma": { "fases": [ { "chave": "homologacao", "tipoFaseCodigo": "HOMOLOGACAO_INSCRICOES", "tiposDeDecisao": ["HOMOLOGACAO_DAS_INSCRICOES"],
                "regraDeHomologacao": { "resultadoAtoCodigo": "RESULTADO_INSCRICOES_HOMOLOGADAS", "alternativas": [] }, "assinantes": ["conta-1"] } ] },
              "motivosDeDecisao": [ { "faseChave": "homologacao", "tipoDeDecisaoCodigo": "HOMOLOGACAO_DAS_INSCRICOES", "codigo": "SEM_RESULTADO_NO_INEP" } ] }
            """);

        CaminhosComErro(documento).Should().BeEmpty();
        CaminhosComErro(Documento("""{ "formato": "uniplus.selecao.configuracao", "versaoFormato": 1, "motivosDeDecisao": [ { "codigo": "RENDA" } ] }""")).Should().Contain("/motivosDeDecisao/0");
    }
}
