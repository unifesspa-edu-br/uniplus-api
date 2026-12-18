namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Projeta no envelope os dados do edital: hashes e anexos, localidade, contagem de prazo, calendário de dias úteis,
/// identidade da unidade, tipos de ato e a apresentação dos pressupostos.
/// </summary>
internal static class SerializacaoDoEdital
{
    internal static JsonArray SerializarApresentacaoDosPressupostos(IReadOnlyDictionary<string, ApresentacaoDoDado>? apresentacao) =>
        new([.. (apresentacao ?? new Dictionary<string, ApresentacaoDoDado>(StringComparer.Ordinal)).Values
            .OrderBy(static a => a.DadoCodigo, StringComparer.Ordinal)
            .Select(static a => (JsonNode?)new JsonObject
            {
                ["codigoDoDado"] = a.DadoCodigo,
                ["rotulo"] = HashCanonicalComputer.NormalizeNfc(a.Rotulo),
                ["tipoDeCampo"] = a.TipoDeCampo?.Codigo(),
            })]);

    internal static JsonArray SerializarTiposDeAto(IReadOnlyDictionary<string, TipoDeAtoCongelado>? tipos) =>
        new([.. (tipos ?? new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal)).Values
            .OrderBy(static t => HashCanonicalComputer.NormalizeNfc(t.Codigo), StringComparer.Ordinal)
            .Select(static t => (JsonNode?)new JsonObject
            {
                ["codigo"] = HashCanonicalComputer.NormalizeNfc(t.Codigo),
                ["nome"] = HashCanonicalComputer.NormalizeNfc(t.Nome),
                ["unicoPorObjeto"] = t.UnicoPorObjeto,
                ["ehResultado"] = t.EhResultado,
                ["congelaConfiguracao"] = t.CongelaConfiguracao,
            })]);

    internal static JsonObject SerializarLocalidade(ProcessoSeletivo processo, string fusoHorario)
    {
        LocalidadeRegente localidade = processo.Localidade
            ?? throw new InvalidOperationException("O processo conferido sempre tem a localidade que rege a contagem dos prazos.");

        return new()
        {
            ["codigoIbge"] = localidade.CodigoIbge,
            ["nome"] = HashCanonicalComputer.NormalizeNfc(localidade.Nome),
            ["uf"] = localidade.Uf,
            ["fusoHorario"] = fusoHorario,
        };
    }

    internal static JsonObject SerializarAlgoritmoContagemPrazo(ProcessoSeletivo processo)
    {
        if (processo.AlgoritmoContagemPrazo is not { } algoritmo)
        {
            return new JsonObject { ["presente"] = false };
        }

        return new JsonObject
        {
            ["presente"] = true,
            ["codigo"] = algoritmo.Codigo,
            ["versao"] = algoritmo.Versao,
            ["hash"] = algoritmo.Hash,
        };
    }

    internal static JsonObject SerializarCalendarioDiasUteis(CalendarioDiasUteisCongelado? calendario)
    {
        if (calendario is null)
        {
            return new JsonObject { ["presente"] = false };
        }

        return SerializarCalendarioPresente(calendario);
    }

    private static JsonObject SerializarCalendarioPresente(CalendarioDiasUteisCongelado calendario)
    {
        JsonObject bloco = new()
        {
            ["presente"] = true,
            ["origemId"] = calendario.OrigemId,
            ["versaoDoCalendario"] = HashCanonicalComputer.NormalizeNfc(calendario.VersaoDoCalendario),
            ["diasNaoUteis"] = new JsonArray([.. CalendarioDiasUteisCongelado.Ordenar(calendario.DiasNaoUteis).Select(SerializarDiaNaoUtil)]),
        };
        CoberturaDoCalendarioNoDocumentoPublicado.Acrescentar(bloco, calendario.Cobertura);
        return bloco;
    }

    private static JsonNode SerializarDiaNaoUtil(DiaNaoUtilCongelado dia)
    {
        JsonObject objeto = CamposDoDiaNaoUtil(dia);
        ContextoDosRotulos.Acrescentar(objeto, "abrangencia", dia.Abrangencia);
        return objeto;
    }

    private static JsonObject CamposDoDiaNaoUtil(DiaNaoUtilCongelado dia) => new()
    {
        ["data"] = dia.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ["abrangencia"] = dia.Abrangencia.Codigo(),
        ["municipioIbge"] = dia.MunicipioIbge,
        ["municipioNome"] = dia.MunicipioNome is { } nome ? HashCanonicalComputer.NormalizeNfc(nome) : null,
        ["uf"] = dia.Uf,
    };

    internal static JsonObject SerializarIdentidadesUnidade(Guid origemId, UnidadeAdministradoraSnapshot unidade) => new()
    {
        ["administradora"] = new JsonObject
        {
            ["origemId"] = origemId,
            ["sigla"] = HashCanonicalComputer.NormalizeNfc(unidade.Sigla),
            ["codigo"] = HashCanonicalComputer.NormalizeNfc(unidade.Codigo),
            ["identificadorNoEnderecoWeb"] = HashCanonicalComputer.NormalizeNfc(unidade.IdentificadorNoEnderecoWeb),
            ["nome"] = HashCanonicalComputer.NormalizeNfc(unidade.Nome),
            ["tipo"] = HashCanonicalComputer.NormalizeNfc(unidade.Tipo),
            ["cidadeCodigoIbge"] = TextoCanonicoOpcional(unidade.CidadeCodigoIbge),
            ["cidadeNome"] = TextoCanonicoOpcional(unidade.CidadeNome),
            ["cidadeUf"] = TextoCanonicoOpcional(unidade.CidadeUf),
        },
    };

    private static string? TextoCanonicoOpcional(string? texto) => texto is null ? null : HashCanonicalComputer.NormalizeNfc(texto);

    internal static JsonObject SerializarHashesEdital(DadosEdital dados, string hashEdital) => new()
    {
        ["documentoEditalId"] = dados.DocumentoEditalId,
        ["hashSha256"] = hashEdital,
        ["anexos"] = new JsonArray([.. dados.Anexos.Select(SerializarAnexo)]),
    };

    private static JsonObject SerializarAnexo(AnexoDoEdital anexo) => new()
    {
        ["anexoId"] = anexo.Id,
        ["documentoId"] = anexo.DocumentoId,
        ["nomeArquivo"] = HashCanonicalComputer.NormalizeNfc(anexo.NomeArquivo),
        ["tipoDeMidia"] = anexo.TipoDeMidia,
        ["tamanhoBytes"] = anexo.TamanhoBytes,
        ["hashSha256"] = anexo.HashSha256,
    };
}
