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
/// O documento em que uma regra reúne «Foto» e «RG», ou em que o documento e a regra têm só «Foto». Por padrão a fase da «Foto» não
/// existe e o «RG» é pedido conforme um dado do membro do grupo; os parâmetros trocam a situação da foto, põem no formulário um
/// defeito e trocam o grupo que a regra declara, para os testes da recusa do grupo de repetição. Serve à análise da retificação e
/// ao rascunho de processo novo.
/// </summary>
internal static class FotoERgReunidosDeTeste
{
    public const string FaseDaFoto = "/documentosExigidos/exigencias/0/faseChave";
    public const string CondicaoDoRg = "/documentosExigidos/exigencias/1/condicoes/0/0/codigoDoDado";
    public const string Membro = "NOME_DA_PESSOA";
    public const string Grupo = "PESSOAS_DA_FAMILIA";
    public const string FormularioDaFamilia = "ZZZ_FAMILIA";
    public const string TipoDaFaseRecusada = "TIPO_FORA_DO_CATALOGO";
    private const string FaseRecusada = "fase_recusada";

    public enum DefeitoDoFormulario
    {
        Nenhum,
        MinimoAcimaDoMaximo,
        FaseForaDoCronograma,
    }

    public enum SituacaoDaFoto
    {
        FaseInexistente,
        ValidaNoFormularioDaFamilia,
        NoFormularioDeFaseRecusada,
    }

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

    public static JsonObject Montar(JsonObject publicado, bool repete, string grupo = Grupo,
        SituacaoDaFoto situacaoDaFoto = SituacaoDaFoto.FaseInexistente, bool rgComCondicao = true, DefeitoDoFormulario defeito = DefeitoDoFormulario.Nenhum,
        bool somenteFoto = false)
    {
        JsonObject enviado = (JsonObject)publicado.DeepClone();
        if (situacaoDaFoto == SituacaoDaFoto.NoFormularioDeFaseRecusada)
        {
            IncluirFaseRecusada(enviado);
        }

        IncluirFormularioComGrupo(enviado, defeito, situacaoDaFoto);

        JsonArray exigencias = enviado["documentosExigidos"]!["exigencias"]!.AsArray();
        JsonArray regras = enviado["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray();

        JsonObject foto = (JsonObject)exigencias[0]!.DeepClone();
        JsonObject rg = (JsonObject)exigencias[0]!.DeepClone();
        foto["chave"] = "foto";
        if (situacaoDaFoto == SituacaoDaFoto.FaseInexistente)
        {
            foto["faseChave"] = "fase_inexistente";
        }

        if (situacaoDaFoto is SituacaoDaFoto.ValidaNoFormularioDaFamilia or SituacaoDaFoto.NoFormularioDeFaseRecusada)
        {
            foto["formularioCodigo"] = FormularioDaFamilia;
        }

        exigencias.Clear();
        exigencias.Add(foto);
        if (!somenteFoto)
        {
            (rg["chave"], rg["aplicabilidade"]) = ("rg", rgComCondicao ? "CONDICIONAL" : "GERAL");
            rg["formularioCodigo"] = FormularioDaFamilia;
            if (rgComCondicao)
            {
                rg["condicoes"] = JsonNode.Parse($$"""[[{"codigoDoDado":"{{Membro}}","operador":"IGUAL","valor":true}]]""");
            }

            exigencias.Add(rg);
        }

        string itensDaRegra = somenteFoto
            ? """[{"forma":"DOCUMENTO","exigenciaChave":"foto"}]"""
            : """[{"forma":"DOCUMENTO","exigenciaChave":"foto"},{"forma":"DOCUMENTO","exigenciaChave":"rg"}]""";
        regras.Clear();
        regras.Add(repete
            ? JsonNode.Parse($$"""
                {"forma":"TODOS_OS_ITENS","grupoDoFormularioParaRepeticao":"{{grupo}}","itens":{{itensDaRegra}}}
                """)
            : JsonNode.Parse($$"""
                {"forma":"TODOS_OS_ITENS","itens":{{itensDaRegra}}}
                """));
        return enviado;
    }

    // A fase acrescentada tem tipo fora do catálogo: a leitura recusa a fase, e o formulário ligado a ela é cortado sem causa própria.
    public static void IncluirFaseRecusada(JsonObject enviado) =>
        enviado["cronograma"]!["fases"]!.AsArray().Add(new JsonObject
        {
            ["chave"] = FaseRecusada,
            ["tipoFaseCodigo"] = TipoDaFaseRecusada,
            ["unidadeResponsavelCodigo"] = "CEPS",
        });

    // O formulário leva sempre o grupo padrão, para a regra poder declarar outro grupo — o que não existe no processo.
    public static void IncluirFormularioComGrupo(JsonObject enviado, DefeitoDoFormulario defeito, SituacaoDaFoto situacaoDaFoto)
    {
        JsonObject obrigatoriedadeSempre = new() { ["tipo"] = "SEMPRE" };
        JsonObject subitem = new() { ["codigoDoDado"] = Membro, ["ordem"] = 0, ["rotulo"] = "Nome", ["obrigatoriedade"] = obrigatoriedadeSempre };
        (int minimo, int maximo) = defeito == DefeitoDoFormulario.MinimoAcimaDoMaximo ? (3, 2) : (0, 5);
        JsonObject grupo = new()
        {
            ["codigo"] = Grupo,
            ["paginaCodigo"] = "DADOS",
            ["ordem"] = 0,
            ["rotulo"] = "Pessoas da família",
            ["minimo"] = minimo,
            ["maximo"] = maximo,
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
        formulario["faseChave"] = defeito == DefeitoDoFormulario.FaseForaDoCronograma
            ? "fase_fora_do_cronograma"
            : situacaoDaFoto == SituacaoDaFoto.NoFormularioDeFaseRecusada
                ? FaseRecusada
                : enviado["cronograma"]!["fases"]![0]!["chave"]!.DeepClone();
        enviado["formularios"]!.AsArray().Add(formulario);
    }
}
