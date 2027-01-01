namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O documento em que uma só regra reúne «Foto», com fase que não existe, e «RG», pedido conforme um dado do membro do grupo
/// do formulário. Serve à análise da retificação e ao rascunho de processo novo.
/// </summary>
internal static class FotoERgReunidosDeTeste
{
    public const string FaseDaFoto = "/documentosExigidos/exigencias/0/faseChave";
    public const string CondicaoDoRg = "/documentosExigidos/exigencias/1/condicoes/0/0/codigoDoDado";
    private const string Membro = "NOME_DA_PESSOA";
    private const string Grupo = "PESSOAS_DA_FAMILIA";
    private const string FormularioDaFamilia = "ZZZ_FAMILIA";

    public static DadoCandidatoView DadoDeMembro() =>
        DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL") with
        {
            Id = Guid.CreateVersion7(),
            Codigo = Membro,
            Binding = $"CAMPO_FORMULARIO:{Membro}",
            Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")),
            ProtecaoAprovada = true,
            PontoResolucao = "INSCRICAO",
        };

    public static JsonObject Montar(JsonObject publicado, bool repete)
    {
        JsonObject enviado = (JsonObject)publicado.DeepClone();
        IncluirFormularioComGrupo(enviado);

        JsonArray exigencias = enviado["documentosExigidos"]!["exigencias"]!.AsArray();
        JsonArray regras = enviado["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray();

        JsonObject foto = (JsonObject)exigencias[0]!.DeepClone();
        JsonObject rg = (JsonObject)exigencias[0]!.DeepClone();
        (foto["chave"], foto["faseChave"]) = ("foto", "fase_inexistente");
        (rg["chave"], rg["aplicabilidade"]) = ("rg", "CONDICIONAL");
        rg["formularioCodigo"] = FormularioDaFamilia;
        rg["condicoes"] = JsonNode.Parse($$"""[[{"codigoDoDado":"{{Membro}}","operador":"IGUAL","valor":true}]]""");

        exigencias.Clear();
        exigencias.Add(foto);
        exigencias.Add(rg);

        regras.Clear();
        regras.Add(repete
            ? JsonNode.Parse($$"""
                {"forma":"TODOS_OS_ITENS","grupoDoFormularioParaRepeticao":"{{Grupo}}","itens":[{"forma":"DOCUMENTO","exigenciaChave":"foto"},{"forma":"DOCUMENTO","exigenciaChave":"rg"}]}
                """)
            : JsonNode.Parse("""
                {"forma":"TODOS_OS_ITENS","itens":[{"forma":"DOCUMENTO","exigenciaChave":"foto"},{"forma":"DOCUMENTO","exigenciaChave":"rg"}]}
                """));
        return enviado;
    }

    private static void IncluirFormularioComGrupo(JsonObject enviado)
    {
        JsonObject obrigatoriedadeSempre = new() { ["tipo"] = "SEMPRE" };
        JsonObject subitem = new() { ["codigoDoDado"] = Membro, ["ordem"] = 0, ["rotulo"] = "Nome", ["obrigatoriedade"] = obrigatoriedadeSempre };
        JsonObject grupo = new()
        {
            ["codigo"] = Grupo,
            ["paginaCodigo"] = "DADOS",
            ["ordem"] = 0,
            ["rotulo"] = "Pessoas da família",
            ["minimo"] = 0,
            ["maximo"] = 5,
            ["incluiCandidato"] = false,
            ["obrigatoriedade"] = new JsonObject { ["tipo"] = "NUNCA" },
            ["subitens"] = new JsonArray(subitem),
        };
        JsonObject formulario = new()
        {
            ["codigo"] = FormularioDaFamilia,
            ["obrigatorio"] = true,
            ["titulo"] = "Família",
            ["paginas"] = new JsonArray(
                new JsonObject { ["codigo"] = "DADOS", ["tipo"] = "SECAO", ["titulo"] = "Dados" },
                new JsonObject { ["codigo"] = "REVISAO", ["tipo"] = "BLOCO", ["bloco"] = "REVISAO_E_ACEITE", ["titulo"] = "Revisão" }),
            ["grupos"] = new JsonArray(grupo),
        };
        formulario["faseChave"] = enviado["cronograma"]!["fases"]![0]!["chave"]!.DeepClone();
        enviado["formularios"]!.AsArray().Add(formulario);
    }
}
