namespace Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;

using System.Globalization;
using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo publicado pela API cuja fase de inscrição exige um documento em PDF: o que o candidato precisa para
/// começar o envio de um arquivo.
/// </summary>
internal static class ProcessoPublicadoComExigenciaDeDocumento
{
    public static async Task<(Guid ProcessoId, Guid ExigenciaId)> PublicarAsync(InstantesEmResiduoApiFactory api)
    {
        (Guid processoId, Guid documentoEditalId, Guid exigenciaId) = await DefinirAsync(api);
        await PublicarAsync(api, processoId, documentoEditalId);
        return (processoId, exigenciaId);
    }

    public static async Task<(Guid ProcessoId, Guid DocumentoEditalId, Guid ExigenciaId)> DefinirAsync(
        InstantesEmResiduoApiFactory api, CopiaDoTipoDeDocumento? tipo = null, RequisitosDoDocumento? requisitos = null)
    {
        api.Relogio.Liberar();
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        return await SemearAsync(api, tipo, requisitos);
    }

    public static async Task PublicarAsync(InstantesEmResiduoApiFactory api, Guid processoId, Guid documentoEditalId)
    {
        using HttpClient client = api.CreateClient();
        using HttpResponseMessage publicacao = await InstantesDeTeste.EnviarComoAdministradorAsync(
            client, HttpMethod.Post, $"/api/selecao/processos-seletivos/{processoId}/publicacao", PedidoDePublicacao(documentoEditalId));
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());

        await AtoNoRegistroCentral.LerAsync(api, await AtoDaVersaoAsync(api, processoId));
        await AguardarDivulgacaoAsync(client, processoId);
    }

    private static object PedidoDePublicacao(Guid documentoEditalId) => new
    {
        numero = "001/2027",
        documentoEditalId,
        ato = new
        {
            orgao = "CEPS",
            serie = "EDITAL",
            ano = 2027,
            dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            assinante = "Diretor do CEPS",
            tipoAtoCodigo = DadosDoAtoDeTeste.TipoAbertura,
        },
    };

    private static async Task<(Guid ProcessoId, Guid DocumentoEditalId, Guid ExigenciaId)> SemearAsync(
        InstantesEmResiduoApiFactory api, CopiaDoTipoDeDocumento? tipo, RequisitosDoDocumento? requisitos)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid exigenciaId = Guid.Empty;
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel { Nome = $"PS com exigência de documento {Guid.CreateVersion7()}", Complementar = processo => exigenciaId = ExigirDocumento(processo, tipo, requisitos), FimDasInscricoes = new DateTimeOffset(2099, 12, 31, 0, 0, 0, TimeSpan.Zero) });
        return (processo.Id, documento.Id, exigenciaId);
    }

    private static Guid ExigirDocumento(ProcessoSeletivo processo, CopiaDoTipoDeDocumento? tipo, RequisitosDoDocumento? requisitos)
    {
        DocumentoExigido exigencia = ExigenciaDoPdf(processo.CronogramaFases.Single().Id, tipo, requisitos);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!])
            .IsSuccess.Should().BeTrue();
        return exigencia.Id;
    }

    private static DocumentoExigido ExigenciaDoPdf(Guid faseId, CopiaDoTipoDeDocumento? tipo, RequisitosDoDocumento? requisitos) => DocumentoExigido.Criar(
        Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("exigencia_autodeclaracao_etnico_racial").Value!,
        new DocumentoExigidoDeclarado(tipo ?? new CopiaDoTipoDeDocumento(TipoDocumentoSeed.Itens[0].Id, "AUTODECLARACAO_ETNICO_RACIAL", "Autodeclaração étnico-racial", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(faseId, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
            new IndeferimentoDoDocumento(true, null, [BaseLegalDaResolucao()]),
            requisitos ?? RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!),
            null)).Value!;

    private static DocumentoExigidoBaseLegal BaseLegalDaResolucao() => DocumentoExigidoBaseLegal.Criar(
        "Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!;

    private static async Task<Guid> AtoDaVersaoAsync(InstantesEmResiduoApiFactory api, Guid processoId)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId)
            .Select(v => v.AtoCriadorId)
            .SingleAsync();
    }

    /// <summary>A divulgação do certame nasce na transação da publicação: sem ela, o certame responde 404.</summary>
    private static async Task AguardarDivulgacaoAsync(HttpClient client, Guid processoId)
    {
        DateTimeOffset limite = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);
        while (true)
        {
            using HttpResponseMessage resposta = await client.GetAsync(new Uri($"/api/selecao/certames/{processoId}", UriKind.Relative));
            if (resposta.StatusCode == HttpStatusCode.OK)
            {
                return;
            }

            DateTimeOffset.UtcNow.Should().BeBefore(limite, "a divulgação do certame não existe depois da publicação");
            await Task.Delay(TimeSpan.FromMilliseconds(300));
        }
    }
}
