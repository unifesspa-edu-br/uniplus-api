namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Contratos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Contratos.ContratoDaConfiguracao;

/// <summary>
/// A forma errada é recusada com o caminho da propriedade: tipo, instante, limite de tamanho, propriedade desconhecida e
/// identificador interno no lugar do código; o esquema descreve cada propriedade e só a exigência cita por
/// identificador o modelo de documento enviado ao rascunho.
/// </summary>
public sealed class FormaDoEsquemaDaConfiguracaoTests
{
    // A exigência cita o modelo enviado ao próprio rascunho pelo identificador devolvido no envio;
    // é a única referência gravável a registro fora do documento (regra de identidade da ADR-0172).
    private const string ReferenciaAoModeloDaExigencia = "exigencias.schema.json/exigencia/modeloId";

    [Fact(DisplayName = "A data de início da fase como número é recusada com o caminho da propriedade")]
    public void InicioDaFaseComoNumero_ApontaOCaminho()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["cronograma"]!["fases"]![0]!["inicio"] = 20270110;

        CaminhosComErro(documento).Should().Contain("/cronograma/fases/0/inicio");
    }

    [Fact(DisplayName = "O instante sem fuso UTC é recusado")]
    public void InstanteSemFusoUtc_ApontaOCaminho()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["cronograma"]!["fases"]![0]!["fim"] = "2027-01-20T23:59:59-03:00";

        CaminhosComErro(documento).Should().Contain("/cronograma/fases/0/fim");
    }

    [Fact(DisplayName = "O instante UTC com microssegundos valida")]
    public void InstanteUtcComMicrossegundos_Valida()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["cronograma"]!["fases"]![0]!["inicio"] = "2027-01-10T03:00:00.123456Z";

        CaminhosComErro(documento).Should().BeEmpty();
    }

    [Fact(DisplayName = "Propriedade desconhecida é recusada com o caminho")]
    public void PropriedadeDesconhecida_ApontaOCaminho()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["cronograma"]!["fases"]![0]!["campoInexistente"] = "valor";

        CaminhosComErro(documento).Should().Contain("/cronograma/fases/0/campoInexistente");
    }

    [Fact(DisplayName = "A versão do formato diferente de 1 é recusada")]
    public void VersaoDoFormatoDiferenteDeUm_Recusa()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["versaoFormato"] = 2;

        CaminhosComErro(documento).Should().Contain("/versaoFormato");
    }

    [Fact(DisplayName = "O nome acima do limite de tamanho é recusado")]
    public void NomeAcimaDoLimite_Recusa()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["identificacao"]!["nome"] = new string('a', 301);

        CaminhosComErro(documento).Should().Contain("/identificacao/nome");
    }

    [Fact(DisplayName = "A fração do nível da escala de atendimento acima de 1 é recusada")]
    public void FracaoDoNivelAcimaDeUm_ApontaOCaminho()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["etapas"]![0]!["escalaDeAtendimento"]![0]!["fracao"] = 1.5;

        CaminhosComErro(documento).Should().Contain("/etapas/0/escalaDeAtendimento/0/fracao");
    }

    [Fact(DisplayName = "A data de publicação é um instante UTC e o instante com outro fuso é recusado")]
    public void PublicadoEm_EInstanteUtc()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["publicadoEm"]!.GetValue<string>().Should().EndWith("Z");
        CaminhosComErro(documento).Should().BeEmpty();

        documento["publicadoEm"] = "2026-11-10T12:00:00-03:00";
        CaminhosComErro(documento).Should().Contain("/publicadoEm");
    }

    [Theory(DisplayName = "Identificador interno do banco no lugar do código do catálogo é recusado")]
    [InlineData("/identificacao/tipoProcessoCodigo")]
    [InlineData("/identificacao/unidadeAdministradoraCodigo")]
    [InlineData("/cronograma/fases/0/tipoFaseCodigo")]
    [InlineData("/cronograma/fases/0/unidadeResponsavelCodigo")]
    [InlineData("/etapas/0/tipoEtapaCodigo")]
    [InlineData("/etapas/0/bancas/0/tipoBancaCodigo")]
    public void IdentificadorInterno_NoLugarDoCodigo_Recusa(string caminho)
    {
        ArgumentNullException.ThrowIfNull(caminho);
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        Atribuir(documento, caminho, Guid.CreateVersion7().ToString());

        CaminhosComErro(documento).Should().Contain(caminho);
    }

    [Theory]
    [InlineData("/formularios/0/paginas/0/codigo")]
    [InlineData("/formularios/0/grupos/0/codigo")]
    [InlineData("/formularios/0/termos/0/codigo")]
    [InlineData("/formularios/0/itens/0/paginaCodigo")]
    [InlineData("/formularios/0/grupos/0/paginaCodigo")]
    public void CodigoDoFormulario_ForaDoFormato_Recusa(string caminho)
    {
        ArgumentNullException.ThrowIfNull(caminho);
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        Atribuir(documento, caminho, "A__B");

        CaminhosComErro(documento).Should().Contain(caminho);
    }

    [Theory]
    [InlineData("LEI_12711")]
    [InlineData("A")]
    public void CodigoDaPagina_NoFormato_Aceita(string codigo)
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["formularios"]![0]!["paginas"]![0]!["codigo"] = codigo;

        CaminhosComErro(documento).Should().NotContain("/formularios/0/paginas/0/codigo");
    }

    [Fact]
    public void CodigoDaOpcao_SomenteEspaco_Recusa()
    {
        JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
        documento["coleta"]!["opcoesDosDados"] = new JsonArray(new JsonObject { ["dadoCodigo"] = "SITUACAO", ["opcoes"] = new JsonArray(new JsonObject { ["codigo"] = " ", ["rotulo"] = "Opção" }) });

        CaminhosComErro(documento).Should().Contain("/coleta/opcoesDosDados/0/opcoes/0/codigo");
    }

    private static readonly string[] CaminhosDoCodigoDaUnidade =
        ["/identificacao/unidadeAdministradoraCodigo", "/cronograma/fases/0/unidadeResponsavelCodigo"];

    [Theory(DisplayName = "O código da unidade fora do formato é recusado onde o documento cita a unidade")]
    [InlineData("CEPS/01")]
    [InlineData("CEPS 01")]
    [InlineData(".CEPS")]
    [InlineData("-CEPS")]
    [InlineData("ÇEPS")]
    [InlineData("7d6c1f3e-0a5b-4c2d-9e8f-1a2b3c4d5e6f")]
    public void CodigoDaUnidade_ForaDoFormato_Recusa(string codigo)
    {
        foreach (string caminho in CaminhosDoCodigoDaUnidade)
        {
            JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
            Atribuir(documento, caminho, codigo);

            CaminhosComErro(documento).Should().Contain(caminho);
        }
    }

    [Theory(DisplayName = "O código da unidade com letras, números, ponto, hífen e sublinhado é aceito onde o documento cita a unidade")]
    [InlineData("CEPS")]
    [InlineData("CEPS.01")]
    [InlineData("CEPS-01")]
    [InlineData("CEPS_01")]
    [InlineData("11.01.04")]
    public void CodigoDaUnidade_NoFormato_Aceita(string codigo)
    {
        foreach (string caminho in CaminhosDoCodigoDaUnidade)
        {
            JsonNode documento = Carregar(Path.Join("exemplos", "inscricao-pelo-sistema.json"));
            Atribuir(documento, caminho, codigo);

            CaminhosComErro(documento).Should().NotContain(caminho);
        }
    }

    [Fact(DisplayName = "Só a exigência cita por identificador o modelo de documento enviado ao rascunho")]
    public void Esquema_SoExigenciaCitaModeloEnviadoPorIdentificador()
    {
        string[] referencias = [.. ArquivosDoEsquema.SelectMany(static arquivo => SubesquemasNomeados(Esquema(arquivo), arquivo))
            .Select(static par => par.Caminho)
            .Where(static caminho => caminho.EndsWith("Id", StringComparison.Ordinal) || caminho.EndsWith("Ids", StringComparison.Ordinal))];

        referencias.Should().Equal(ReferenciaAoModeloDaExigencia);
    }

    [Fact(DisplayName = "Toda propriedade e toda definição do esquema tem título e descrição")]
    public void Esquema_DescreveCadaPropriedadeEmPortugues()
    {
        string[] semDescricao = [.. ArquivosDoEsquema.SelectMany(static arquivo => SemTituloOuDescricao(arquivo))];

        semDescricao.Should().BeEmpty();
    }

    private static IEnumerable<string> SemTituloOuDescricao(string arquivo)
    {
        JsonNode raiz = Esquema(arquivo);
        IEnumerable<(string Caminho, JsonNode No)> nomeados = SubesquemasNomeados(raiz, arquivo).Prepend((arquivo, raiz));
        return nomeados.Where(par => Texto(par.No, "title", arquivo) is null || Texto(par.No, "description", arquivo) is null)
            .Select(static par => par.Caminho);
    }

    private static string? Texto(JsonNode subesquema, string campo, string arquivo)
    {
        string? proprio = subesquema[campo]?.GetValue<string>();
        string? alvo = subesquema["$ref"]?.GetValue<string>();
        string? texto = string.IsNullOrWhiteSpace(proprio) && alvo is not null
            ? ResolverReferencia(arquivo, alvo)[campo]?.GetValue<string>()
            : proprio;
        return string.IsNullOrWhiteSpace(texto) ? null : texto;
    }

    private static IEnumerable<(string Caminho, JsonNode No)> SubesquemasNomeados(JsonNode no, string caminho) =>
        Filhos(no, caminho).SelectMany(par => SubesquemasNomeados(par.No, par.Caminho).Prepend(par))
            .Concat(no["items"] is JsonObject itens ? SubesquemasNomeados(itens, caminho) : []);

    private static IEnumerable<(string Caminho, JsonNode No)> Filhos(JsonNode no, string caminho) =>
        new[] { "properties", "$defs" }.Select(secao => no[secao]).OfType<JsonObject>().SelectMany(static objeto => objeto)
            .Select(par => ($"{caminho}/{par.Key}", par.Value!));
}
