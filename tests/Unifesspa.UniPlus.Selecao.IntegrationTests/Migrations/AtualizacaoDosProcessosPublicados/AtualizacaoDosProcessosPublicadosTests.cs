namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[CollectionDefinition("Atualizacao dos processos publicados", DisableParallelization = true)]
public sealed class ColecaoDaAtualizacaoDosProcessosPublicados;

[Collection("Atualizacao dos processos publicados")]
public sealed class AtualizacaoDosProcessosPublicadosTests : IAsyncLifetime, IDisposable
{
    private const string MigrationDasBancas = "UnificaIdentidadeDasBancas";
    private const string MigrationDaConclusaoDaFase = "RegistraAConclusaoDaFaseDoEnvio";
    private const string MigrationDasListasEDasCondicoesDasBancas = "AdicionaListasEMCondicoesDasBancas";
    private const string MigrationDoTotalHistoricoOpcional = "TornaOpcionalOTotalHistoricoDeInscritosSemLinha";
    private const string MigrationDosPedidosDeEmail = "AdicionaPedidosDeEmail";
    private const string MigrationDasListasDeConferencia = "AdicionaListasDeConferencia";
    private const string MigrationDoImpedimentoDeQuemAvaliou = "AdicionaImpedimentoDeQuemAvaliouNasBancas";
    private const string MigrationDoResultadoPorBanca = "AceitaOResultadoPorBancaNaFormaDeAberturaDoRecurso";
    private const string MigrationDoEnvioComCadastroEmAnalise = "AdicionaEnvioComCadastroEmAnaliseAoFormulario";
    private const string MigrationDasDesignacoesNaBanca = "AdicionaDesignacoesSubstituicoesETermoNaBanca";
    private const string MigrationDaCondicaoDoPublicoDaEtapa = "AdicionaCondicaoDoPublicoDaEtapa";
    private const string MigrationDoCadastroDoAssinante = "AdicionaOCadastroDoAssinante";
    private const string MigrationDaIdentidadeDaPublicacao = "GuardaAIdentidadeDaPublicacaoPorChamadaBancaECiclo";
    private const string MigrationDaRetiradaDeBanca = "AdicionaARetiradaDeBancaNaVersao";
    private const string MigrationDosAssinantesDaFase = "GuardaOsAssinantesDaFase";
    private const string MigrationDasPartesEDosRecebimentosDoEnvio = "AdicionaPartesERecebimentosDoEnvioAoInep";
    private const string MigrationDoLimiteDeConsultaDeConta = "CriaLimitesDeConsultaDeConta";
    private const string MigrationDaOrigemDoEnvioAoInep = "GuardaAOrigemDoEnvioAoInep";
    private const string MigrationDasTurmasDeIngresso = "AdicionaTurmasDeIngressoDaOfertaDeCurso";
    private const string MigrationDasCondicoesVazias = "RetiraAListaVaziaDeCondicoesDasExigenciasDosRascunhos";
    private const string MigrationDasDecisoesDaHomologacao = "AdicionaDecisoesDaHomologacao";
    private const string MigrationDaCoberturaDoCalendario = "DeclaraACoberturaDoCalendario";
    private const string MigrationDosTiposDeImportacaoDoInep = "AdmiteTiposDeImportacaoDoInepEDeBancaDaClassificacao";
    private const string MigrationDasSomasDaAvaliacao = "GravaASomaPonderadaEASomaDosPesosDaAvaliacao";
    private const string MigrationDeOrigem = "20261210185401_DesativaOpcaoNaoInformadoDeCorOuRaca";
    private readonly ApoioDaAtualizacaoDosProcessos _apoio = new();
    private BancoParadoNaMigrationAnterior _banco => _apoio.Banco;

