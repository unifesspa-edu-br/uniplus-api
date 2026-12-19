namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaRetificacaoDeFases;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class RetiradaDeFaseNaRetificacaoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A fase e a etapa que ainda não começaram são retiradas e a versão anterior é preservada")]
    public async Task RetirarFaseEEtapa_NaoIniciadas_PreservaVersaoAnterior()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarProcessoComEtapaAsync();
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        RetirarFase(configuracao);
        JsonArray etapas = configuracao["etapas"]!.AsArray();
        etapas.Remove(etapas.Single(e => e!["chave"]!.GetValue<string>() == "etapa_adicional"));
        Contagens antes = await ContarAsync(cenario.ProcessoId);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await ContarAsync(cenario.ProcessoId)).Should().Be(new Contagens(antes.Fases - 1, antes.Etapas - 1, 2));
        antes.Versoes.Should().Be(1);
        await ConferirVersoesAsync(cenario);
    }

    private Task<CenarioDaRetificacaoAtomica> CriarProcessoComEtapaAsync() =>
        CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Retirada de etapa {Guid.CreateVersion7()}",
            InicioDaFaseDeResultado = Inicio,
            FimDasInscricoes = Inicio.AddDays(10),
            FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(
                FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("ENSALAMENTO") with { AgrupaEtapas = true },
                2, Inicio.AddDays(20), Inicio.AddDays(30))],
            EtapasAdicionais = [EtapaAdicional()],
        }, Inicio.AddDays(4));

    private static EtapaProcesso EtapaAdicional() => ApoioDaRetificacaoDeFases.Etapa("etapa_adicional", "Etapa adicional", 2);

    private static async Task ConferirVersoesAsync(CenarioDaRetificacaoAtomica cenario)
    {
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId);
        versoes.Should().HaveCount(2);
        ConferirDocumento(JsonNode.Parse(versoes[0].ConfiguracaoCongelada)!, true);
        ConferirDocumento(JsonNode.Parse(versoes[1].ConfiguracaoCongelada)!, false);
    }

    private static void ConferirDocumento(JsonNode documento, bool presente)
    {
        documento["cronogramaFases"]!["fases"]!.AsArray().Any(f => f!["codigo"]!.GetValue<string>() == "ENSALAMENTO").Should().Be(presente);
        documento["etapas"]!.AsArray().Any(e => e!["nome"]!.GetValue<string>() == "Etapa adicional").Should().Be(presente);
    }

    [Fact(DisplayName = "A retirada da fase com seu formulário obrigatório remove os registros")]
    public async Task RetirarFaseEFormulario_NaoIniciada_RemoveRegistros()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarProcessoComFormularioAsync();
        JsonObject configuracao = await ConfiguracaoSemFaseDeHabilitacaoAsync(cenario);
        JsonArray formularios = configuracao["formularios"]!.AsArray();
        formularios.Remove(formularios.Single(f => f!["codigo"]!.GetValue<string>() == "HABILITACAO"));
        ContagensComFormulario antes = await ContarComFormularioAsync(cenario.ProcessoId);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        ContagensComFormulario depois = await ContarComFormularioAsync(cenario.ProcessoId);
        depois.Should().Be(antes with { Fases = antes.Fases - 1, Formularios = antes.Formularios - 1, Versoes = 2 });
        antes.Formularios.Should().BeGreaterThan(0);
        antes.Versoes.Should().Be(1);
    }

    [Fact(DisplayName = "A retirada da fase que mantém seu formulário é recusada e preserva os registros")]
    public async Task RetirarFase_ManterFormulario_RecusaSemAlterarRegistros()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarProcessoComFormularioAsync();
        JsonObject configuracao = await ConfiguracaoSemFaseDeHabilitacaoAsync(cenario);
        ContagensComFormulario antes = await ContarComFormularioAsync(cenario.ProcessoId);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Codigos.Should().Contain("uniplus.selecao.formulario_processo.fase_fora_do_cronograma");
        antes.Versoes.Should().Be(1);
        (await ContarComFormularioAsync(cenario.ProcessoId)).Should().Be(antes);
    }

    private Task<CenarioDaRetificacaoAtomica> CriarProcessoComFormularioAsync() =>
        CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Retirada de formulário {Guid.CreateVersion7()}",
            InicioDaFaseDeResultado = Inicio,
            FimDasInscricoes = Inicio.AddDays(10),
            FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(
                FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("HABILITACAO") with { OrganizadaEmChamadas = true },
                2, Inicio.AddDays(20), Inicio.AddDays(30))],
            Complementar = p => FormularioDeTeste.GarantirFormulario(p, PapelDoFormularioDeTeste.Habilitacao),
        }, Inicio.AddDays(4));

    private static async Task<JsonObject> ConfiguracaoSemFaseDeHabilitacaoAsync(CenarioDaRetificacaoAtomica cenario)
    {
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        fases.Remove(fases.Single(f => f!["chave"]!.GetValue<string>() == "fase_habilitacao"));
        return configuracao;
    }

    private async Task<ContagensComFormulario> ContarComFormularioAsync(Guid processoId)
    {
        Contagens contagens = await ContarAsync(processoId);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        int formularios = await db.Set<FormularioProcesso>().CountAsync(f => f.ProcessoSeletivoId == processoId);
        return new(contagens.Fases, contagens.Etapas, formularios, contagens.Versoes);
    }

    private sealed record ContagensComFormulario(int Fases, int Etapas, int Formularios, int Versoes);

    [Fact(DisplayName = "Uma fase que já começou não pode ser retirada e os registros permanecem iguais")]
    public async Task RetirarFase_Iniciada_RecusaSemAlterarRegistros()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CriarProcessoAsync();
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        RetirarFase(configuracao);
        Guid documento = await cenario.SemearDocumentoAsync();
        Contagens antes = await ContarAsync(cenario.ProcessoId);
        using HttpResponseMessage resposta = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao, documento);
        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Causas.Should().Contain(c => c.Codigo == "uniplus.selecao.fase_cronograma.fase_iniciada_nao_sai_do_cronograma" && c.Campo != null && c.Campo.Contains("cronograma", StringComparison.Ordinal));
        antes.Versoes.Should().Be(1);
        (await ContarAsync(cenario.ProcessoId)).Should().Be(antes);
    }

    [Fact(DisplayName = "Uma etapa com item publicado não pode ser retirada e os registros permanecem iguais")]
    public async Task RetirarEtapa_ComItemPublicado_RecusaSemAlterarRegistros()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(RetirarEtapa_ComItemPublicado_RecusaSemAlterarRegistros));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaEtapa);
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoDaRetificacaoComCiclosNovos.DaVersaoVigenteAsync(processo, 0);
        RetirarEtapa(pedido.Corpo);
        Contagens antes = await ContarAsync(processo.ProcessoId);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Codigos.Should().Contain("uniplus.selecao.fase_cronograma.etapa_iniciada_nao_sai_do_cronograma");
        antes.Versoes.Should().Be(1);
        (await ContarAsync(processo.ProcessoId)).Should().Be(antes);
    }

    private static void RetirarEtapa(JsonObject corpo)
    {
        JsonArray etapas = corpo["configuracao"]!["etapas"]!.AsArray();
        JsonNode etapa = etapas.Single(e => e!["chave"]!.GetValue<string>() == ProcessoComResultadosPreliminares.ChaveDaEtapa)!;
        etapas.Remove(etapa);
    }

    private Task<CenarioDaRetificacaoAtomica> CriarProcessoAsync()
    {
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Retirada de fase {Guid.CreateVersion7()}",
            OrdemDaFaseDeResultado = 2,
            InicioDaFaseDeResultado = Inicio.AddDays(40),
            FimDasInscricoes = Inicio.AddDays(50),
            FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(
                FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("ENSALAMENTO"), 1, Inicio, Inicio.AddDays(10))],
        };
        return CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, opcoes, Inicio.AddDays(4));
    }

    private static void RetirarFase(JsonObject configuracao)
    {
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        JsonNode fase = fases.Single(f => f!["chave"]!.GetValue<string>() == "fase_ensalamento")!;
        fases.Remove(fase);
    }

    private async Task<Contagens> ContarAsync(Guid processoId)
    {
        (int fases, int etapas, int versoes) = await ApoioDaRetificacaoDeFases.ContarAsync(fixture, processoId);
        return new Contagens(fases, etapas, versoes);
    }

    private sealed record Contagens(int Fases, int Etapas, int Versoes);
}
