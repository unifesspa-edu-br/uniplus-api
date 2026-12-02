namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed class PrazoDoFormularioNoEnvioDeDocumentoEndpointTests(
    Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    [Fact]
    public async Task Publicar_FormularioObrigatorioComPrazoMenor_RecusaComCodigoProprio()
    {
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Prazo obrigatório {Guid.CreateVersion7()}",
            Complementar = processo => EncurtarPrazo(processo),
        };
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, opcoes, fixture.Factory.Relogio);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processo.Id, documento.Id, dataDoAto: new DateOnly(2026, 1, 1));
        await ConferirRecusaDaPublicacaoAsync(resposta);
    }

    private static async Task ConferirRecusaDaPublicacaoAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.formulario_processo.prazo_menor_que_inscricao");
    }

    private static void EncurtarPrazo(ProcessoSeletivo processo)
    {
        FormularioProcesso formulario = processo.Formularios.Single(f => f.Obrigatorio && f.FaseId == processo.CronogramaFases.Single(fase => fase.ColetaInscricao).Id);
        FaseCronograma fase = processo.CronogramaFases.Single(f => f.Id == formulario.FaseId);
        formulario.DeclararPrazoDeEnvio(new JanelaDeTempo(fase.Inicio!.Value.AddHours(1), null));
    }
}

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed partial class PrazoDoFormularioNoInicioDoEnvioEndpointTests(
    Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDoProcessoParaEnvioDeDocumento _apoioProcesso = new(fixture);
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);
    private static readonly DateTimeOffset Dia11 = new(2027, 3, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task IniciarEnvio_PrazoProprioEncerrado_RecusaComCodigoDoFormulario()
    {
        (Guid processoId, Guid exigencia, _) = await _apoioProcesso.PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero));
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpResponseMessage resposta = await _apoioProcesso.IniciarAsync(processoId, exigencia);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.formulario_processo.envio_fora_do_prazo");
    }

    [Fact]
    public async Task IniciarEnvio_FormularioVizinhoSemPrazoProprio_AceitaDuranteAFase()
    {
        (Guid processoId, _, Guid exigencia) = await _apoioProcesso.PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero));
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpResponseMessage resposta = await _apoioProcesso.IniciarAsync(processoId, exigencia);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task IniciarEnvio_FaseProrrogadaPorRetificacao_AceitaNaNovaData()
    {
        (Guid processoId, _, Guid exigencia) = await _apoioProcesso.PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero), faseAdicional: true);
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpResponseMessage antes = await _apoioProcesso.IniciarAsync(processoId, exigencia);
        string corpoAntes = await antes.Content.ReadAsStringAsync();
        antes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpoAntes);
        corpoAntes.Should().Contain("uniplus.selecao.formulario_processo.envio_fora_do_prazo");
        await ProrrogarAsync(processoId);
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpResponseMessage depois = await _apoioProcesso.IniciarAsync(processoId, exigencia);
        depois.StatusCode.Should().Be(HttpStatusCode.Created, await depois.Content.ReadAsStringAsync());
        ConferirPreenchimento(processoId);
    }

    private void ConferirPreenchimento(Guid processoId)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processoId);
        PreenchimentoDoFormularioRecord preenchimento = db.PreenchimentosDoFormulario.Single(p => p.InscricaoId == inscricao.Id && p.FormularioCodigo == "COMPLEMENTAR");
        preenchimento.FaseChave.Should().Be("fase_complementar");
        preenchimento.VersaoConfiguracaoId.Should().Be(inscricao.VersaoFormularioId);
    }

    private async Task ProrrogarAsync(Guid processoId)
    {
        fixture.Factory.Relogio.ParaNo(Dia11);
        using HttpClient client = fixture.Factory.CreateClient();
        Guid documento = await _apoioProcesso.DocumentoDaRetificacaoAsync(processoId);
        (System.Text.Json.Nodes.JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        configuracao["cronograma"]!["fases"]![1]!["fim"] = "2027-03-20T23:59:00.000000Z";
        using HttpResponseMessage retificacao = await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(client, processoId, documento, configuracao, new DateOnly(2027, 3, 11));
        retificacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await retificacao.Content.ReadAsStringAsync());
    }

}
