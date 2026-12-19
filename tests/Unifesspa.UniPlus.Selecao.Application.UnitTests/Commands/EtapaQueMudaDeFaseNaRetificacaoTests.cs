namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class EtapaQueMudaDeFaseNaRetificacaoTests
{
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"fase"},{"chave":"outra","faseChave":"fase"}]}""";
    private const string Enviado = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"},{"chave":"nova","tipoFaseCodigo":"NOVA","unidadeResponsavelCodigo":"CEPS","inicio":"2027-01-01T00:00:00Z","fim":"2027-01-10T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"nova"},{"chave":"outra","faseChave":"fase"}]}""";

    [Fact]
    public async Task Retificar_EtapaVaiParaFaseNova_MantemIdentidadeEGravaVinculo()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(out ProcessoSeletivo publicado);
        EtapaProcesso etapa = cenario.Processo.Etapas.Single(e => e.Chave.Valor == "etapa");
        (Guid id, string chave, Guid tipo, CaraterEtapa carater, string? fase) = (etapa.Id, etapa.Chave.Valor, etapa.TipoEtapaOrigemId, etapa.Carater, etapa.FaseCodigo);
        (Result resposta, _) = await RetificarAsync(cenario);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Message}")));
        (etapa.Id, etapa.Chave.Valor, etapa.TipoEtapaOrigemId, etapa.Carater).Should().Be((id, chave, tipo, carater));
        etapa.FaseCodigo.Should().Be(cenario.Processo.CronogramaFases.Single(f => f.Chave.Valor == "nova").Codigo);
        cenario.EntradaCanonicalizada!.Processo.Etapas.Single(e => e.Chave.Valor == "etapa").FaseCodigo.Should().Be(etapa.FaseCodigo);
        fase.Should().NotBe(etapa.FaseCodigo);
        publicado.Etapas.Single(e => e.Chave.Valor == "etapa").FaseCodigo.Should().Be(fase);
        await cenario.Servicos.Repositorio.Received(1).AdicionarVersaoConfiguracaoAsync(Arg.Is<VersaoConfiguracao>(v => v.NumeroVersao == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retificar_EtapaIniciadaMudaDeFase_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(out _);
        EtapaProcesso etapa = cenario.Processo.Etapas.Single(e => e.Chave.Valor == "etapa");
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([], etapas: [new EtapaIniciada(etapa.Id, etapa.Nome, true)]));
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario);
        resposta.Errors.Should().Contain(e => e.Field == "/etapas/0/faseChave" && e.Error.Code == FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma);
        resposta.Errors.Should().NotContain(e => e.Error.Code.Contains("AlteracaoAindaNaoAceita", StringComparison.Ordinal));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false, "A etapa não pode ir para uma fase que já está em andamento.")]
    [InlineData(true, "A etapa não pode ir para uma fase que já terminou.")]
    public async Task Retificar_DestinoIniciado_RecusaSemGravar(bool terminou, string mensagem)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(out _, terminou ? -1 : 1);
        FaseCronograma destino = cenario.Processo.CronogramaFases.Single(f => f.Chave.Valor == "destino");
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(destino.TipoFaseOrigemId, destino.UnidadeResponsavel?.OrigemId)]));
        JsonObject anterior = DocumentoComDestino(terminou);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["etapas"]![0]!["faseChave"] = "destino";
        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, enviado.ToJsonString(), anterior);
        resposta.Errors.Should().Contain(e => e.Field == "/etapas/0/faseChave" && e.Error.Code == RetificacaoErrorCodes.EtapaNovaEmFaseIniciada && e.Error.Message == mensagem);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_DestinoExistenteFuturo_MantemEtapaEMudaFase()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(out _, 10);
        EtapaProcesso etapa = cenario.Processo.Etapas.Single(e => e.Chave.Valor == "etapa");
        Guid id = etapa.Id;
        JsonObject anterior = DocumentoComDestino(false);
        anterior["cronograma"]!["fases"]![1]!["inicio"] = "2026-01-04T12:00:00Z";
        anterior["cronograma"]!["fases"]![1]!["fim"] = "2026-01-11T12:00:00Z";
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["etapas"]![0]!["faseChave"] = "destino";
        (Result resposta, _) = await RetificarAsync(cenario, enviado.ToJsonString(), anterior);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Message}")));
        etapa.Id.Should().Be(id);
        etapa.FaseCodigo.Should().Be(cenario.Processo.CronogramaFases.Single(f => f.Chave.Valor == "destino").Codigo);
    }

    private static JsonObject DocumentoComDestino(bool terminou)
    {
        JsonObject documento = JsonNode.Parse(Base)!.AsObject();
        string fim = terminou ? "2025-12-31T12:00:00Z" : "2026-01-02T12:00:00Z";
        documento["cronograma"]!["fases"]!.AsArray().Add(JsonNode.Parse($$"""{"chave":"destino","inicio":"2025-12-29T12:00:00Z","fim":"{{fim}}"}"""));
        return documento;
    }

    private static CenarioDeRetificacaoPublicada Cenario(out ProcessoSeletivo publicado, int? fimDestino = null)
    {
        ProcessoSeletivo processo = DadoCitadoDeTeste.ProcessoQueColetaODado(false);
        AcrescentarOutraEtapa(processo);
        if (fimDestino.HasValue) AcrescentarDestino(processo, fimDestino.Value);
        publicado = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        publicado.DefinirEtapas([.. processo.Etapas.Select(CopiarEtapa)], new([])).IsSuccess.Should().BeTrue();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComConfiguracaoPublicadaDe(publicado);
        cenario.ComCronogramaPublicado([.. cenario.Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);
        cenario.ComUnidadesVivas(cenario.Processo.CronogramaFases[0].UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        cenario.Servicos.CadastrosDaRetificacao.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, true, false, null, false, false, false, "NO_EDITAL")]);
        return cenario;
    }

    private static void AcrescentarDestino(ProcessoSeletivo processo, int dias)
    {
        FaseCronograma destino = FaseCronograma.Criar(ChaveLocal.Criar("destino").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "DESTINO", OrigemDataFase.NoEdital, false, false, false, false),
            new DecisoesDeCronogramaDaFase(2, Agora.AddDays(dias == 10 ? 3 : -3), Agora.AddDays(dias), UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([], null), []).Value!;
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, destino], [], new([])).IsSuccess.Should().BeTrue();
    }

    private static void AcrescentarOutraEtapa(ProcessoSeletivo processo)
    {
        EtapaProcesso outra = EtapaProcesso.Criar(ChaveLocal.Criar("outra").Value!,
            new IdentificacaoDaEtapa("Outra prova", CaraterEtapa.Classificatoria, processo.Etapas[0].TipoEtapa, 2, "RESULTADO_FINAL"), Avaliacao()).Value!;
        outra.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        processo.DefinirEtapas([.. processo.Etapas, outra], new([])).IsSuccess.Should().BeTrue();
    }

    private static EtapaProcesso CopiarEtapa(EtapaProcesso etapa)
    {
        EtapaProcesso copia = EtapaProcesso.Reidratar(etapa.Chave, etapa.Id,
            new IdentificacaoDaEtapa(etapa.Nome, etapa.Carater, etapa.TipoEtapa, etapa.Ordem, etapa.FaseCodigo), Avaliacao(), []);
        copia.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        return copia;
    }

    private static DeclaracaoDaAvaliacaoDaEtapa Avaliacao() => new(1m, null, 10m, null, FormaDeAvaliacao.Objetiva, null, null);

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario) =>
        RetificarAsync(cenario, Enviado, JsonNode.Parse(Base)!.AsObject());

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario, string enviado, JsonObject anterior) =>
        cenario.Servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado,
            "Alteração de fase", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto()),
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), anterior);
}
