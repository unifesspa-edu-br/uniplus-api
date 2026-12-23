namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Lê as fases e etapas de uma versão congelada.</summary>
internal static class FasesNoEnvelope
{
    internal static IReadOnlyList<FaseDaVersaoPublicada> Das(string? congelado) => Ler(congelado).Fases;

    internal static UnidadeDaFase? DaFase(string? congelado, Guid faseId) =>
        Unidade(Ler(congelado).Fases.FirstOrDefault(f => f.Id == faseId));

    internal static UnidadeDaFase? DaEtapa(string? congelado, Guid etapaId)
    {
        (List<FaseDaVersaoPublicada> Fases, List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> Etapas) leitura = Ler(congelado);
        string? codigo = leitura.Etapas.FirstOrDefault(e => e.Etapa.Id == etapaId).FaseCodigo;
        return codigo is null ? null : Unidade(leitura.Fases.FirstOrDefault(f => string.Equals(f.Codigo, codigo, StringComparison.Ordinal)));
    }

    /// <summary>A unidade da fase que declara a publicação prevista, ou da fase que contém a etapa que a declara.</summary>
    internal static UnidadeDaFase? DoItemPrevisto(string? congelado, Guid itemPrevistoId)
    {
        if (congelado is null)
        {
            return null;
        }

        (Guid? fase, Guid? etapa) = QuemDeclara(congelado, itemPrevistoId);

        return fase is { } faseId ? DaFase(congelado, faseId)
            : etapa is { } etapaId ? DaEtapa(congelado, etapaId)
            : null;
    }

    private static (Guid? Fase, Guid? Etapa) QuemDeclara(string congelado, Guid itemPrevistoId)
    {
        LeitorEnvelope leitor = new();
        JsonObject versao = LerObjetoRaiz(leitor, congelado);
        JsonArray etapas = leitor.Array(versao, "etapas", "$");
        JsonObject cronograma = leitor.Objeto(versao, "cronogramaFases", "$");
        JsonArray fases = leitor.Array(cronograma, "fases", "cronogramaFases");
        Guid? fase = QuemDeclara(leitor, fases, "cronogramaFases.fases", itemPrevistoId);
        Guid? etapa = QuemDeclara(leitor, etapas, "etapas", itemPrevistoId);
        ExigirLeituraSemFalha(leitor);

        return (fase, etapa);
    }

    private static Guid? QuemDeclara(LeitorEnvelope leitor, JsonArray lugares, string caminho, Guid itemPrevistoId)
    {
        for (int i = 0; !leitor.Falhou && i < lugares.Count; i++)
        {
            JsonObject lugar = leitor.ItemObjeto(lugares, i, caminho);
            if (Declara(leitor, lugar, $"{caminho}[{i}]", itemPrevistoId))
            {
                return leitor.Identificador(lugar, "id", $"{caminho}[{i}]");
            }
        }

        return null;
    }

    private static bool Declara(LeitorEnvelope leitor, JsonObject lugar, string caminho, Guid itemPrevistoId)
    {
        JsonArray publicacoes = leitor.Array(lugar, "publicacoesPrevistas", caminho);
        bool declara = false;
        for (int i = 0; !leitor.Falhou && !declara && i < publicacoes.Count; i++)
        {
            JsonObject publicacao = leitor.ItemObjeto(publicacoes, i, $"{caminho}.publicacoesPrevistas");
            declara = leitor.Identificador(publicacao, "id", $"{caminho}.publicacoesPrevistas[{i}]") == itemPrevistoId;
        }

        return declara && !leitor.Falhou;
    }

    private static UnidadeDaFase? Unidade(FaseDaVersaoPublicada? fase) =>
        fase?.UnidadeResponsavelOrigemId is { } unidade ? new UnidadeDaFase(fase.Id, unidade) : null;

    private static (List<FaseDaVersaoPublicada> Fases, List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> Etapas) Ler(string? texto)
    {
        if (texto is null)
        {
            return ([], []);
        }

        return LerPresente(texto);
    }

    private static (List<FaseDaVersaoPublicada> Fases, List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> Etapas) LerPresente(string texto)
    {
        LeitorEnvelope leitor = new();
        JsonObject envelope = LerObjetoRaiz(leitor, texto);
        JsonArray etapasArray = leitor.Array(envelope, "etapas", "$");
        List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> etapas = LerEtapas(leitor, etapasArray);
        JsonObject cronograma = leitor.Objeto(envelope, "cronogramaFases", "$");
        JsonArray fasesArray = leitor.Array(cronograma, "fases", "cronogramaFases");
        List<FaseDaVersaoPublicada> fases = LerFases(leitor, fasesArray, etapas);
        ExigirLeituraSemFalha(leitor);

        return (fases, etapas);
    }

    private static void ExigirLeituraSemFalha(LeitorEnvelope leitor)
    {
        if (leitor.Falhou)
        {
            throw new PayloadForaDoPerfilCanonicoException(leitor.Erro.Message);
        }
    }

    private static JsonObject LerObjetoRaiz(LeitorEnvelope leitor, string texto)
    {
        try
        {
            return JsonNode.Parse(texto) as JsonObject ?? leitor.Malformado<JsonObject>("$", "esperado um objeto.");
        }
        catch (JsonException)
        {
            return leitor.Malformado<JsonObject>("$", "JSON inválido.");
        }
    }

