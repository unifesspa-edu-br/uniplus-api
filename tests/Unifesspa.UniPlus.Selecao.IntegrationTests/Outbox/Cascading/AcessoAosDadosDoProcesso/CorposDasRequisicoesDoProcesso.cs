namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Globalization;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os corpos das requisições administrativas que montam o processo do cenário: os itens do formulário de inscrição,
/// cada exigência de documento e o ato que publica o processo.
/// </summary>
internal static class CorposDasRequisicoesDoProcesso
{
    private static readonly int PrimeiraOrdem = ConjuntoBasicoDaInscricao.Itens.Count;

    public static object ItensDoFormulario(string dadoDoGrupo) => new
    {
        itens = new object[] { ItemDoDadoSensivel() },
        grupos = new object[] { GrupoDeResponsaveis(dadoDoGrupo) },
    };

    public static object RegraDeDocumento(Guid faseId, Guid tipoDocumentoId, string[] comprova) => new
    {
        forma = "DOCUMENTO",
        documento = new
        {
            tipoDocumento = new { id = tipoDocumentoId },
            momento = new { faseId, formularioCodigo = "INSCRICAO" },
            aplicabilidade = new { tipo = "GERAL", condicoes = Array.Empty<object>() },
            indeferimento = new { obrigatorio = false, basesLegais = Array.Empty<object>() },
            requisitos = RequisitosDoDocumentoDeTeste.QualquerFormatoEmJson,
            dadosComprovados = comprova,
        },
    };

    public static object CorpoDoAto(Guid documentoId) => new
    {
        numero = "001/2026",
        documentoEditalId = documentoId,
        ato = new
        {
            orgao = "CEPS",
            serie = "EDITAL",
            ano = 2026,
            dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            assinante = "Diretor do CEPS",
            tipoAtoCodigo = "EDITAL_ABERTURA",
        },
    };

    private static object ItemDoDadoSensivel() =>
        FormularioDeInscricaoHttp.Item(
            DadosDoCenario.Sensivel, PrimeiraOrdem, DadosDoCenario.Sensivel, "SIM_OU_NAO", "NUNCA", paginaCodigo: FormularioDeInscricaoHttp.Secao);

    private static object GrupoDeResponsaveis(string dadoDoGrupo) =>
        FormularioDeInscricaoHttp.Grupo(
            DadosDoCenario.GrupoDeResponsaveis, PrimeiraOrdem + 1, "Responsáveis legais", FormularioDeInscricaoHttp.Secao,
            [RgDoResponsavel(dadoDoGrupo)], new OcorrenciasDoGrupoInput(0, false, 3));

    private static object RgDoResponsavel(string dadoDoGrupo) =>
        FormularioDeInscricaoHttp.Item(dadoDoGrupo, 0, "RG do responsável", "TEXTO", "NUNCA");
}
