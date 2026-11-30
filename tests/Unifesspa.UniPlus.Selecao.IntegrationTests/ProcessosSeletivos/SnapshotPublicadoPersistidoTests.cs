namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cobertura de integração (Postgres real via Testcontainers) do congelamento do snapshot de
/// publicação (congelamento dos parâmetros na publicação, UNI-REQ-0019, ADR-0100): re-hashear os
/// bytes lidos de volta do banco bate com o hash persistido pela app, os 40 blocos canônicos —
/// todos reais — estão presentes, e editar a configuração viva durante uma retificação aberta não
/// altera a versão já persistida.
/// </summary>
[Collection(PublicacaoSnapshotPersistenciaColecao.Nome)]
public sealed class SnapshotPublicadoPersistidoTests
{
    private readonly CenarioDeRetificacaoPersistida _cenario;

    private static readonly string[] BlocosEsperados =
    [
        "tipoProcesso", "periodo", "etapas", "vagas", "distribuicao", "modalidades", "ofertas",
        "atendimento", "fada", "criteriosDesempate", "classificacao", "hashesEdital",
        "documentosExigidos", "regrasDeComprovacao", "formularios", "ordemDeRemanejamento", "divulgacao",
        "cronogramaFases", "identidadesUnidade",
        // Coleta de dados, cálculos, dependências entre itens, versão das regras de cálculo e
        // conjunto de modalidades ofertadas.
        "dadosDosFormularios", "calculosDosDados", "dependenciasEntreItens", "versaoDasRegrasDeCalculo", "modalidadesOfertadas",
        // Taxa de inscrição e fundamentos de isenção — 25º bloco.
        "taxaInscricao",
        // UNI-REQ-0111: município que rege a contagem dos prazos e fuso aplicado — 26º bloco.
        "localidade",
        // UNI-REQ-0112: convenção de contagem declarada pelo certame — 27º bloco.
        "algoritmoContagemPrazo",
        // UNI-REQ-0080: calendário de dias úteis copiado por valor — 28º bloco.
        "calendarioDiasUteis",
        // Identificador legível: o endereço público do certame, congelado com a versão — 29º bloco.
        "identificadorLegivel",
        // Grupos repetíveis dos formulários (UNI-REQ-0146) — 30º bloco.
        "gruposDosFormularios",
        // Rótulo e tipo do catálogo dos fatos que as regras citam e nenhum formulário pergunta — 31º bloco.
        "dadosCitadosSemPergunta",
        // Quantos cursos o candidato escolhe na inscrição, dimensão do processo — 32º bloco.
        "opcoesDeCurso",
        // A classificação, congelada, de cada tipo de ato que o cronograma declara — 33º bloco.
        "tiposDeAto",
        "dadosCalculados", "provaPresencial", "motivosDeDecisao",
        // As chamadas com cadastro de reserva e quantas pessoas da reserva cada uma convoca por vaga.
        "cadastroDeReserva",
        // Como o edital prevê a manifestação de interesse: o código, ou nulo quando não prevista.
        "manifestacaoDeInteresse",
        // A declaração da importação do resultado: os relatórios pelo leiaute e a primeira fase depois dela.
        "importacaoDoResultado",
        "opcoesDosDados",
    ];

    public SnapshotPublicadoPersistidoTests(ProcessoSeletivoDbFixture fixture)
    {
        _cenario = new CenarioDeRetificacaoPersistida(fixture);
    }

    [Fact(DisplayName = "Snapshot_HashConfereAppEBanco — re-hashear os bytes lidos do banco bate com o hash persistido pela app")]
    public async Task Snapshot_HashConfereAppEBanco()
    {
        VersaoConfiguracao publicada = await PublicarAsync(nameof(Snapshot_HashConfereAppEBanco));

        await using UniPlusDbContext readContext = _cenario.CriarDbContext();
        VersaoConfiguracao versao = await CenarioDeRetificacaoPersistida.LerVersaoAsync(readContext, publicada.Id);

        string hashRecalculado = HashCanonicalComputer.ComputeSha256Hex(versao.ConfiguracaoCongeladaCanonica);

        hashRecalculado.Should().Be(versao.HashConfiguracao,
            "ADR-0100 §Confirmação: re-hashear os bytes persistidos deve bater com o hash calculado pela aplicação na publicação");
    }

    private async Task<VersaoConfiguracao> PublicarAsync(string nome) =>
        await _cenario.PublicarEPersistirAsync(CenarioDeRetificacaoPersistida.NovoProcessoConforme(nome));