    public async Task InitializeAsync()
    {
        await _apoio.InitializeAsync();
        string[] migracoes = [.. _banco.Contexto.Database.GetMigrations()];
        _banco.Anterior.Should().Be(MigrationDeOrigem, "o retrato exige a migration de origem");
        string[] pendentes = [.. migracoes.SkipWhile(migration => migration != _banco.Atual)];
        ConferirMigracoesPendentes(pendentes);
        (await _banco.Contexto.Database.GetAppliedMigrationsAsync()).Should().Equal(migracoes.SkipLast(MigracoesEsperadas.Length));
        (await _banco.Contexto.Database.GetPendingMigrationsAsync()).Should().Equal(pendentes);
    }

    private static readonly string[] MigracoesEsperadas =
    [
        MigrationDasBancas,
        MigrationDaConclusaoDaFase,
        MigrationDasListasEDasCondicoesDasBancas,
        MigrationDoTotalHistoricoOpcional,
        MigrationDosPedidosDeEmail,
        MigrationDasListasDeConferencia,
        MigrationDoImpedimentoDeQuemAvaliou,
        MigrationDoResultadoPorBanca,
        MigrationDoEnvioComCadastroEmAnalise,
        MigrationDasDesignacoesNaBanca,
        MigrationDaCondicaoDoPublicoDaEtapa,
        MigrationDoCadastroDoAssinante,
        MigrationDaIdentidadeDaPublicacao,
        MigrationDaRetiradaDeBanca,
        MigrationDosAssinantesDaFase,
        MigrationDasPartesEDosRecebimentosDoEnvio,
        MigrationDoLimiteDeConsultaDeConta,
        MigrationDaOrigemDoEnvioAoInep,
        MigrationDasTurmasDeIngresso,
        MigrationDasCondicoesVazias,
        MigrationDasDecisoesDaHomologacao,
        MigrationDaCoberturaDoCalendario,
        MigrationDosTiposDeImportacaoDoInep,
        MigrationDasSomasDaAvaliacao,
        "AdicionaOPreenchimentoDasVagas",
        "AdicionaAsLinhasEAsDecisoesDosConflitosDoInep",
        "ClassificaNomesDoCandidatoComoIdentificador",
        "AcrescentaRegrasDoPreenchimentoDasVagas",
    ];

    private static void ConferirMigracoesPendentes(string[] pendentes) =>
        pendentes.Select(migracao => migracao[(migracao.IndexOf('_', StringComparison.Ordinal) + 1)..]).Should().Equal(MigracoesEsperadas);

    public Task DisposeAsync() => _apoio.DisposeAsync();
    public void Dispose() => _apoio.Dispose();

