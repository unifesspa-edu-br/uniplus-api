namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>
/// O resultado preliminar da classificação do PSR, com o edital publicado em produção: dois dias úteis para recorrer, e o formulário
/// pede a justificativa e um termo.
/// </summary>
internal static class RecursoContraAClassificacaoDoPsr
{
    internal const string Formulario = "RECURSO_RESULTADO_FINAL_PRELIMINAR";
    internal const string Justificativa = "JUSTIFICATIVA_RECURSO_CLASSIFICACAO";
    internal const string Texto = "Peço a revisão da nota de redação usada no cálculo.";
    internal const string ChaveDaBancaDeRecursos = "banca_recursos_resultado_final";
    internal static readonly Guid FaseDoResultadoFinal = Guid.Parse("f45e0000-0000-7000-8000-000000000009");
    internal static readonly DateTimeOffset PublicadoEm = new(2027, 1, 26, 21, 0, 0, TimeSpan.Zero);
    internal static readonly DateTimeOffset Fim = new(2027, 1, 29, 3, 0, 0, TimeSpan.Zero);

    internal static DecisaoContestadaDto Classificacao { get; } =
        new(FaseDoResultadoFinal, null, "CLASSIFICACAO", null, null);

    /// <summary>A mesma decisão, como o recurso e o julgamento a guardam.</summary>
    internal static DecisaoContestada DecisaoDaClassificacao { get; } = DecisaoContestada.Criar(
        LugarDaDecisao.DaFase(FaseDoResultadoFinal), TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null);

    private static AceiteDeTermoInput Ciencia { get; } = new(
        Formulario, "CIENCIA_RECURSO_ADMINISTRATIVO", Guid.Parse("01a26232-ae39-7b5f-8f26-deea7f695f93"),
        "823b0d9e23dff755b8be59c4d93198aae8a43e6c5aafa5d349cad13a8aed1448");

    internal static RecursoRequest Pedido(string? texto = Texto, bool aceita = true, params DecisaoContestadaDto[] decisoes) => new(
        decisoes.Length > 0 ? decisoes : [Classificacao],
        texto is null ? null : new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [Justificativa] = JsonSerializer.SerializeToElement(texto) },
        null,
        aceita ? [Ciencia] : []);

    /// <summary>A primeira versão do processo, com os bytes publicados em produção.</summary>
    internal static VersaoConfiguracao Edital(Guid processoId, byte[] publicado)
    {
        string hash = JsonNode.Parse(publicado)!["hashesEdital"]!["hashSha256"]!.GetValue<string>();

        return VersaoConfiguracao.Abrir(
            processoId, new DocumentoCongelado(publicado, "0.0.59", PerfilCanonicoV1.Instancia.Algoritmo, hash),
            Guid.CreateVersion7(), "usuario-ficticio", PublicadoEm.AddMonths(-2));
    }

    /// <summary>O edital publicado sem a fase de homologação das inscrições.</summary>
    internal static byte[] SemHomologacao(byte[] publicado)
    {
        JsonObject edital = JsonNode.Parse(publicado)!.AsObject();
        JsonArray fases = edital["cronogramaFases"]!["fases"]!.AsArray();
        fases.Remove(fases.Single(static fase => fase!["regraDeHomologacao"] is not null));

        return PerfilCanonicoV1.Instancia.Serializar(edital);
    }

    /// <summary>
    /// O edital publicado com uma banca de recursos do resultado final para cada identificador, todas iguais à que ele declara a não
    /// ser pela chave. Sem identificador, a fase fica sem banca.
    /// </summary>
    internal static byte[] ComBancasDeRecurso(byte[] publicado, params Guid[] bancas)
    {
        if (JsonNode.Parse(publicado) is not JsonObject edital || edital["cronogramaFases"]?["fases"] is not JsonArray fases)
        {
            throw new InvalidOperationException("O edital publicado não tem fases.");
        }

        JsonObject fase = fases.OfType<JsonObject>().Single(static fase => fase["codigo"]?.GetValue<string>() == "RESULTADO_FINAL");
        JsonNode declarada = (fase["bancasRequeridas"] as JsonArray)?.Single() ?? throw new InvalidOperationException("O resultado final não tem banca.");
        fase["bancasRequeridas"] = new JsonArray([.. bancas.Select((id, indice) => Copia(declarada, id, indice))]);

        return PerfilCanonicoV1.Instancia.Serializar(edital);
    }

    /// <summary>O edital publicado com a banca de recursos do resultado final decidindo por ato individual, sem votação.</summary>
    internal static byte[] ComDecisaoPorUmaSoPessoa(byte[] publicado)
    {
        JsonObject edital = JsonNode.Parse(publicado)!.AsObject();
        JsonObject fase = edital["cronogramaFases"]!["fases"]!.AsArray().OfType<JsonObject>()
            .Single(static fase => fase["codigo"]?.GetValue<string>() == "RESULTADO_FINAL");
        JsonObject regra = fase["bancasRequeridas"]!.AsArray().OfType<JsonObject>().Single()["regraDeDeliberacao"]!.AsObject();
        regra["modo"] = ModoDeDeliberacao.AtoIndividual.Codigo();
        foreach (string campo in (string[])["quorum", "criterio", "desempate", "encerramento", "semUnanimidade"])
        {
            regra[campo] = null;
        }

        return PerfilCanonicoV1.Instancia.Serializar(edital);
    }

    private static JsonNode Copia(JsonNode declarada, Guid id, int indice)
    {
        JsonNode banca = declarada.DeepClone();
        banca["id"] = id.ToString();
        banca["posicaoNoTipo"] = indice + 1;
        if (indice > 0) { banca["chave"] = $"{ChaveDaBancaDeRecursos}_{indice + 1}"; }
        return banca;
    }

    internal static AtoDoProcesso ResultadoPreliminar(
        VersaoConfiguracao versao, Guid documentoId, ContextoDaPublicacao? daChamada = null,
        (ConfiguracaoPublicada Configuracao, Guid Item)? outroItem = null)
    {
        ConfiguracaoPublicada configuracao = outroItem?.Configuracao ?? new EnvelopeCodec().Reidratar(versao).Value!.Configuracao;
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital
            .Dos(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas)[outroItem?.Item ?? ItemDoPreliminar(configuracao)];

        return AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), versao.ProcessoSeletivoId, "RESULTADO_CLASSIFICACAO", "Resultado da classificação", "5/2027", new DateOnly(2027, 1, 26),
                "Diretor do CEPS", "ceps", "psr-2027", documentoId, [],
                PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(item, PublicacaoDoItemDoEdital.PrimeiroCiclo, contexto: daChamada), AtoCorrigidoId: null, MotivoDaCorrecao: null),
            PublicadoEm).Value!;
    }

    internal static Guid ItemDoPreliminar(ConfiguracaoPublicada configuracao) =>
        configuracao.Cronograma.CronogramaFases.Select(static fase => fase.RegraRecurso?.ProdutoAncoraId).OfType<Guid>().Single();

    internal static PrazoDeRecurso Prazo(AtoDoProcesso ato, VersaoConfiguracao versao) =>
        PrazoDeRecurso.Abrir(ato, versao.Id, new(PublicadoEm, PublicadoEm.AddHours(6), Fim));
}
