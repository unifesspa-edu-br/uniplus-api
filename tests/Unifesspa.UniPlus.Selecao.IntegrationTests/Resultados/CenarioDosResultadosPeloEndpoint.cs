namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Resultados;

using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O PSR com a inscrição da candidata enviada e, quando o teste publica, o resultado preliminar da classificação com o prazo de
/// recurso. As requisições passam pela API inteira; a leitura do cálculo pode ser simulada ou usar o banco.
/// </summary>
internal sealed class CenarioDosResultadosPeloEndpoint : IAsyncDisposable
{
    private static readonly Guid BancaDoParecer = Guid.Parse("01a26286-9fce-7d2a-b309-57955dee12a3");
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private readonly HttpClient _cliente;

    private CenarioDasPublicacoesComContexto _processo = new();
    private bool _bancaGravada;

    private CenarioDosResultadosPeloEndpoint(WebApplicationFactory<HostAssemblyMarker> host, IResultadoDaPessoaNaClassificacao calculo)
    {
        _host = host;
        Calculo = calculo;
        _cliente = host.CreateClient();
    }

    internal IResultadoDaPessoaNaClassificacao Calculo { get; }

    internal Guid ProcessoId { get; private set; }

    internal Guid InscricaoId { get; private set; }

    internal Guid AtoId { get; private set; }

    internal Guid PrazoId { get; private set; }

    internal Guid[] InscricoesDoCalculo { get; private set; } = [];

    private string Resultados => $"/api/selecao/processos-seletivos/{ProcessoId}/inscricao/resultados";

