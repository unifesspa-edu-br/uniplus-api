namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

using Wolverine;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class PrazoEmEncerramentoNaRetificacaoEndpointTests(CascadingFixture fixture)
{
    private const string Encerramento = "uniplus.selecao.retificacao.prazo_vencido_ainda_em_encerramento";
    private const string Antecipacao = "uniplus.selecao.retificacao.termino_da_inscricao_antecipado";
    private const string Campo = "/cronograma/fases/0/fim";
    private static readonly DateTimeOffset InstanteInicial = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Publicar_PrazoVencidoAindaNaoEncerrado_RecusaComCodigoECampo()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PrepararAsync(nameof(Publicar_PrazoVencidoAindaNaoEncerrado_RecusaComCodigoECampo));
        using HttpResponseMessage resposta = await RetificarAsync(cenario, 10);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RecusasAsync(resposta)).Should().Contain((Campo, Encerramento));
    }

    [Fact]
    public async Task Publicar_DepoisDoEncerramento_AceitaAMesmaRetificacao()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PrepararAsync(nameof(Publicar_DepoisDoEncerramento_AceitaAMesmaRetificacao));
        Guid documento = await cenario.SemearDocumentoAsync();
        using HttpResponseMessage recusada = await RetificarAsync(cenario, 10, documento);
        recusada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await EncerrarAsync(cenario);
        using HttpResponseMessage aceita = await RetificarAsync(cenario, 10, documento);
        aceita.StatusCode.Should().Be(HttpStatusCode.NoContent, await aceita.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Publicar_InscricaoCancelada_NaoBloqueiaRetificacao()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PrepararAsync(nameof(Publicar_InscricaoCancelada_NaoBloqueiaRetificacao));
        await CancelarAsync(cenario);
        using HttpResponseMessage resposta = await RetificarAsync(cenario, 10);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Publicar_PreenchimentoDeRecursoPendente_NaoBloqueiaRetificacao()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PrepararAsync(nameof(Publicar_PreenchimentoDeRecursoPendente_NaoBloqueiaRetificacao));
        await EncerrarAsync(cenario);
        await SemearPreenchimentoDeRecursoAsync(cenario);
        using HttpResponseMessage resposta = await RetificarAsync(cenario, 10);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task SemearPreenchimentoDeRecursoAsync(CenarioDaRetificacaoAtomica cenario)
    {
        await using AsyncServiceScope escopo = cenario.Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        PreenchimentoDoFormularioRecord original = await (from p in db.PreenchimentosDoFormulario
                                                          join i in db.Inscricoes on p.InscricaoId equals i.Id
                                                          where i.ProcessoSeletivoId == cenario.ProcessoId
                                                          select p).SingleAsync();
        db.PreenchimentosDoFormulario.Add(new PreenchimentoDoFormularioRecord
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = original.InscricaoId,
            FormularioCodigo = original.FormularioCodigo,
            FaseChave = original.FaseChave,
            VersaoConfiguracaoId = original.VersaoConfiguracaoId,
            Motivo = MotivoDoPreenchimento.CorrecaoPeloRecurso,
            RecursoId = Guid.CreateVersion7(),
            Situacao = original.Situacao,
            EnviadoEm = original.EnviadoEm,
            CreatedAt = original.CreatedAt,
        });
        await db.SaveChangesAsync();
    }

    private static async Task CancelarAsync(CenarioDaRetificacaoAtomica cenario)
    {
        await using AsyncServiceScope escopo = cenario.Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid id = await db.Inscricoes.Where(i => i.ProcessoSeletivoId == cenario.ProcessoId).Select(i => i.Id).SingleAsync();
        IInscricaoRepository repositorio = escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>();
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(id))!;
        inscricao.Cancelar(null, "conta-de-teste", cenario.Relogio!.GetUtcNow(), PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(inscricao);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Publicar_TerminoAntecipadoEPrazoEmEncerramento_AcumulaNaOrdem()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PrepararAsync(nameof(Publicar_TerminoAntecipadoEPrazoEmEncerramento_AcumulaNaOrdem));
        using HttpResponseMessage resposta = await RetificarAsync(cenario, -1);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RecusasAsync(resposta)).Should().Equal((Campo, Antecipacao), (Campo, Encerramento));
    }

    private async Task<CenarioDaRetificacaoAtomica> PrepararAsync(string nome)
    {
        CenarioDaRetificacaoAtomica cenario = await CenarioDaRetificacaoAtomica.PublicadoComInscricaoAsync(fixture, nome, InstanteInicial, InstanteInicial.AddDays(1));
        JsonElement rascunho = await InscricaoPelaBordaDeTeste.IniciarAsync(cenario.Cliente, cenario.ProcessoId);
        using HttpResponseMessage envio = await InscricaoPelaBordaDeTeste.EnviarORascunhoAsync(cenario.Cliente, cenario.ProcessoId, rascunho);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        cenario.Relogio!.Advance(TimeSpan.FromDays(2));
        return cenario;
    }

    private static async Task<HttpResponseMessage> RetificarAsync(CenarioDaRetificacaoAtomica cenario, int dias, Guid? documentoExistente = null)
    {
        Guid documento = documentoExistente ?? await cenario.SemearDocumentoAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        MudarOFimDaPrimeiraFase(configuracao, dias);
        return await EnviarComAConfiguracaoAsync(cenario.Cliente, cenario.ProcessoId, documento, configuracao);
    }

    private static async Task EncerrarAsync(CenarioDaRetificacaoAtomica cenario)
    {
        await using AsyncServiceScope escopo = cenario.Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid preenchimento = await (from p in db.PreenchimentosDoFormulario
                                    join i in db.Inscricoes on p.InscricaoId equals i.Id
                                    where i.ProcessoSeletivoId == cenario.ProcessoId
                                    select p.Id).SingleAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        DateTimeOffset fim = configuracao["cronograma"]!["fases"]![0]!["fim"]!.GetValue<DateTimeOffset>();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(new EncerrarPrazoDoPreenchimentoCommand(preenchimento, fim));
    }

    private static async Task<(string? Campo, string? Codigo)[]> RecusasAsync(HttpResponseMessage resposta)
    {
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return [.. corpo.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString()))];
    }
}