    private static List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> LerEtapas(LeitorEnvelope leitor, JsonArray array)
    {
        List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> etapas = [];
        for (int i = 0; !leitor.Falhou && i < array.Count; i++)
        {
            JsonObject item = leitor.ItemObjeto(array, i, "etapas");
            AdicionarEtapa(leitor, item, $"etapas[{i}]", etapas);
        }

        return etapas;
    }

    private static void AdicionarEtapa(
        LeitorEnvelope leitor, JsonObject item, string caminho, List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> etapas)
    {
        Guid id = leitor.Identificador(item, "id", caminho);
        string nome = leitor.TextoNaoVazio(item, "nome", caminho, LimitesDoEnvelope.EtapaNome);
        string? codigo = leitor.TextoOpcional(item, "faseCodigo", caminho, LimitesDoEnvelope.FaseCodigo);
        JanelaDeTempo periodo = LerPeriodo(leitor, item, caminho);
        if (!leitor.Falhou)
        {
            etapas.Add((new EtapaDaVersaoPublicada(id, nome, periodo), codigo));
        }
    }

    private static List<FaseDaVersaoPublicada> LerFases(
        LeitorEnvelope leitor, JsonArray array, List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> etapas)
    {
        List<FaseDaVersaoPublicada> fases = [];
        for (int i = 0; !leitor.Falhou && i < array.Count; i++)
        {
            JsonObject item = leitor.ItemObjeto(array, i, "cronogramaFases.fases");
            FaseDaVersaoPublicada? fase = LerFase(leitor, item, $"cronogramaFases.fases[{i}]", etapas);
            if (fase is not null)
            {
                fases.Add(fase);
            }
        }

        return fases;
    }

    private static FaseDaVersaoPublicada? LerFase(
        LeitorEnvelope leitor, JsonObject item, string caminho, List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> etapas)
    {
        FaseDaVersaoPublicada fase = LerCamposDaFase(leitor, item, caminho);

        return leitor.Falhou ? null : fase with { Etapas = EtapasDaFase(etapas, fase), DefinitivosProprios = LerDefinitivos(leitor, item, caminho, fase.TipoFaseOrigemId) };
    }

    private static FaseDaVersaoPublicada LerCamposDaFase(LeitorEnvelope leitor, JsonObject item, string caminho) =>
        new()
        {
            Id = leitor.Identificador(item, "id", caminho),
            TipoFaseOrigemId = leitor.Identificador(item, "tipoFaseOrigemId", caminho),
            Codigo = leitor.TextoNaoVazio(item, "codigo", caminho, LimitesDoEnvelope.FaseCodigo),
            Chave = leitor.TextoOpcional(item, "chave", caminho, ChaveLocal.ComprimentoMaximo),
            TipoFaseNome = leitor.TextoNaoVazio(item, "tipoFaseNome", caminho, LimitesDoEnvelope.TipoFaseNome),
            UnidadeResponsavelOrigemId = LeituraDoCronograma.LerUnidadeResponsavel(leitor, item, caminho)?.OrigemId,
            Periodo = LerPeriodo(leitor, item, caminho),
            ColetaInscricao = leitor.Booleano(item, "coletaInscricao", caminho),
            Posicao = new(leitor.Inteiro(item, "ordem", caminho), leitor.Booleano(item, "noMesmoMomentoDaAnterior", caminho)),
        };

    private static List<EtapaDaVersaoPublicada> EtapasDaFase(List<(EtapaDaVersaoPublicada Etapa, string? FaseCodigo)> etapas, FaseDaVersaoPublicada fase) =>
        [.. etapas.Where(e => string.Equals(e.FaseCodigo, fase.Codigo, StringComparison.Ordinal)).Select(static e => e.Etapa)];

    // Os resultados definitivos que a fase mesma publica, pela identidade do item (a fase de origem, o tipo de ato e o papel),
    // que é como o ato publicado os reconhece de uma versão para outra.
    private static List<IdentidadeDoItemDoEdital> LerDefinitivos(LeitorEnvelope leitor, JsonObject item, string caminho, Guid tipoFaseOrigemId)
    {
        JsonArray publicacoes = leitor.Array(item, "publicacoesPrevistas", caminho);
        List<IdentidadeDoItemDoEdital> definitivos = [];
        for (int i = 0; !leitor.Falhou && i < publicacoes.Count; i++)
        {
            JsonObject publicacao = leitor.ItemObjeto(publicacoes, i, $"{caminho}.publicacoesPrevistas");
            if (LerDefinitivo(leitor, publicacao, $"{caminho}.publicacoesPrevistas[{i}]", tipoFaseOrigemId) is { } definitivo)
            {
                definitivos.Add(definitivo);
            }
        }

        return definitivos;
    }

    private static IdentidadeDoItemDoEdital? LerDefinitivo(LeitorEnvelope leitor, JsonObject publicacao, string caminho, Guid tipoFaseOrigemId)
    {
        string codigo = leitor.TextoNaoVazio(publicacao, "atoCodigo", caminho, LimitesDoEnvelope.TipoAtoCodigo);
        PapelDaPublicacaoPrevista? papel = leitor.CodigoDeContratoOpcional<PapelDaPublicacaoPrevista>(publicacao, "papel", caminho);

        return !leitor.Falhou && papel == PapelDaPublicacaoPrevista.Definitivo
            ? IdentidadeDoItemDoEdital.DaFase(tipoFaseOrigemId, codigo, papel)
            : null;
    }

    private static JanelaDeTempo LerPeriodo(LeitorEnvelope leitor, JsonObject item, string caminho) =>
        new(leitor.InstanteOpcional(item, "inicio", caminho), leitor.InstanteOpcional(item, "fim", caminho));
}