    [Fact]
    public async Task Atualizar_ProcessosPublicados_PreservaDadosEBancasECriaTabelaDeConclusoesDeFase()
    {
        string retrato = await RetratoRestaurado.LerAsync();
        retrato.Should().Contain($"-- Relógio: {InstanteDoRetrato.Valor:yyyy-MM-dd'T'HH:mm:ss'Z'}");
        await RetratoRestaurado.RestaurarAsync(_banco, retrato);
        await RetratoRestaurado.ConferirContagensAsync(_banco, retrato);
        EstadoDosProcessos anterior = await EstadoDosProcessos.RegistrarAsync(_banco);
        await using HostDaAtualizacao host = new();
        await host.IniciarAsync(_banco.ConnectionString);
        (await _banco.Contexto.Database.GetAppliedMigrationsAsync()).Should().Equal(_banco.Contexto.Database.GetMigrations());
        (await _banco.Contexto.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        await anterior.ConferirAsync(_banco);
        await ConferenciaDasBancas.ConferirAsync(_banco);
        await ConferirEstruturasNovasAsync();
    }

    private async Task ConferirEstruturasNovasAsync()
    {
        await ConferenciaDaConclusaoDaFase.ConferirEstruturaEVazioAsync(_banco);
        await ConferenciaDasListasEDasCondicoesDasBancas.ConferirEstruturaEVazioAsync(_banco);
        await ConferenciaDasDecisoesDaHomologacao.ConferirEstruturaEVazioAsync(_banco);
    }

    [Fact]
    public async Task Atualizar_ProcessosPublicados_LeConfiguracaoEExportacaoDaVersaoOriginal()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] versoes) = await RestaurarEIniciarAsync(LerVersoesAsync);
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        await ConferenciaDasDecisoesDaHomologacao.ConferirEstruturaEVazioAsync(_banco);
        foreach (string versao in versoes) await ConferirVersaoAsync(cliente, versao.Split('|'));
    }

    [Fact]
    public async Task Atualizar_InscricoesEnviadas_LeInscricaoEComprovante()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, EstadoDosProcessos anterior) =
            await RestaurarEIniciarAsync(() => EstadoDosProcessos.RegistrarAsync(_banco));
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        foreach (JsonElement inscricao in anterior.Inscricoes.Values) await ConferirInscricaoAsync(cliente, inscricao);
    }

    [Fact]
    public async Task Atualizar_ProcessosPublicados_AceitaNovaInscricaoEAbreComprovante()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        foreach (string processo in processos)
        {
            Guid inscricao = await EnviarInscricaoAsync(cliente, host.Servicos, Guid.Parse(processo));
            await ConferenciaDaConclusaoDaFase.ConferirEnvioAsync(_banco, inscricao);
        }
    }

    [Fact]
    public async Task Atualizar_InscricaoEnviada_AbreAvaliacaoDoFormulario()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        foreach (string processo in processos) await ConferirAvaliacaoAsync(cliente, host.Servicos, Guid.Parse(processo));
    }

    private Task<(HostDaAtualizacao Host, HttpClient Cliente, string[] Processos)> PrepararProcessosAsync() =>
        _apoio.PrepararProcessosAsync();

    private async Task<(HostDaAtualizacao Host, HttpClient Cliente, T Dados)> RestaurarEIniciarAsync<T>(Func<Task<T>> lerDados)
    {
        await RetratoRestaurado.RestaurarAsync(_banco, await RetratoRestaurado.LerAsync());
        T dados = await lerDados();
        HostDaAtualizacao host = new();
        await host.IniciarAsync(_banco.ConnectionString);
        return (host, host.CriarCliente(), dados);
    }

    private async Task<string[]> LerVersoesAsync()
    {
        string[] versoes = await _banco.LerStringsAsync("SELECT processo_seletivo_id || '|' || id || '|' || hash_configuracao FROM selecao.versoes_configuracao ORDER BY processo_seletivo_id");
        versoes.Should().HaveCount(2);
        return versoes;
    }

    private static async Task ConferirAvaliacaoAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        string rota = $"/api/selecao/processos-seletivos/{processo}/inscricao";
        FormularioApresentadoDoProcessoDto[] formularios = await CriaInscricoesDoRetrato.LerFormulariosAsync(cliente, rota);
        InscricaoRequest conteudo = await CriaInscricoesDoRetrato.ConteudoAsync(servicos, processo, formularios);
        using HttpRequestMessage pedido = PedidoDaPersona.Criar(HttpMethod.Post, rota + "/avaliacoes", "avaliacao-da-inscricao", PersonaDoPedido.Fernanda);
        pedido.Content = JsonContent.Create(new { conteudo.Respostas, conteudo.Grupos });
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Analisar_TrocaDaOrdemPorPreenchimento_RetornaUmaParte()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        await ConferirTrocaNaAnaliseAsync(cliente, Guid.Parse(processos[0]));
    }

    private static async Task ConferirTrocaNaAnaliseAsync(HttpClient cliente, Guid processo)
    {
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        documento["preenchimentoDasVagas"] = TrocaDoRemanejamentoNoRetrato.CriarPreenchimento(documento["ordemDeRemanejamento"]!.AsObject());
        documento.Remove("ordemDeRemanejamento").Should().BeTrue();
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, documento, etag);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        ConferirAusenciaDeErrosDaTroca(corpo.GetProperty("errors"));
        ConferirErrosDoRetrato(corpo.GetProperty("errors"));
        corpo.GetProperty("partesAlteradas").EnumerateArray().Select(p => (p.GetProperty("codigo").GetString(), p.GetProperty("nome").GetString(), p.GetProperty("ponteiro").GetString())).Should().Equal(("preenchimento_das_vagas", "Preenchimento das vagas", "/preenchimentoDasVagas"));
    }

    private static (string Campo, string Codigo) ParDeErro(JsonElement erro) =>
        (erro.GetProperty("field").GetString()!, erro.GetProperty("code").GetString()!);

    private static void ConferirAusenciaDeErrosDaTroca(JsonElement erros)
    {
        (string Campo, string Codigo)[] pares = erros.EnumerateArray().Select(ParDeErro).ToArray();
        pares.Should().NotContain(p => p.Campo.StartsWith("/preenchimentoDasVagas", StringComparison.Ordinal)
            || p.Campo.StartsWith("/ordemDeRemanejamento", StringComparison.Ordinal)
            || p.Codigo.Contains("preenchimento_das_vagas", StringComparison.Ordinal), "o retrato mudou ou a troca introduziu erros");
    }

    private static void ConferirErrosDoRetrato(JsonElement erros)
    {
        (string Campo, string Codigo)[] esperados = [
            ("/identificacao", "uniplus.selecao.calendario_vigente.cobertura_nao_declarada"),
            ("/cronograma/fases/1/bancasRequeridas/0/modalidadesDaConvocacao", "uniplus.selecao.banca.modalidade_da_convocacao_obrigatoria"),
            ("/cronograma/fases/2/bancasRequeridas/0/modalidadesDaConvocacao", "uniplus.selecao.banca.modalidade_da_convocacao_obrigatoria"),
            ("/cronograma/fases/3/bancasRequeridas/0/modalidadesDaConvocacao", "uniplus.selecao.banca.modalidade_da_convocacao_obrigatoria"),
            ("/etapas/0/condicaoDoPublico", "uniplus.selecao.etapa.condicao_do_publico_obrigatoria"),
            ("/cronograma/fases/1/publicacoesPrevistas", "uniplus.selecao.homologacao_das_inscricoes.resultado_preliminar_ausente"),
            ("/cronograma/fases/1/regraRecurso", "uniplus.selecao.homologacao_das_inscricoes.regra_de_recurso_ausente"),
            ("/cronograma/fases/1/regraDeHomologacao/alternativas/0/condicoes/0", "uniplus.selecao.homologacao_das_inscricoes.fase_de_importacao_do_inep_nao_anterior"),
            ("/cronograma/fases/1/regraDeHomologacao/alternativas/1/condicoes/0", "uniplus.selecao.homologacao_das_inscricoes.fase_de_importacao_do_inep_nao_anterior"),
            ("/cronograma/fases/1/regraDeHomologacao/alternativas/2/condicoes/0", "uniplus.selecao.homologacao_das_inscricoes.fase_de_importacao_do_inep_nao_anterior"),
            ("/cronograma/fases/1/regraDeHomologacao", "uniplus.selecao.motivo_de_decisao.cobertura_insuficiente")
        ];
        erros.EnumerateArray().Select(ParDeErro).Should().Equal(esperados, "o retrato migrado mudou: a homologação das inscrições do retrato não tem preliminar nem regra de recurso");
    }

    [Fact]
    public async Task Atualizar_ProcessosPublicados_AbreAnaliseDaRetificacao()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        foreach (string identificador in processos)
            await RetificacaoAposAtualizacao.ConferirAnaliseAsync(cliente, Guid.Parse(identificador));
    }

    [Fact(DisplayName = "Retificar mantendo homologação sem recurso recusa a configuração")]
    public async Task Atualizar_ProcessosPublicados_RetificacaoQueMantemAHomologacaoSemCicloRecusa()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        Guid processo = Guid.Parse(processos[0]);
        JsonObject corpo = await RetificacaoAposAtualizacao.PrepararSemCicloAsync(cliente, host.Servicos, processo);
        int antes = await ContarVersoesAsync(processo);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, conteudo);
        conteudo.Should().Contain("resultado_preliminar_ausente").And.Contain("regra_de_recurso_ausente");
        (await ContarVersoesAsync(processo)).Should().Be(antes);
    }

    private async Task<int> ContarVersoesAsync(Guid processo) =>
        await _apoio.ContarVersoesAsync(processo);

    [Fact(DisplayName = "Retificar retirando a fase de homologação das inscrições grava uma nova versão")]
    public async Task Atualizar_ProcessosPublicados_RetificacaoQueRetiraAFaseDeHomologacaoPassa()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        Guid processo = Guid.Parse(processos[0]);
        JsonObject corpo = await RetificacaoAposAtualizacao.PrepararSemCicloAsync(cliente, host.Servicos, processo);
        string chave = RetificacaoAposAtualizacao.RetirarFaseDeHomologacao(corpo["configuracao"]!.AsObject());
        int antes = await ContarVersoesAsync(processo);
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await ContarVersoesAsync(processo)).Should().Be(antes + 1);
        await ConferirFaseDasVersoesAsync(processo, chave);
    }

    private async Task ConferirFaseDasVersoesAsync(Guid processo, string chave)
    {
        string[] registros = await _banco.LerStringsAsync($"SELECT conteudo_da_configuracao::text FROM selecao.versoes_configuracao WHERE processo_seletivo_id = '{processo}' ORDER BY numero_versao");
        registros.Should().HaveCount(2);
        TemFaseNaVersao(JsonNode.Parse(registros[0])!, chave).Should().BeTrue();
        TemFaseNaVersao(JsonNode.Parse(registros[1])!, chave).Should().BeFalse();
    }

    private static bool TemFaseNaVersao(JsonNode configuracao, string chave) => configuracao["cronogramaFases"]!["fases"]!.AsArray()
        .Any(fase => fase!["chave"]!.GetValue<string>() == chave);

    [Fact]
    public async Task Atualizar_ProcessosPublicados_AceitaRetificacaoComVersaoVigente()
    {
        (HostDaAtualizacao hostIniciado, HttpClient clienteCriado, string[] processos) = await PrepararProcessosAsync();
        await using HostDaAtualizacao host = hostIniciado;
        using HttpClient cliente = clienteCriado;
        foreach ((string identificador, int indice) in processos.Select((id, indice) => (id, indice)))
        {
            await RetificacaoAposAtualizacao.ConferirEnvioAsync(cliente, host.Servicos, Guid.Parse(identificador), indice == 0);
        }
    }

    private static async Task<Guid> EnviarInscricaoAsync(HttpClient cliente, IServiceProvider servicos, Guid processo)
    {
        string rota = $"/api/selecao/processos-seletivos/{processo}/inscricao";
        using HttpRequestMessage inicio = PedidoDeKevin(HttpMethod.Post, rota, "inscricao");
        using HttpResponseMessage iniciada = await cliente.SendAsync(inicio);
        iniciada.StatusCode.Should().Be(HttpStatusCode.OK, await iniciada.Content.ReadAsStringAsync());
        using JsonDocument rascunho = JsonDocument.Parse(await iniciada.Content.ReadAsStringAsync());
        FormularioApresentadoDoProcessoDto[] formularios = await CriaInscricoesDoRetrato.LerFormulariosAsync(cliente, rota);
        InscricaoRequest conteudo = await CriaInscricoesDoRetrato.ConteudoAsync(servicos, processo, formularios);
        await EnviarEConferirComprovanteAsync(cliente, rota, rascunho.RootElement, conteudo);
        return rascunho.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task EnviarEConferirComprovanteAsync(HttpClient cliente, string rota, JsonElement rascunho, InscricaoRequest conteudo)
    {
        Dictionary<string, JsonElement> respostas = new(conteudo.Respostas!, StringComparer.Ordinal);
        respostas["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.KevinCarvalho.Valor);
        respostas["NOME"] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeKevinCarvalho);
        respostas["EMAIL"] = JsonSerializer.SerializeToElement("kevin.carvalho@example.com");
        using HttpRequestMessage envio = PedidoDeKevin(HttpMethod.Post, rota + "/envio", "recibo-da-inscricao");
        envio.Headers.TryAddWithoutValidation("If-Match", rascunho.GetProperty("eTag").GetString());
        envio.Content = JsonContent.Create(conteudo with { Respostas = respostas });
        using HttpResponseMessage resposta = await cliente.SendAsync(envio);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        Guid inscricao = rascunho.GetProperty("id").GetGuid();
        using HttpRequestMessage pedido = PedidoDeKevin(HttpMethod.Get, $"/api/selecao/inscricoes/{inscricao}/comprovantes/1", "comprovante-inscricao");
        using HttpResponseMessage comprovante = await cliente.SendAsync(pedido);
        comprovante.StatusCode.Should().Be(HttpStatusCode.OK, await comprovante.Content.ReadAsStringAsync());
    }

    private static HttpRequestMessage PedidoDeKevin(HttpMethod metodo, string rota, string recurso) =>
        PedidoDaPersona.CriarComChaveDeIdempotencia(metodo, rota, recurso, PersonaDoPedido.Kevin);

    private static async Task ConferirVersaoAsync(HttpClient cliente, string[] versao)
    {
        string rota = $"/api/selecao/processos-seletivos/{versao[0]}";
        using HttpResponseMessage snapshot = await LerAsync(cliente, rota + "/snapshot-vigente", "snapshot-vigente-processo-seletivo");
        using JsonDocument corpo = JsonDocument.Parse(await snapshot.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("snapshotPublicacaoId").GetGuid().Should().Be(Guid.Parse(versao[1]));
        corpo.RootElement.GetProperty("hashConfiguracao").GetString().Should().Be(versao[2].Trim());
        using HttpResponseMessage exportacao = await LerComoAdministradorAsync(cliente, rota + "/configuracao?versao=1", "configuracao-de-processo-seletivo");
        exportacao.Headers.ETag!.Tag.Should().Be($"\"{versao[2].Trim()}\"");
        using JsonDocument documento = JsonDocument.Parse(await exportacao.Content.ReadAsStringAsync());
        documento.RootElement.ValueKind.Should().Be(JsonValueKind.Object);
    }

    private static async Task ConferirInscricaoAsync(HttpClient cliente, JsonElement inscricao)
    {
        Guid processo = inscricao.GetProperty("processo").GetGuid();
        Guid identificador = inscricao.GetProperty("id").GetGuid();
        using HttpResponseMessage resposta = await LerAsync(cliente, $"/api/selecao/processos-seletivos/{processo}/inscricao", "inscricao");
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("id").GetGuid().Should().Be(identificador);
        ConferenciaDaConclusaoDaFase.ConferirFormularioEnviado(inscricao, corpo.RootElement);
        JsonElement formulario = corpo.RootElement.GetProperty("formulario");
        formulario.GetProperty("respostas").GetProperty("NOME").GetString().Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        ConferenciaDoPreenchimento.Conferir(inscricao, formulario);
        using HttpResponseMessage comprovante = await LerAsync(cliente, $"/api/selecao/inscricoes/{identificador}/comprovantes/1", "comprovante-inscricao");
        using JsonDocument recibo = JsonDocument.Parse(await comprovante.Content.ReadAsStringAsync());
        ConferenciaDoPreenchimento.ConferirComprovante(inscricao, recibo.RootElement);
    }

    private static Task<HttpResponseMessage> LerAsync(HttpClient cliente, string rota, string recurso) =>
        EnviarLeituraAsync(cliente, PedidoDaPersona.Criar(HttpMethod.Get, rota, recurso, PersonaDoPedido.Fernanda));

    private static Task<HttpResponseMessage> LerComoAdministradorAsync(HttpClient cliente, string rota, string recurso) =>
        EnviarLeituraAsync(cliente, PedidoDaPersona.CriarParaAdministrador(HttpMethod.Get, rota, recurso));

    private static async Task<HttpResponseMessage> EnviarLeituraAsync(HttpClient cliente, HttpRequestMessage pedido)
    {
        using (pedido)
        {
            HttpResponseMessage resposta = await cliente.SendAsync(pedido);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
            return resposta;
        }
    }
}