    internal static async Task<CenarioDosResultadosPeloEndpoint> CriarAsync(CascadingFixture fixture, bool comPreliminar, bool leituraReal = false)
    {
        IResultadoDaPessoaNaClassificacao calculo = Substitute.For<IResultadoDaPessoaNaClassificacao>();
        CenarioDosResultadosPeloEndpoint cenario = new(
            leituraReal ? fixture.Factory.WithWebHostBuilder(_ => { }) : fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
                services => services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(calculo)))),
            calculo);
        await cenario.PrepararAsync(comPreliminar);

        return cenario;
    }

    internal Task<HttpResponseMessage> ListarAsync() =>
        InscricaoPelaBordaDeTeste.EnviarAsync(_cliente, HttpMethod.Get, Resultados, "resultados-da-inscricao", null, null, null);

    internal Task<HttpResponseMessage> ListarComoOutraPessoaAsync() =>
        ListarComoAsync(PersonasDeTeste.KevinCarvalho.Valor, "outra-conta");

    internal async Task<JsonElement> LerListaDaOutraInscricaoAsync()
    {
        using HttpResponseMessage resposta = await ListarComoAsync(PersonasDeTeste.KevinCarvalho.Valor, "conta-da-outra-inscricao");
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.OK);
    }

    internal async Task<JsonElement> LerListaAsync()
    {
        using HttpResponseMessage resposta = await ListarAsync();
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.OK);
    }

    /// <summary>O cálculo diz que a inscrição foi classificada na primeira modalidade da primeira oferta do edital.</summary>
    internal async Task ClassificarAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        VersaoConfiguracao versao = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>()
            .VersoesConfiguracao.SingleAsync(item => item.ProcessoSeletivoId == ProcessoId);
        ConfiguracaoDistribuicaoVagas oferta = new EnvelopeCodec().Reidratar(versao).Value!.Configuracao.Vagas.DistribuicaoVagas[0];
        ResultadoDaPessoaNoCurso noCurso = new(1, oferta.OfertaCursoOrigemId, SituacaoNoCurso.Classificada, oferta.Modalidades.First().Codigo);
        Calculo.ObterAsync(ProcessoId, AtoId, InscricaoId, Arg.Any<CancellationToken>())
            .Returns(new ResultadoDaPessoaNaClassificacao(versao.Id, [noCurso], Parecer: null, Sentido: null));
    }

    internal async Task GravarCalculoPublicadoAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.SingleAsync(item => item.ProcessoSeletivoId == ProcessoId);
        AtoDoProcesso ato = await banco.AtosDoProcesso.SingleAsync(item => item.Id == AtoId);
        CenarioDoCalculoDaClassificacao cenario = new(ProcessoId, versao.Id);
        Guid[] outras = await cenario.InscreverAsync(banco, 4);
        Guid eliminada = await EnviarOutraInscricaoAsync(escopo.ServiceProvider);
        InscricoesDoCalculo = [InscricaoId, .. outras, eliminada];
        CalculoDaClassificacao calculo = CriarCalculo(ItemDoCalculo(ato), versao, InscricoesDoCalculo, 1);
        new CalculosDaClassificacaoRepository(banco).Adicionar(calculo);
        banco.PublicacoesDoCalculo.Add(PublicacaoDoCalculo.Registrar(ato, calculo.Id, ItemDoCalculo(ato)));
        await banco.SaveChangesAsync();
    }

    internal async Task<ResultadoDaPessoaNaClassificacao?> LerCalculoAsync(Guid processoId, Guid atoId, Guid inscricaoId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<IResultadoDaPessoaNaClassificacao>()
            .ObterAsync(processoId, atoId, inscricaoId, CancellationToken.None);
    }

    internal async Task<string?> ImpedimentoDoRecursoRestritoAsync(Guid inscricaoId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        ResultadoRecorrivel resultado = (await servicos.GetRequiredService<LeituraDosResultadosRecorriveis>()
            .ObterAsync(ProcessoId, PrazoId, CancellationToken.None)).Value!;
        resultado = resultado with
        {
            Recurso = resultado.Recurso with
            {
                Parametros = resultado.Recurso.Parametros with { QuemPodeRecorrer = QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel },
            },
        };
        Inscricao inscricao = (await servicos.GetRequiredService<IInscricaoRepository>().ObterPorIdAsync(inscricaoId))!;
        return (await servicos.GetRequiredService<DireitoDaPessoaDeRecorrer>().ConferirAsync(resultado, inscricao, CancellationToken.None)).Error?.Code;
    }

    /// <summary>
    /// Grava o 2º cálculo, sem publicação. No ciclo do ato, a ordem das pessoas é invertida, mudando quem é classificada e quem é eliminada.
    /// No ciclo seguinte a ordem se mantém, e o parecer dele não substitui o do cálculo publicado.
    /// </summary>
    internal async Task GravarCalculoPosteriorAsync(bool noCicloSeguinte = false)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.SingleAsync(item => item.ProcessoSeletivoId == ProcessoId);
        AtoDoProcesso ato = await banco.AtosDoProcesso.SingleAsync(item => item.Id == AtoId);
        Guid[] pessoas = noCicloSeguinte ? InscricoesDoCalculo : [.. InscricoesDoCalculo.Reverse()];
        CalculoDaClassificacao calculo = CriarCalculo(ItemDoCalculo(ato, noCicloSeguinte ? 1 : 0), versao, pessoas, 2);
        new CalculosDaClassificacaoRepository(banco).Adicionar(calculo);
        await banco.SaveChangesAsync();
    }

    internal async Task<Guid> PublicarDefinitivoAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.SingleAsync(item => item.ProcessoSeletivoId == ProcessoId);
        AtoDoProcesso preliminar = await banco.AtosDoProcesso.SingleAsync(item => item.Id == AtoId);
        ConfiguracaoPublicada configuracao = new EnvelopeCodec().Reidratar(versao).Value!.Configuracao;
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.Single(f => f.Produtos.Any(p => p.Id == RecursoContraAClassificacaoDoPsr.ItemDoPreliminar(configuracao)));
        Guid itemId = fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).Id;
        AtoDoProcesso definitivo = RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(versao, preliminar.DocumentoPrincipalId, outroItem: (configuracao, itemId));
        CalculoDaClassificacao calculo = CriarCalculo(ItemDoCalculo(definitivo), versao, [.. InscricoesDoCalculo.Reverse()], 1);
        banco.Add(definitivo);
        new CalculosDaClassificacaoRepository(banco).Adicionar(calculo);
        banco.PublicacoesDoCalculo.Add(PublicacaoDoCalculo.Registrar(definitivo, calculo.Id, ItemDoCalculo(definitivo)));
        await banco.SaveChangesAsync();
        return definitivo.Id;
    }

    /// <summary>Grava um parecer de eliminação, de banca declarada no edital e com o motivo escolhido na versão, no cálculo indicado.</summary>
    internal async Task<MotivoDeDecisao> GravarParecerDeEliminacaoAsync(Guid inscricaoId, int numeroDoCalculo, string[] itens, string texto)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        await GarantirBancaDoParecerAsync(banco);
        CalculoDaClassificacao calculo = await LerCalculoDaPessoaAsync(servicos, numeroDoCalculo, inscricaoId);
        Guid motivoId = await GravarMotivoNaVersaoAsync(banco);
        ConteudoDoParecerDaClassificacao conteudo = new(motivoId, ItensDoEditalDescumpridos.Criar(itens, "itensDescumpridos").Value!,
            await CifrarAsync(servicos, texto));
        new PareceresDaClassificacaoRepository(banco).Adicionar(ParecerDaClassificacao.Registrar(
            calculo, SituacaoDaPessoaNoCalculo.DasPessoas(calculo, [inscricaoId]).Single(), BancaDoParecer, conteudo,
            new AutoriaDoRegistro("conta-ficticia", "Avaliadora de Teste", DateTimeOffset.UtcNow), null));
        await banco.SaveChangesAsync();
        return await banco.MotivosDeDecisao.AsNoTracking().SingleAsync(item => item.Id == motivoId);
    }

    // O mesmo leitor do registro de parecer: traz as participações da pessoa sem rastrear o cálculo no contexto que grava.
    private async Task<CalculoDaClassificacao> LerCalculoDaPessoaAsync(IServiceProvider servicos, int numeroDoCalculo, Guid inscricaoId)
    {
        Guid calculoId = await servicos.GetRequiredService<UniPlusDbContext>().CalculosDaClassificacao
            .Where(item => item.ProcessoSeletivoId == ProcessoId && item.NumeroDoCalculo == numeroDoCalculo)
            .Select(static item => item.Id).SingleAsync();
        return (await servicos.GetRequiredService<ILeitorDoCalculoDasInscricoes>().LerAsync(ProcessoId, calculoId, [inscricaoId]))!;
    }

    private async Task GarantirBancaDoParecerAsync(UniPlusDbContext banco)
    {
        if (_bancaGravada) return;
        await using NpgsqlConnection conexao = new(banco.Database.GetConnectionString());
        await conexao.OpenAsync();
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, _processo.InserirBancaRetirada(BancaDoParecer));
        _bancaGravada = true;
    }

    private async Task<Guid> GravarMotivoNaVersaoAsync(UniPlusDbContext banco)
    {
        Guid motivoId = await MotivoDoParecerDeTeste.GravarAsync(banco, SentidoDoMotivo.Desfavoravel);
        await banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao,
                subclassificacao, sentido, tipo_fase_origem_id, versao_do_edital_de_entrada, created_at)
            SELECT gen_random_uuid(), {ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido, {RecursoContraAClassificacaoDoPsr.FaseDoResultadoFinal}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivoId}
            """);
        return motivoId;
    }

    private static async Task<TextoSensivelCifrado> CifrarAsync(IServiceProvider servicos, string texto)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<ICifradorDeTextoSensivel>()
            .CifrarAsync(TextoSensivel.Criar(texto), CancellationToken.None);
    }

    private async Task<HttpResponseMessage> ListarComoAsync(string cpf, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(Resultados, UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, "resultados-da-inscricao");
        pedido.Headers.Remove(TestAuthHandler.CpfHeader);
        pedido.Headers.Remove(TestAuthHandler.UserIdHeader);
        pedido.Headers.Add(TestAuthHandler.CpfHeader, cpf);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, conta);

        return await _cliente.SendAsync(pedido);
    }

    private static CalculoDaClassificacao CriarCalculo(OcorrenciaDoItemDoEdital item, VersaoConfiguracao versao, Guid[] inscricoes, int numero)
    {
        Guid curso = new EnvelopeCodec().Reidratar(versao).Value!.Configuracao.Vagas.DistribuicaoVagas[0].OfertaCursoOrigemId;
        return CalculoDaClassificacao.Registrar(item, numero, new(versao.Id, Guid.CreateVersion7(), new string('b', 64)),
            ResultadosDaClassificacaoDeTeste.Concluida(inscricoes, curso),
            new("conta-ficticia", "Pessoa de teste", RecursoContraAClassificacaoDoPsr.PublicadoEm.AddMinutes(numero)));
    }

    private static OcorrenciaDoItemDoEdital ItemDoCalculo(AtoDoProcesso ato, int ciclosDepois = 0) =>
        OcorrenciaDoItemDoEdital.Criar(ato.ProcessoSeletivoId, ato.ItemDoEdital!, ato.CicloDoItem!.Value + ciclosDepois);

    public async ValueTask DisposeAsync()
    {
        _cliente.Dispose();
        await _host.DisposeAsync();
    }

    private async Task PrepararAsync(bool comPreliminar)
    {
        _processo = new();
        ProcessoId = _processo.Processo;
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using (NpgsqlConnection conexao = new(banco.Database.GetConnectionString()))
        {
            await conexao.OpenAsync();
            await _processo.PrepararOProcessoAsync(conexao);
        }

        PublicarOEdital(banco, _processo, comPreliminar);
        await EnviarAInscricaoAsync(escopo.ServiceProvider);
        await banco.SaveChangesAsync();
    }

    private void PublicarOEdital(UniPlusDbContext banco, CenarioDasPublicacoesComContexto processo, bool comPreliminar)
    {
        byte[] publicado = File.ReadAllBytes(Path.Join(
            AppContext.BaseDirectory, "Canonicalization", "Fixtures", "historicos-prd", "psr-publicado-em-producao.envelope.json"));
        VersaoConfiguracao edital = RecursoContraAClassificacaoDoPsr.Edital(processo.Processo, publicado);
        banco.Add(edital);
        if (!comPreliminar)
        {
            return;
        }

        AtoDoProcesso ato = RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(edital, processo.Documento);
        PrazoDeRecurso prazo = RecursoContraAClassificacaoDoPsr.Prazo(ato, edital);
        banco.AddRange(ato, prazo);
        (AtoId, PrazoId) = (ato.Id, prazo.Id);
    }

    private async Task EnviarAInscricaoAsync(IServiceProvider servicos)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(
            PersonasDeTeste.FernandaDrumond, ProcessoId, InscricaoPelaBordaDeTeste.Dono);
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, Guid.NewGuid().ToString("N")[..12]).Value!;
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
        InscricaoId = inscricao.Id;
    }

    private async Task<Guid> EnviarOutraInscricaoAsync(IServiceProvider servicos)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.KevinCarvalho, ProcessoId, "conta-da-outra-inscricao");
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, Guid.NewGuid().ToString("N")[..12]).Value!;
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await servicos.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
        return inscricao.Id;
    }
}