    [Fact(DisplayName = "Snapshot_ContemBlocosCanonicos — os 40 blocos, todos reais, estão presentes")]
    public async Task Snapshot_ContemBlocosCanonicos()
    {
        VersaoConfiguracao publicada = await PublicarAsync(nameof(Snapshot_ContemBlocosCanonicos));

        await using UniPlusDbContext readContext = _cenario.CriarDbContext();
        VersaoConfiguracao versao = await CenarioDeRetificacaoPersistida.LerVersaoAsync(readContext, publicada.Id);

        JsonNode payload = JsonNode.Parse(versao.ConfiguracaoCongelada)!;

        ConferirBlocosCanonicos(payload.AsObject());
    }

    private static void ConferirBlocosCanonicos(JsonObject objeto)
    {
        objeto["nome"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();
        objeto.Select(static propriedade => propriedade.Key).Where(static chave => chave != "nome").Should().BeEquivalentTo(BlocosEsperados,
            "o envelope de abertura tem exatamente os blocos canônicos listados acima — nem mais, nem menos");

        ConferirBlocosReais(objeto);
    }

    private const string MotivoDosBlocosReais =
        "Os 40 blocos do documento congelado são todos reais: nenhum é marcador de bloco ainda não construído.";

    private static void ConferirBlocosReais(JsonObject objeto)
    {
        BlocosSemConstrucao(objeto).Should().BeEmpty(MotivoDosBlocosReais);
        ConferirConteudoDosBlocos(objeto);
    }

    private static string[] BlocosSemConstrucao(JsonObject objeto) => [.. objeto
        .Where(static kvp => kvp.Value is JsonObject bloco
            && bloco.TryGetPropertyValue("status", out JsonNode? status)
            && status?.GetValue<string>() == "nao_construido")
        .Select(static kvp => kvp.Key)
        .Order(StringComparer.Ordinal)];

    private static void ConferirConteudoDosBlocos(JsonObject objeto)
    {
        // Nenhum bloco REAL emite `nao_construido` na RAIZ. Atendimento, classificação e
        // documentosExigidos são dimensões obrigatórias/já entregues: a ausência da primeira é
        // pendência de conformidade, não stub silencioso; a segunda nunca foi stub.
        // A sub-chave `exigencias` de documentosExigidos materializa o item rico de cada
        // DocumentoExigido vivo do processo — vazia aqui porque este fixture não configura
        // nenhuma exigência documental.
        objeto["atendimento"]!.AsObject().Should().NotContainKey("status");
        objeto["classificacao"]!.AsObject().Should().NotContainKey("status");
        objeto["cronogramaFases"]!.AsObject().Should().NotContainKey("status");
        objeto["vagas"]!.AsArray().Should().NotBeEmpty("o quadro de vagas é sempre materializado junto da configuração");
        objeto["documentosExigidos"]!.AsObject().Should().NotContainKey("status");
        ConferirIdentidadesDaUnidade(objeto);
        ConferirDivulgacaoEDocumentos(objeto);
    }

    private static void ConferirIdentidadesDaUnidade(JsonObject objeto)
    {
        // identidadesUnidade é bloco real desde a criação — nunca marcador na raiz.
        objeto["identidadesUnidade"]!.AsObject().Should().NotContainKey("status");
        objeto["identidadesUnidade"]!.AsObject()["administradora"]!.AsObject().Should().ContainKey("sigla");
    }

    private static void ConferirDivulgacaoEDocumentos(JsonObject objeto)
    {
        // divulgacao é bloco real — o default minimizado (só o número de inscrição),
        // porque este teste não configura divulgação nenhuma.
        objeto["divulgacao"]!.AsObject().Should().NotContainKey("status");
        objeto["divulgacao"]!.AsObject()["camposPublicos"]!.AsArray().Should().ContainSingle()
            .Which!.GetValue<string>().Should().Be("NUMERO_INSCRICAO");
        objeto["documentosExigidos"]!["exigencias"]!.AsArray().Should().BeEmpty(
            "nenhum DocumentoExigido foi configurado para este processo neste teste");
        objeto["documentosExigidos"]!["obrigatoriedades"]!.AsArray().Should().BeEmpty(
            "nenhuma ObrigatoriedadeLegal vigente foi cadastrada para este processo neste teste");

        ConferirDadosDosBlocos(objeto);
    }

    private static void ConferirDadosDosBlocos(JsonObject objeto)
    {
        // Blocos reais carregam dado de negócio, não o marcador de stub.
        objeto["etapas"]!.AsArray().Should().NotBeEmpty();
        objeto["fada"]!["presente"]!.GetValue<bool>().Should().BeFalse();
        objeto["cronogramaFases"]!["fases"]!.AsArray().Should().NotBeEmpty();

        // ordemDeRemanejamento: bloco real, ausência congela `{"presente":false}`,
        // NUNCA o stub `nao_construido` — este fixture não tem nenhuma modalidade SegueCascata
        // (é a mesma AC institucional de fada acima).
        objeto["ordemDeRemanejamento"]!.AsObject().Should().NotContainKey("status");
        objeto["ordemDeRemanejamento"]!["presente"]!.GetValue<bool>().Should().BeFalse();
    }
}
