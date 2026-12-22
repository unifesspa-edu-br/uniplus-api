namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Acrescenta, a um envelope escrito antes dessas declarações, as chaves da distribuição dos cadastros, da sessão e da liberação da declaração em cada banca, as da faixa e do vice em cada regra de deliberação, a da regra de divisão de votos em cada etapa, a da forma de abertura nos parâmetros de cada recurso, os vínculos da pré-análise nas etapas e nos formulários e o `admiteConferencia` falso no tipo de cada etapa, as bancas citadas em cada publicação prevista e o filtro de modalidades e os itens de conferência de cada banca que a versão atual exige, com null, falso ou lista vazia por ausência.</summary>
internal static class EnvelopeDaVersao0060ComDeclaracoesNulas
{
    internal static byte[] De(byte[] envelope)
    {
        JsonNode raiz = JsonNode.Parse(envelope)!;
        foreach (JsonObject fase in raiz["cronogramaFases"]!["fases"]!.AsArray().OfType<JsonObject>())
        {
            fase["etapaDePreAnaliseChave"] = null;
        }
        Acrescentar(raiz);

        return PerfilCanonicoV1.Instancia.Serializar((JsonObject)raiz);
    }

    /// <summary>Acrescenta só a chave do tipo da etapa, sem as declarações das bancas: o envelope fica com a falta que o teste quer provar.</summary>
    internal static byte[] ApenasComOTipoDaEtapaDaVersaoAtual(byte[] envelope)
    {
        JsonObject raiz = JsonNode.Parse(envelope)!.AsObject();
        foreach (JsonObject etapa in raiz["etapas"]!.AsArray().OfType<JsonObject>())
        {
            AcrescentarNoTipoDaEtapa(etapa);
            AcrescentarOsVinculosDaEtapa(etapa);
        }

        return PerfilCanonicoV1.Instancia.Serializar(raiz);
    }

    /// <summary>Retira da etapa as chaves introduzidas na versão 0.0.60, para reproduzir a etapa como a 0.0.59 a escrevia.</summary>
    internal static void RetirarAsChavesNovasDaEtapa(JsonObject etapa)
    {
        etapa.Remove("condicaoDoPublico");
        etapa["tipoEtapa"]!.AsObject().Remove("admiteConferencia");
        RetirarChaves(etapa, VinculosDaPreAnaliseNoEnvelope.DaEtapa("0.0.60").Append(RegraDeDivisaoDeVotosNoEnvelope.Chave));
        foreach (JsonObject produto in etapa["publicacoesPrevistas"]!.AsArray().OfType<JsonObject>())
        {
            RetirarChaves(produto, BancasDaPublicacaoPrevistaNoEnvelope.ChavesDaVersao("0.0.60"));
        }

        foreach (JsonObject banca in etapa["bancas"]!.AsArray().OfType<JsonObject>())
        {
            RetirarChaves(banca, ConferenciaDaBancaNoEnvelope.Chaves.Append(ImpedimentoDeQuemAvaliouNoEnvelope.Chave).Append(DistribuicaoDaBancaNoEnvelope.ChaveDoCriterio));
        }
    }

    private static void RetirarChaves(JsonObject objeto, IEnumerable<string> chaves)
    {
        foreach (string chave in chaves)
        {
            objeto.Remove(chave);
        }
    }

    private static void AcrescentarNoTipoDaEtapa(JsonObject etapa) => etapa["tipoEtapa"]!["admiteConferencia"] = false;

    private static void AcrescentarOsVinculosDaEtapa(JsonObject etapa)
    {
        foreach (string chave in VinculosDaPreAnaliseNoEnvelope.DaEtapa("0.0.60"))
        {
            etapa[chave] = null;
        }
    }

    private static void AcrescentarNosFormularios(string nome, JsonNode? filho)
    {
        if (nome != "formularios" || filho is not JsonArray formularios)
        {
            return;
        }

        foreach (JsonObject formulario in formularios.OfType<JsonObject>())
        {
            formulario[VinculosDaPreAnalise.CampoDaEtapaProdutora] = null;
            formulario[EnvioComCadastroEmAnaliseNoEnvelope.Chave] = null;
        }
    }

    private static void AcrescentarNasEtapas(string nome, JsonNode? filho)
    {
        if (nome != "etapas" || filho is not JsonArray etapas)
        {
            return;
        }

        foreach (JsonObject etapa in etapas.OfType<JsonObject>())
        {
            AcrescentarOsVinculosDaEtapa(etapa);
            AcrescentarNoTipoDaEtapa(etapa);
            etapa[RegraDeDivisaoDeVotosNoEnvelope.Chave] = null;
        }
    }

    private static void Acrescentar(JsonNode? no)
    {
        switch (no)
        {
            case JsonObject objeto:
                AcrescentarNoObjeto(objeto);
                break;
            case JsonArray lista:
                AcrescentarNaLista(lista);
                break;
        }
    }

    private static void AcrescentarNoObjeto(JsonObject objeto)
    {
        foreach ((string nome, JsonNode? filho) in objeto.ToArray())
        {
            AcrescentarNasBancas(nome, filho);
            AcrescentarNasPublicacoes(nome, filho);
            AcrescentarNasEtapas(nome, filho);
            AcrescentarNosFormularios(nome, filho);
            AcrescentarNaRegra(nome, filho);
            AcrescentarNosParametrosDoRecurso(nome, filho);
            Acrescentar(filho);
        }
    }

    private static void AcrescentarNaLista(JsonArray lista)
    {
        foreach (JsonNode? item in lista)
        {
            Acrescentar(item);
        }
    }

    private static void AcrescentarNaRegra(string nome, JsonNode? filho)
    {
        if (nome != "regraDeDeliberacao" || filho is not JsonObject regra)
        {
            return;
        }

        foreach (string chave in ComposicaoDaRegraNoEnvelope.Chaves)
        {
            regra[chave] = null;
        }
    }

    private static void AcrescentarNosParametrosDoRecurso(string nome, JsonNode? filho)
    {
        if (nome == "parametros" && filho is JsonObject parametros && parametros.ContainsKey("guardaDaVaga"))
        {
            parametros[FormaDeAberturaDoRecursoNoEnvelope.Chave] = null;
        }
    }

    private static void AcrescentarNasBancas(string nome, JsonNode? filho)
    {
        if (nome is not ("bancasRequeridas" or "bancas") || filho is not JsonArray bancas)
        {
            return;
        }

        foreach (JsonObject banca in bancas.OfType<JsonObject>())
        {
            AcrescentarNaBanca(banca);
        }
    }

    private static void AcrescentarNaBanca(JsonObject banca)
    {
        foreach (string chave in ChavesDaBancaNoEnvelope.ChavesDaDistribuicao.Concat(SessaoELiberacaoDaBancaNoEnvelope.Chaves))
        {
            banca[chave] = null;
        }

        banca[ImpedimentoDeQuemAvaliouNoEnvelope.Chave] = null;
        banca["filtroDeModalidadesDeclarado"] = false;
        banca["modalidadesDaConvocacao"] = new JsonArray();
        ItensDeConferenciaNoEnvelope.Escrever(banca, []);
    }

    private static void AcrescentarNasPublicacoes(string nome, JsonNode? filho)
    {
        if (nome != "publicacoesPrevistas" || filho is not JsonArray publicacoes)
        {
            return;
        }

        foreach (JsonObject publicacao in publicacoes.OfType<JsonObject>())
        {
            publicacao["bancaResponsavelChave"] = null;
            publicacao["bancaResponsavelId"] = null;
            publicacao["bancasQuePublicam"] = new JsonArray();
        }
    }
}
