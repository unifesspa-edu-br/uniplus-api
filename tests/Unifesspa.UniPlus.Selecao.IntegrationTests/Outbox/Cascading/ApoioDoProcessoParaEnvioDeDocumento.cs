namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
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

internal sealed class ApoioDoProcessoParaEnvioDeDocumento(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    private static readonly TipoDocumentoSeedItem TipoDeDocumento = TipoDocumentoSeed.Itens[0];

    internal async Task<(Guid ProcessoId, Guid ExigenciaComPrazo, Guid ExigenciaSemPrazo)> PrepararAsync(DateTimeOffset fim, bool faseAdicional = false, Action<ProcessoSeletivo>? complementar = null)
    {
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero));
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoId, Guid comPrazo, Guid semPrazo) = await SemearAsync(fim, faseAdicional, complementar);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage publicacao = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processoId, documentoId, dataDoAto: new DateOnly(2027, 3, 1));
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
        await AguardarAtoAsync(processoId);
        using HttpResponseMessage inscricao = await EnviarComoCandidatoAsync(HttpMethod.Post, processoId, null, true);
        inscricao.StatusCode.Should().Be(HttpStatusCode.OK, await inscricao.Content.ReadAsStringAsync());
        return (processoId, comPrazo, semPrazo);
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId, Guid ComPrazo, Guid SemPrazo)> SemearAsync(DateTimeOffset fim, bool faseAdicional, Action<ProcessoSeletivo>? complementar)
    {
        Guid comPrazo = Guid.Empty;
        Guid semPrazo = Guid.Empty;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await SemearDadoDaHabilitacaoAsync(db);
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Prazos do envio {Guid.CreateVersion7()}",
            FimDasInscricoes = fim,
            FasesAdicionais = faseAdicional ? [FaseDoFormulario()] : [],
            Complementar = p => { (comPrazo, semPrazo) = ConfigurarFormularios(p, faseAdicional); complementar?.Invoke(p); },
        }, fixture.Factory.Relogio);
        return (processo.Id, documento.Id, comPrazo, semPrazo);
    }

    private static async Task SemearDadoDaHabilitacaoAsync(UniPlusDbContext db)
    {
        const string codigo = "DADO_DA_HABILITACAO";
        if (await db.Set<DadoCandidato>().AnyAsync(d => d.Codigo == codigo))
        {
            return;
        }
        DadoCandidato dado = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, "Dado da habilitação", "Dado do formulário de habilitação."),
            new DefinicaoDoDado(TipoDoDado.Texto, QuantidadeDeValores.ValorUnico, null, FormatoTexto.Livre, "INSCRICAO", EscopoDado.Candidato,
                ClassificacaoDeProtecao.Pessoal, "Habilitação do candidato", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        db.Add(dado);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE configuracao.dados_do_candidato SET protecao_situacao = 'APROVADA' WHERE codigo = {codigo}");
    }

    private async Task AguardarAtoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid atoId = db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.AtoCriadorId).Single();
        await AtoNoRegistroCentral.LerAsync(fixture.Factory, atoId);
    }

    private static (Guid ComPrazo, Guid SemPrazo) ConfigurarFormularios(ProcessoSeletivo processo, bool faseAdicional)
    {
        Guid faseId = processo.CronogramaFases.Single(f => f.Ordem == 1).Id;
        Guid faseDoFormulario = faseAdicional ? processo.CronogramaFases.Single(f => f.Ordem == 2).Id : faseId;
        DefinirFormularioDeHabilitacao(processo, faseId);
        DocumentoExigido primeira = Exigencia(faseId, FormulariosDoProcessoDeTeste.Habilitacao, "documento_habilitacao");
        DefinirFormularioComplementar(processo, faseAdicional, faseDoFormulario);
        DocumentoExigido segunda = Exigencia(faseDoFormulario, faseAdicional ? "COMPLEMENTAR" : FormulariosDoProcessoDeTeste.Inscricao, "documento_inscricao");
        DocumentoExigido terceira = Exigencia(faseId, FormulariosDoProcessoDeTeste.Habilitacao, "outro_documento_habilitacao");
        processo.DefinirDocumentosExigidos([
            RegraDeComprovacao.CriarRegraDeDocumento(primeira, 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(segunda, 1).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(terceira, 2).Value!,
        ]).IsSuccess.Should().BeTrue();
        return (primeira.Id, segunda.Id);
    }

    private static void DefinirFormularioDeHabilitacao(ProcessoSeletivo processo, Guid faseId)
    {
        processo.DefinirFormularioSemConjuntoBasico(FormulariosDoProcessoDeTeste.Habilitacao, faseId, false);
        DadoColetado dado = DadoColetadoDeTeste.Coletando("DADO_DA_HABILITACAO", 0).DeTexto("LIVRE")
            .ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();
        processo.DefinirDadosColetados(FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Habilitacao), [dado], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio)
            .IsSuccess.Should().BeTrue();
        processo.FormularioDoCodigo(FormulariosDoProcessoDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(
            new JanelaDeTempo(null, new DateTimeOffset(2027, 3, 10, 23, 59, 0, TimeSpan.Zero)));
    }

    private static void DefinirFormularioComplementar(ProcessoSeletivo processo, bool faseAdicional, Guid faseId)
    {
        if (faseAdicional)
        {
            processo.DefinirFormularioSemConjuntoBasico("COMPLEMENTAR", faseId, false);
        }
    }

    private static FaseCronograma FaseDoFormulario() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase_complementar").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "COMPLEMENTAR", OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 3, 10, 23, 59, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null), bancasRequeridas: []).Value!;

    private static Unifesspa.UniPlus.Selecao.Domain.Entities.DocumentoExigido Exigencia(Guid faseId, string formulario, string chave) =>
        Unifesspa.UniPlus.Selecao.Domain.Entities.DocumentoExigido.Criar(
            Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar(chave).Value!,
            new DocumentoExigidoDeclarado(
                new CopiaDoTipoDeDocumento(TipoDeDocumento.Id, TipoDeDocumento.Codigo, TipoDeDocumento.Nome, TipoDeDocumento.Categoria, ProtecaoDoDocumentoDeTeste.De(TipoDeDocumento.ClassificacaoProtecao)),
                new MomentoDaExigencia(faseId, null, FormulariosDoProcessoDeTeste.Codigo(formulario)),
                new AplicabilidadeDaExigencia(Unifesspa.UniPlus.Selecao.Domain.Enums.Aplicabilidade.Geral, []),
                new IndeferimentoDoDocumento(true, null, [DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", Unifesspa.UniPlus.Regras.Enums.TipoAbrangencia.InternaNorma, Unifesspa.UniPlus.Regras.Enums.StatusBaseLegal.Resolvido, null).Value!]),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!), null)).Value!;

    internal async Task<Guid> DocumentoDaRetificacaoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processoId, Unifesspa.UniPlus.Selecao.Domain.Enums.FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, fixture.Factory.Relogio, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, string.Concat(Enumerable.Repeat("ab01234567", 7))[..64], fixture.Factory.Relogio).IsSuccess.Should().BeTrue();
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        return documento.Id;
    }

    internal Task<HttpResponseMessage> IniciarAsync(Guid processoId, Guid exigenciaId, WebApplicationFactory<HostAssemblyMarker>? host = null) =>
        EnviarComoCandidatoAsync(HttpMethod.Post, processoId, new { exigenciaId, tipoDeMidia = "application/pdf", tamanhoBytes = 1024 }, false, host: host);

    internal async Task<HttpResponseMessage> EnviarComoCandidatoAsync(HttpMethod metodo, Guid processoId, object? corpo, bool inscricao, string? etag = null, string sufixo = "", WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        using HttpClient client = (host ?? fixture.Factory).CreateClient();
        string rota = $"/api/selecao/processos-seletivos/{processoId}/inscricao" + (inscricao ? sufixo : "/documentos/envios");
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        PrepararHeaders(pedido, inscricao, sufixo);
        if (etag is not null)
            pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        if (corpo is not null)
            pedido.Content = System.Net.Http.Json.JsonContent.Create(corpo);
        return await client.SendAsync(pedido);
    }
    internal static void PrepararHeaders(HttpRequestMessage pedido, bool inscricao, string sufixo)
    {
        pedido.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.AuthorizationScheme, Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.UserIdHeader, "sub-prazos-do-envio");
        pedido.Headers.TryAddWithoutValidation(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation(Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication.TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Headers.TryAddWithoutValidation("Accept", inscricao ? (sufixo == "/envio" ? "application/vnd.uniplus.recibo-da-inscricao.v1+json" : "application/vnd.uniplus.inscricao.v1+json") : "application/json");
    }

}
