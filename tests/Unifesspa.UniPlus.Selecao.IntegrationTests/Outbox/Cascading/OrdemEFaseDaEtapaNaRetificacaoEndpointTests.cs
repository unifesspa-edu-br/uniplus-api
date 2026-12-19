namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaRetificacaoDeFases;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class OrdemEFaseDaEtapaNaRetificacaoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A fase nova fica entre as fases existentes com ordens distintas")]
    public async Task Retificar_FaseNovaEntreFases_GravaOrdensCrescentes()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(false);
        await ApoioDaRetificacaoDeFases.GarantirTipoDeFaseAsync(fixture);
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        InserirFase(configuracao);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirOrdensAsync(cenario.ProcessoId);
    }

    private static void InserirFase(JsonObject configuracao)
    {
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        JsonObject nova = fases[1]!.DeepClone().AsObject();
        nova.Remove("id");
        nova["chave"] = "fase_matricula";
        nova["tipoFaseCodigo"] = "MATRICULA";
        nova["inicio"] = Inicio.AddDays(20).ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        nova["fim"] = Inicio.AddDays(25).ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        fases.Insert(1, nova);
    }

    private async Task ConferirOrdensAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<FaseCronograma> fases = await db.FasesCronograma.AsNoTracking().Where(f => f.ProcessoSeletivoId == processo).OrderBy(f => f.Ordem).ToListAsync();
        fases.Select(f => f.Chave.Valor).Should().Equal("fase_resultado_final", "fase_matricula", "fase_ensalamento");
        fases.Select(f => f.Ordem).Should().OnlyHaveUniqueItems().And.BeInAscendingOrder();
    }

    [Fact(DisplayName = "A etapa muda de fase mantendo seu identificador e a versão anterior")]
    public async Task Retificar_EtapaEmOutraFaseNaoIniciada_PreservaIdentidade()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(false);
        EtapaProcesso antes = await LerEtapaAsync(cenario.ProcessoId);
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        MudarFase(configuracao);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        EtapaProcesso depois = await LerEtapaAsync(cenario.ProcessoId);
        depois.Id.Should().Be(antes.Id);
        antes.FaseCodigo.Should().Be("ENSALAMENTO");
        depois.FaseCodigo.Should().Be("RESULTADO_FINAL");
        await ConferirVersaoAnteriorAsync(cenario);
    }

    [Fact(DisplayName = "A mudança de etapa para fase inexistente é recusada e preserva os registros")]
    public async Task Retificar_EtapaParaFaseInexistente_RecusaSemAlterarRegistros()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(false);
        EtapaProcesso etapa = await LerEtapaAsync(cenario.ProcessoId);
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        int indice = MudarFase(configuracao);
        configuracao["etapas"]![indice]!["faseChave"] = "fase_inexistente";
        (int Fases, int Etapas, int Versoes) antes = await ApoioDaRetificacaoDeFases.ContarAsync(fixture, cenario.ProcessoId);
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Causas.Should().Contain(c => c.Codigo == "uniplus.selecao.documento_da_configuracao.chave_inexistente" && c.Campo == $"/etapas/{indice}/faseChave");
        await ConferirRegistrosAsync(cenario, etapa, antes, versoes);
    }

    [Fact(DisplayName = "A etapa sem fase é recusada e os registros são preservados")]
    public async Task Retificar_EtapaSemFase_RecusaSemAlterarRegistros()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(false);
        EtapaProcesso etapa = await LerEtapaAsync(cenario.ProcessoId);
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        int indice = MudarFase(configuracao);
        configuracao["etapas"]![indice]!.AsObject().Remove("faseChave");
        (int Fases, int Etapas, int Versoes) antes = await ApoioDaRetificacaoDeFases.ContarAsync(fixture, cenario.ProcessoId);
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Causas.Should().Contain(c => c.Codigo == "uniplus.selecao.processo_seletivo.etapa_sem_fase_declarada" && c.Campo == $"/etapas/{indice}/faseChave");
        await ConferirRegistrosAsync(cenario, etapa, antes, versoes);
    }

    [Fact(DisplayName = "A etapa mantida sem fase é recusada na leitura antes da etapa nova sem fase, recusada na completude")]
    public async Task Retificar_EtapaNovaEMantidaSemFase_RecusaLeituraAntesDaCompletude()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(false);
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, "ETAPA_INCLUSAO_TESTE");
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        (int indiceNova, int indiceMantida) = PrepararEtapasSemFase(configuracao);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, because: corpo);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        const string codigo = "uniplus.selecao.processo_seletivo.etapa_sem_fase_declarada";
        recusa.Causas.Select(c => (c.Campo, c.Codigo)).Should().Equal(
            [($"/etapas/{indiceMantida}/faseChave", codigo), ($"/etapas/{indiceNova}/faseChave", codigo)], because: corpo);
    }

    private static (int Nova, int Mantida) PrepararEtapasSemFase(JsonObject configuracao)
    {
        JsonArray etapas = configuracao["etapas"]!.AsArray();
        JsonObject nova = etapas[0]!.DeepClone().AsObject();
        JsonObject mantida = etapas.Single(e => e!["chave"]!.GetValue<string>() == "etapa_mantida")!.AsObject();
        mantida.Remove("faseChave");
        PrepararEtapaNova(nova);
        etapas.Insert(etapas.IndexOf(mantida), nova);
        return (etapas.IndexOf(nova), etapas.IndexOf(mantida));
    }

    private static void PrepararEtapaNova(JsonObject nova)
    {
        nova.Remove("id");
        nova["chave"] = "etapa_nova";
        nova["nome"] = "Etapa nova";
        nova["tipoEtapaCodigo"] = "ETAPA_INCLUSAO_TESTE";
        nova.Remove("faseChave");
    }

    private async Task ConferirRegistrosAsync(CenarioDaRetificacaoAtomica cenario, EtapaProcesso etapa, (int Fases, int Etapas, int Versoes) antes, List<VersaoConfiguracao> versoes)
    {
        antes.Versoes.Should().Be(1);
        (await ApoioDaRetificacaoDeFases.ContarAsync(fixture, cenario.ProcessoId)).Should().Be(antes);
        EtapaProcesso depois = await LerEtapaAsync(cenario.ProcessoId);
        depois.Id.Should().Be(etapa.Id);
        depois.FaseCodigo.Should().Be(etapa.FaseCodigo);
        (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId))
            .Select(v => (v.Id, v.HashConfiguracao)).Should().Equal(versoes.Select(v => (v.Id, v.HashConfiguracao)));
    }

    [Fact(DisplayName = "A mudança de etapa para fase iniciada é recusada e preserva os registros")]
    public async Task Retificar_EtapaEmFaseIniciada_RecusaSemAlterarRegistros()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarAsync(true);
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        int indice = MudarFase(configuracao);
        (int Fases, int Etapas, int Versoes) antes = await ApoioDaRetificacaoDeFases.ContarAsync(fixture, cenario.ProcessoId);
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Causas.Should().Contain(c => c.Codigo == "uniplus.selecao.retificacao.etapa_nova_em_fase_iniciada" && c.Campo == $"/etapas/{indice}/faseChave");
        antes.Versoes.Should().Be(1);
        (await ApoioDaRetificacaoDeFases.ContarAsync(fixture, cenario.ProcessoId)).Should().Be(antes);
        (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId))
            .Select(v => (v.Id, v.HashConfiguracao)).Should().Equal(versoes.Select(v => (v.Id, v.HashConfiguracao)));
    }

    private Task<CenarioDaRetificacaoAtomica> CriarAsync(bool iniciada) =>
        CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Mudança de fase {Guid.CreateVersion7()}",
            InicioDaFaseDeResultado = iniciada ? Inicio : Inicio.AddDays(10),
            FimDasInscricoes = Inicio.AddDays(15),
            FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(
                FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("ENSALAMENTO") with { AgrupaEtapas = true },
                2, Inicio.AddDays(30), Inicio.AddDays(40))],
            EtapasAdicionais = [Etapa("etapa_movel", 2), Etapa("etapa_mantida", 3)],
        }, Inicio.AddDays(4));

    private static EtapaProcesso Etapa(string chave, int ordem) => ApoioDaRetificacaoDeFases.Etapa(chave, chave, ordem);

    private static int MudarFase(JsonObject configuracao)
    {
        JsonArray etapas = configuracao["etapas"]!.AsArray();
        JsonNode etapa = etapas.Single(e => e!["chave"]!.GetValue<string>() == "etapa_movel")!;
        etapa["faseChave"] = "fase_resultado_final";
        return etapas.IndexOf(etapa);
    }

    private async Task<EtapaProcesso> LerEtapaAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<EtapaProcesso> etapas = await db.EtapasProcesso.AsNoTracking().Where(e => e.ProcessoSeletivoId == processo).ToListAsync();
        return etapas.Single(e => e.Chave.Valor == "etapa_movel");
    }

    private static async Task ConferirVersaoAnteriorAsync(CenarioDaRetificacaoAtomica cenario)
    {
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId);
        versoes.Should().HaveCount(2);
        JsonNode documento = JsonNode.Parse(versoes[0].ConfiguracaoCongelada)!;
        JsonNode etapa = documento["etapas"]!.AsArray().Single(e => e!["nome"]!.GetValue<string>() == "etapa_movel")!;
        etapa["faseCodigo"]!.GetValue<string>().Should().Be("ENSALAMENTO");
    }
}
