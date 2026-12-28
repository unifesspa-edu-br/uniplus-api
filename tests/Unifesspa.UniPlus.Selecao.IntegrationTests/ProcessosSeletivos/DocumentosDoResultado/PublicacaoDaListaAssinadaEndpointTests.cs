namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Npgsql;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

using ArquivoAssinado = Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado.CenarioDoAssinadoPelaRota.ArquivoAssinado;

/// <summary>Publicação do resultado com os arquivos assinados recebidos pelas rotas.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class PublicacaoDaListaAssinadaEndpointTests(CascadingFixture fixture, MinioContainerFixture minio)
    : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 documento fictício assinado"u8];
    private readonly ArmazenamentoVerificadoDeTeste _armazenamento = new(minio, "publicacao-lista-assinada");
    private WebApplicationFactory<HostAssemblyMarker>? _host;
    private WebApplicationFactory<HostAssemblyMarker> Host => _host ?? throw new InvalidOperationException("Servidor não iniciado.");

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
        await _armazenamento.PrepararAsync();
        await _armazenamento.GravarVerificadoAsync("preparo", Pdf, "application/pdf");
        _host = DocumentoPelaRotaDeTeste.CriarHost(fixture).WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(_armazenamento.Verificados))));
    }

    public async Task DisposeAsync() => await Host.DisposeAsync();

    [Fact(DisplayName = "A publicação registra os assinantes da geração e os arquivos assinados na ordem das partes")]
    public async Task Publicar_ComAssinados_RegistraAssinantesEAnexos()
    {
        (_, CenarioDoAssinadoPelaRota cenario) = await CriarAsync();
        Guid[] partes = await cenario.PartesAsync();
        partes.Should().HaveCount(2);
        ArquivoAssinado[] assinados = await cenario.ReceberTodosAsync(partes, _armazenamento);
        Guid principal = await cenario.PrincipalAsync();

        Guid atoId = (await CorpoAsync(await cenario.PublicarListaAsync(principal, [.. assinados.Reverse()]), HttpStatusCode.Created))
            .GetProperty("atoId").GetGuid();

        await ConferirAtoAsync(atoId, cenario.DocumentoId, assinados);
    }

    [Fact(DisplayName = "A publicação com documento e assinante informados é recusada")]
    public async Task Publicar_ComDocumentoEAssinante_Recusa()
    {
        (_, CenarioDoAssinadoPelaRota cenario) = await CriarAsync();
        ArquivoAssinado[] assinados = await cenario.ReceberTodosAsync(await cenario.PartesAsync(), _armazenamento);
        Guid principal = await cenario.PrincipalAsync();
        JsonElement recusa = await CorpoAsync(await cenario.PublicarListaAsync(principal, assinados, "Responsável fictício"), HttpStatusCode.UnprocessableEntity);
        recusa.GetRawText().Should().Contain(PublicacaoDoResultadoErrorCodes.AssinanteDefinidoNaGeracao);
    }

    [Fact(DisplayName = "A publicação e a consulta de impedimentos recusam o documento quando seus dados mudam")]
    public async Task Publicar_DadosAlterados_RecusaEInformaImpedimento()
    {
        (DocumentoPelaRotaDeTeste rotas, CenarioDoAssinadoPelaRota cenario) = await CriarAsync();
        ArquivoAssinado[] assinados = await cenario.ReceberTodosAsync(await cenario.PartesAsync(), _armazenamento);
        Guid principal = await cenario.PrincipalAsync();
        await cenario.AlterarDadosAsync();

        JsonElement recusa = await CorpoAsync(await cenario.PublicarListaAsync(principal, assinados), HttpStatusCode.UnprocessableEntity);
        JsonElement impedimentos = await ImpedimentosAsync(rotas);

        recusa.GetRawText().Should().Contain(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        Codigos(impedimentos).Should().Contain(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
    }

    [Fact(DisplayName = "A publicação recusa o identificador de um assinado substituído")]
    public async Task Publicar_AssinadoSubstituido_RecusaIdentificadorAnterior()
    {
        (_, CenarioDoAssinadoPelaRota cenario) = await CriarAsync();
        Guid[] partes = await cenario.PartesAsync();
        ArquivoAssinado[] assinados = await cenario.ReceberTodosAsync(partes, _armazenamento);
        await cenario.ReceberAsync(partes[0], _armazenamento);
        Guid principal = await cenario.PrincipalAsync();

        JsonElement recusa = await CorpoAsync(await cenario.PublicarListaAsync(principal, assinados), HttpStatusCode.UnprocessableEntity);

        recusa.GetRawText().Should().Contain(PublicacaoDoResultadoErrorCodes.ArquivoAssinadoSubstituido);
    }

    [Fact(DisplayName = "A publicação e a consulta de impedimentos informam a falta de arquivos assinados")]
    public async Task Publicar_SemAssinados_RecusaEInformaImpedimento()
    {
        (DocumentoPelaRotaDeTeste rotas, CenarioDoAssinadoPelaRota cenario) = await CriarAsync();
        Guid principal = await cenario.PrincipalAsync();

        JsonElement recusa = await CorpoAsync(await cenario.PublicarListaAsync(principal, []), HttpStatusCode.UnprocessableEntity);
        JsonElement impedimentos = await ImpedimentosAsync(rotas);

        recusa.GetRawText().Should().Contain(PublicacaoDoResultadoErrorCodes.SemArquivoAssinado);
        Codigos(impedimentos).Should().Contain(PublicacaoDoResultadoErrorCodes.SemArquivoAssinado);
    }

    [Fact(DisplayName = "A verificação do assinado espera a publicação liberar o processo")]
    public async Task Verificacao_ComProcessoTravado_EsperaOCommit()
    {
        (DocumentoPelaRotaDeTeste rotas, CenarioDoAssinadoPelaRota cenario) = await CriarAsync();
        Guid assinado = await CriarEmVerificacaoAsync(cenario.ArquivoId);
        await using AsyncServiceScope primeira = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = primeira.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        await primeira.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().TravarAsync(rotas.ProcessoId);
        Task verificacao = await IniciarEConferirQueEsperaAsync(banco, () => RegistrarResultadoAsync(assinado));
        await transacao.CommitAsync();
        await verificacao;
        await ConferirSituacaoAsync(assinado, StatusArquivoEnviado.Confirmado);
    }

    [Fact(DisplayName = "A publicação espera a confirmação do novo assinado e recusa o anterior")]
    public async Task Publicacao_ComVerificacaoNaoConfirmada_EsperaERecusaAssinadoAnterior()
    {
        (DocumentoPelaRotaDeTeste rotas, CenarioDoAssinadoPelaRota cenario) = await CriarAsync();
        ArquivoAssinado[] anteriores = await cenario.ReceberTodosAsync(await cenario.PartesAsync(), _armazenamento);
        Guid novo = await CriarEmVerificacaoAsync(anteriores[0].ArquivoId);
        Guid principal = await cenario.PrincipalAsync();
        await using AsyncServiceScope primeira = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = primeira.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        await RegistrarResultadoAsync(primeira.ServiceProvider, novo);
        Task<HttpResponseMessage> publicacao = await IniciarEConferirQueEsperaAsync(banco, () => cenario.PublicarListaAsync(principal, anteriores));
        await transacao.CommitAsync();
        JsonElement recusa = await CorpoAsync(await publicacao, HttpStatusCode.UnprocessableEntity);
        recusa.GetRawText().Should().Contain(PublicacaoDoResultadoErrorCodes.ArquivoAssinadoSubstituido);
    }

    [Fact(DisplayName = "A verificação de documento de ato não espera a trava do processo")]
    public async Task Verificacao_DocumentoDeAto_NaoEsperaProcessoTravado()
    {
        (DocumentoPelaRotaDeTeste rotas, _) = await CriarAsync();
        Guid documento = await CriarDocumentoDeAtoEmVerificacaoAsync(rotas.ProcessoId);
        await using AsyncServiceScope primeira = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = primeira.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        await primeira.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>().TravarAsync(rotas.ProcessoId);
        await RegistrarResultadoAsync(documento).WaitAsync(TimeSpan.FromSeconds(10));
        await ConferirSituacaoAsync(documento, StatusArquivoEnviado.Confirmado);
        await transacao.CommitAsync();
    }

    private async Task<TTarefa> IniciarEConferirQueEsperaAsync<TTarefa>(UniPlusDbContext banco, Func<TTarefa> iniciar) where TTarefa : Task
    {
        int pid = ((NpgsqlConnection)banco.Database.GetDbConnection()).ProcessID;
        TTarefa tarefa = iniciar();
        await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(fixture.Factory.Services, pid, "processos_seletivos");
        tarefa.IsCompleted.Should().BeFalse();
        return tarefa;
    }

    private async Task<Guid> CriarEmVerificacaoAsync(Guid arquivoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ArquivoDoResultado parte = await banco.Set<ArquivoDoResultado>().SingleAsync(item => item.Id == arquivoId);
        DocumentoAPublicar gerado = await banco.Set<DocumentoAPublicar>().SingleAsync(item => item.Id == parte.DocumentoAPublicarId);
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, TimeProvider.System, TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("etag-de-teste").IsSuccess.Should().BeTrue();
        banco.Add(assinado);
        await banco.SaveChangesAsync();
        return assinado.Id;
    }

    private async Task<Guid> CriarDocumentoDeAtoEmVerificacaoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processoId, FinalidadeDoDocumento.DocumentoDeAto,
            "ato.pdf", "application/pdf", TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        documento.EnviarParaVerificacao("etag-de-teste").IsSuccess.Should().BeTrue();
        banco.Add(documento);
        await banco.SaveChangesAsync();
        return documento.Id;
    }

    private async Task RegistrarResultadoAsync(Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        await RegistrarResultadoAsync(escopo.ServiceProvider, id);
        await transacao.CommitAsync();
    }

    private static Task<IEnumerable<object>> RegistrarResultadoAsync(IServiceProvider servicos, Guid id) =>
        RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandler.Handle(
            new ResultadoDaVerificacaoDeArquivo(id, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica,
                new string('a', 64), 2048, FormatoDoArquivo.Pdf)
            { InicioConferido = true },
            servicos.GetRequiredService<IDocumentoAPublicarRepository>(), servicos.GetRequiredService<IProcessoSeletivoRepository>(),
            servicos.GetRequiredService<IUnitOfWork>(), TimeProvider.System, NullLogger.Instance, default);

    private async Task ConferirSituacaoAsync(Guid id, StatusArquivoEnviado situacao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        DocumentoAPublicar documento = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<DocumentoAPublicar>().SingleAsync(item => item.Id == id);
        documento.Situacao.Should().Be(situacao);
    }

    private async Task<(DocumentoPelaRotaDeTeste Rotas, CenarioDoAssinadoPelaRota Cenario)> CriarAsync()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, Host);
        CenarioDoAssinadoPelaRota cenario = new(fixture, Host, rotas, _armazenamento.Verificados);
        await cenario.PrepararAsync(DateTimeOffset.UtcNow, "Espera");
        return (rotas, cenario);
    }

    private async Task<JsonElement> ImpedimentosAsync(DocumentoPelaRotaDeTeste rotas) => await CorpoAsync(await ConsultarAsync(Host,
        $"/api/selecao/processos-seletivos/{rotas.ProcessoId}/produtos-previstos/{HostComCalculoDeTeste.Resultado.Id}/impedimentos-da-publicacao"), HttpStatusCode.OK);

    private static string?[] Codigos(JsonElement resposta) => [.. resposta.GetProperty("impedimentosDaPrimeiraPublicacao").EnumerateArray()
        .Select(static impedimento => impedimento.GetProperty("codigo").GetString())];

    private async Task ConferirAtoAsync(Guid atoId, Guid documentoId, ArquivoAssinado[] assinados)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoDoResultado documento = await banco.Set<DocumentoDoResultado>().Include(item => item.Assinantes).Include(item => item.Arquivos).SingleAsync(item => item.Id == documentoId);
        AtoDoProcesso ato = await banco.Set<AtoDoProcesso>().SingleAsync(item => item.Id == atoId);
        Guid[] anexos = await banco.Set<AnexoDoAtoDoProcesso>().Where(item => item.AtoDoProcessoId == atoId)
            .OrderBy(item => item.Ordem).Select(item => item.DocumentoAPublicarId).ToArrayAsync();
        documento.AssinantesAptos().Should().NotBeEmpty();
        ato.Assinante.Should().Be(AssinantesDaEmissao.NomesNoAto(documento.AssinantesAptos()));
        Guid[] planilhas = [.. documento.Arquivos.Where(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods)
            .OrderBy(static arquivo => arquivo.Anexo).ThenBy(static arquivo => arquivo.Parte).Select(static arquivo => arquivo.DocumentoAPublicarId)];
        anexos.Should().Equal(assinados.Select(static par => par.AssinadoId).Concat(planilhas));
    }
}
