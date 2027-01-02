namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;

/// <summary>
/// Um recurso encaminhado à banca de recurso do edital, que decide com dois votos de três titulares, e os pedidos que a banca faz
/// pela API. Todos os integrantes recebem as permissões de julgar e de presidir, para que só a designação os distinga.
/// </summary>
internal sealed partial class CenarioDaVotacaoPelaApi : IAsyncDisposable
{
    internal const string Justificativa = "Justificativa fictícia da banca.";

    private readonly CascadingFixture _fixture;

    private CenarioDaVotacaoPelaApi(CascadingFixture fixture, CenarioDeDesignacaoParaAutorizacao processo, VinculosDaBanca banca, JulgamentoDeRecurso julgamento) =>
        (_fixture, Processo, Banca, Julgamento) = (fixture, processo, banca, julgamento);

    internal CenarioDeDesignacaoParaAutorizacao Processo { get; }
    internal VinculosDaBanca Banca { get; }
    internal JulgamentoDeRecurso Julgamento { get; }
    internal DesignacaoNaBanca Presidencia { get; private set; } = null!;
    internal DesignacaoNaBanca Vice { get; private set; } = null!;
    internal DesignacaoNaBanca Integrante { get; private set; } = null!;

    internal string Rota =>
        $"/api/selecao/processos-seletivos/{Processo.ProcessoId}/fases/{Banca.FaseId}/bancas/{Banca.BancaId}/julgamentos-de-recurso/{Julgamento.Id}";

    /// <summary>
    /// A banca completa, com o prazo de recurso já terminado; sem regra informada, decide com dois votos, e sem forma de atribuição
    /// informada, o edital não a declara.
    /// </summary>
    /// <param name="daChamada">Se o recurso contesta uma decisão da fase tomada em uma chamada.</param>
    /// <param name="impedeQuemAvaliou">Se a banca declara que quem avaliou não julga o recurso.</param>
    internal static async Task<CenarioDaVotacaoPelaApi> CriarAsync(
        CascadingFixture fixture, RegraDeDeliberacao? regra = null, TipoMotivoDeDecisao materia = TipoMotivoDeDecisao.Classificacao,
        string? formaDeAtribuicao = null, bool daChamada = false, bool impedeQuemAvaliou = false)
    {
        CenarioDaVotacaoPelaApi cenario = await SoComAPresidenciaAsync(
            fixture, DateTimeOffset.UtcNow.AddHours(-1), regra, materia, (formaDeAtribuicao, daChamada, impedeQuemAvaliou));
        await cenario.CompletarBancaAsync();
        return cenario;
    }

    internal static async Task<CenarioDaVotacaoPelaApi> DaInscricaoAsync(
        CascadingFixture fixture, CenarioDeDesignacaoParaAutorizacao processo, Guid inscricaoId)
    {
        VinculosDaBanca banca = await processo.BancaDeRecursoAsync();
        DecisaoContestada decisao = await JulgamentoComRecursoNoBanco.DecisaoDaFaseAsync(processo, TipoMotivoDeDecisao.Classificacao);
        (JulgamentoDeRecurso julgamento, _) = await JulgamentoComRecursoNoBanco.GravarDaInscricaoAsync(
            fixture.Factory.Services, processo, inscricaoId, (decisao, null), banca.BancaId);
        CenarioDaVotacaoPelaApi cenario = new(fixture, processo, banca, julgamento);
        cenario.Presidencia = await cenario.DesignarAsync(FuncaoNaBanca.Presidencia);
        await cenario.CompletarBancaAsync();
        return cenario;
    }

    internal static async Task<CenarioDaVotacaoPelaApi> DoJulgamentoAsync(
        CascadingFixture fixture, CenarioDeDesignacaoParaAutorizacao processo, VinculosDaBanca banca, JulgamentoDeRecurso julgamento)
    {
        CenarioDaVotacaoPelaApi cenario = new(fixture, processo, banca, julgamento);
        cenario.Presidencia = await cenario.DesignarAsync(FuncaoNaBanca.Presidencia);
        await cenario.CompletarBancaAsync();
        return cenario;
    }

    private async Task CompletarBancaAsync()
    {
        Vice = await DesignarAsync(FuncaoNaBanca.VicePresidencia);
        Integrante = await DesignarAsync(FuncaoNaBanca.Integrante);
    }

    /// <summary>A banca com um titular só, dos três que o edital exige.</summary>
    internal static async Task<CenarioDaVotacaoPelaApi> SoComAPresidenciaAsync(
        CascadingFixture fixture, DateTimeOffset fimDoPrazo, RegraDeDeliberacao? regra = null,
        TipoMotivoDeDecisao materia = TipoMotivoDeDecisao.Classificacao,
        (string? FormaDeAtribuicao, bool DaChamada, bool ImpedeQuemAvaliou) edital = default)
    {
        CenarioDeDesignacaoParaAutorizacao processo = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), 3650, regrasDaFase: (regra, null),
            declararNoProcesso: declarado => DeclararNosRecursos(declarado, regra, edital.FormaDeAtribuicao, edital.ImpedeQuemAvaliou));
        VinculosDaBanca banca = await processo.BancaDeRecursoAsync();
        JulgamentoDeRecurso julgamento = await JulgamentoComRecursoNoBanco.GravarContraAsync(
            fixture.Factory.Services, processo, PersonasDeTeste.FernandaDrumond, fimDoPrazo,
            edital.DaChamada
                ? await DecisaoDeUmaChamadaAsync(processo, materia)
                : await JulgamentoComRecursoNoBanco.DecisaoDaFaseAsync(processo, materia),
            banca.BancaId);
        CenarioDaVotacaoPelaApi cenario = new(fixture, processo, banca, julgamento);
        cenario.Presidencia = await cenario.DesignarAsync(FuncaoNaBanca.Presidencia);
        return cenario;
    }

    internal static void DeclararNosRecursos(
        ProcessoSeletivo processo, RegraDeDeliberacao? regra, string? forma, bool impedeQuemAvaliou)
    {
        // Onde uma só pessoa decide, o edital não se publica sem dizer como o recurso é atribuído.
        forma ??= regra is { Modo: not ModoDeDeliberacao.ColegiadaComVotacao } ? "MANUAL" : null;
        BancaRequerida recursos = processo.CronogramaFases.Single().BancasRequeridas
            .Single(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos);
        recursos.DeclararDistribuicaoDosCadastros(limite: null, forma, "banca de recursos").IsSuccess.Should().BeTrue();
        recursos.DeclararImpedimentoDeQuemAvaliou(impedeQuemAvaliou);
    }

    // A consulta da banca diz o número da chamada contestada: ela precisa existir no Ingresso.
    private static async Task<DecisaoContestada> DecisaoDeUmaChamadaAsync(
        CenarioDeDesignacaoParaAutorizacao processo, TipoMotivoDeDecisao materia)
    {
        Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(processo.ProcessoId, processo.VersaoId, "fase", 1);
        processo.Contexto.Set<Chamada>().Add(chamada);
        await processo.Contexto.SaveChangesAsync();
        return await JulgamentoComRecursoNoBanco.DecisaoDaFaseAsync(processo, materia, chamada.Id);
    }

    /// <summary>
    /// Grava o parecer que a pessoa designada na banca de homologação deu sobre os documentos da inscrição que recorre, na chamada
    /// contestada.
    /// </summary>
    internal Task AvaliadaPorAsync(DesignacaoNaBanca quem) => EncaminhamentosDeTeste.AvaliadaPorAsync(
        Processo, new(Guid.CreateVersion7(), Julgamento.InscricaoId, "AC"), Julgamento.ChamadaId, quem);

    /// <summary>A pessoa informada passa a integrar a banca de recurso.</summary>
    internal Task<DesignacaoNaBanca> IncluirNaBancaAsync(PessoaDaBanca pessoa) =>
        Processo.DesignarAsync(Banca, new PessoaDaBanca(pessoa.Emissor, pessoa.ContaId), FuncaoNaBanca.Integrante);

    /// <summary>A mesma conta avalia na banca de homologação e, com a permissão de julgar, integra a de recurso.</summary>
    internal async Task<(DesignacaoNaBanca NaAnalise, DesignacaoNaBanca NoRecurso)> DesignarNasDuasBancasAsync()
    {
        DesignacaoNaBanca noRecurso = await DesignarSoParaJulgarAsync();
        DesignacaoNaBanca naAnalise = await Processo.DesignarAsync(
            Processo.Banca, new PessoaDaBanca(noRecurso.Pessoa.Emissor, noRecurso.Pessoa.ContaId), FuncaoNaBanca.Integrante);
        return (naAnalise, noRecurso);
    }

    internal static string PermissaoDeJulgar => PermissaoSelecao.RecursosJulgar.Codigo;

    internal Task<DesignacaoNaBanca> DesignarAsync(FuncaoNaBanca funcao, TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular) =>
        DesignarComAsync(funcao, titularidade, PermissaoSelecao.RecursosJulgar.Codigo, PermissaoSelecao.RecursosPresidirJulgamento.Codigo);

    /// <summary>Um integrante com a permissão de julgar e sem a de presidir o julgamento.</summary>
    internal Task<DesignacaoNaBanca> DesignarSoParaJulgarAsync(TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular) =>
        DesignarComAsync(FuncaoNaBanca.Integrante, titularidade, PermissaoSelecao.RecursosJulgar.Codigo);

    private async Task<DesignacaoNaBanca> DesignarComAsync(FuncaoNaBanca funcao, TitularidadeNaBanca titularidade, params string[] permissoes)
    {
        string conta = $"votacao.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(_fixture.Factory.Services, conta, UnidadesDeTeste.Ceps.OrigemId, permissoes);
        return await Processo.DesignarAsync(Banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), funcao, titularidade);
    }

    /// <summary>Um suplente passa a atuar no lugar do integrante, a partir de agora.</summary>
    internal Task SubstituirOIntegranteAsync(DesignacaoNaBanca suplente) => SubstituirAsync(Integrante, suplente);

    /// <summary>Um suplente passa a atuar no lugar do titular, a partir de agora.</summary>
    internal Task SubstituirAsync(DesignacaoNaBanca titular, DesignacaoNaBanca suplente) => Processo.SubstituirAsync(
        titular, suplente, PeriodoDaSubstituicao.Criar(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1)));

    /// <summary>
    /// Registra a proposta direto no banco, dando o prazo de recurso por encerrado, para que os testes das recusas tenham uma
    /// proposta antes do fim dele.
    /// </summary>
    internal async Task<Guid> ProporAsync()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        AtuacaoNoJulgamento atuacao = new(new(Presidencia.Pessoa, LugaresDaBanca.Em(new(Banca.BancaId, [Presidencia], []), agora),
            CenarioDoJulgamentoEmCurso.Regra(), Instante: agora), new(agora, DocumentosPorConcluir: 0));
        return (await GravarAsync(julgamento => julgamento.Propor(atuacao).ValorEsperado())).Id;
    }

    /// <summary>Registra a proposta pela rota e devolve o identificador dela.</summary>
    internal async Task<Guid> PropostaRegistradaAsync(DesignacaoNaBanca quem) =>
        (await LerAsync(RegistrarPropostaAsync(quem), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    /// <summary>Uma proposta registrada direto no banco, aprovada com a votação encerrada.</summary>
    internal async Task<Guid> ProporEAprovarAsync()
    {
        Guid proposta = await ProporAsync();
        await AprovarAsync(proposta);
        return proposta;
    }

    /// <summary>Dois integrantes votam a favor, e a presidência encerra a votação.</summary>
    internal Task AprovarAsync(Guid propostaId) => VotarEEncerrarAsync(propostaId, "FAVORAVEL");

    /// <summary>Dois integrantes votam no sentido informado, e a presidência encerra a votação.</summary>
    internal async Task VotarEEncerrarAsync(Guid propostaId, string sentido)
    {
        await LerAsync(VotarAsync(Presidencia, propostaId, sentido), HttpStatusCode.Created);
        await LerAsync(VotarAsync(Integrante, propostaId, sentido), HttpStatusCode.Created);
        await LerAsync(EncerrarAsync(Presidencia, propostaId), HttpStatusCode.Created);
    }

    /// <summary>O processo escolhe um motivo para a decisão contestada; devolve o identificador dele no cadastro.</summary>
    internal async Task<Guid> EscolherMotivoAsync(SentidoDoMotivo sentido = SentidoDoMotivo.Favoravel)
    {
        MotivoDeDecisao motivo = MotivoFicticioDeTeste.Novo(Julgamento.TipoDeDecisao, sentido);
        MotivoDeDecisaoDoProcesso escolhido = MotivoFicticioDeTeste.EscolhidoPara(Julgamento, motivo);
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.AddRange(motivo, escolhido);
        await banco.SaveChangesAsync();
        return escolhido.MotivoDeDecisaoOrigemId;
    }

    /// <summary>O julgamento como está gravado.</summary>
    internal async Task<JulgamentoDeRecurso> JulgamentoGravadoAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        return await LerAsync(escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>());
    }

    internal async Task<string> DecifrarAsync(TextoSensivelCifrado cifrado)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        TextoSensivel texto = await escopo.ServiceProvider.GetRequiredService<ICifradorDeTextoSensivel>().DecifrarAsync(cifrado, CancellationToken.None);
        return texto.ParaTexto();
    }

    /// <summary>Encaminha o julgamento à banca da etapa, direto no banco.</summary>
    internal async Task EncaminharAOutraBancaAsync()
    {
        Guid outra = (await Processo.BancaDaEtapaAsync()).BancaId;
        await GravarAsync(julgamento => julgamento.Encaminhar(outra, Processo.VersaoId, DateTimeOffset.UtcNow).ValorEsperado());
    }

    /// <summary>A última proposta, como está gravada.</summary>
    internal async Task<PropostaDoJulgamento> PropostaGravadaAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        return (await LerAsync(escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>())).PropostaAtual!;
    }

    internal Task<HttpResponseMessage> ConsultarAsync(DesignacaoNaBanca quem) => EnviarAsync(HttpMethod.Get, Rota, quem);

    /// <summary>A lista de julgamentos da banca, vista pela pessoa informada.</summary>
    internal Task<HttpResponseMessage> ListarAsync(DesignacaoNaBanca quem) =>
        EnviarAsync(HttpMethod.Get, Rota[..Rota.LastIndexOf('/')], quem);

    internal Task<HttpResponseMessage> ListarPessoasQuePodemReceberAsync(DesignacaoNaBanca quem) =>
        EnviarAsync(HttpMethod.Get, $"{Rota}/pessoas-que-podem-receber", quem);

    internal Task<HttpResponseMessage> AssumirAsync(DesignacaoNaBanca quem, string? chave = null) =>
        EnviarAsync(HttpMethod.Post, $"{Rota}/assuncao", quem, chave: chave);

    internal Task<HttpResponseMessage> AtribuirAsync(DesignacaoNaBanca quem, Guid? designacaoId, Guid? atribuicaoVistaId = null,
        string? justificativa = Justificativa, string? chave = null) =>
        EnviarAsync(HttpMethod.Post, $"{Rota}/atribuicoes", quem, new { designacaoId, atribuicaoVistaId, justificativa }, chave);

    internal Task<HttpResponseMessage> RegistrarPropostaAsync(DesignacaoNaBanca quem, object? corpo = null, string? chave = null) =>
        EnviarAsync(HttpMethod.Post, $"{Rota}/propostas", quem, corpo ?? new { }, chave);

    internal Task<HttpResponseMessage> VotarAsync(DesignacaoNaBanca quem, Guid propostaId, string sentido, string? chave = null) =>
        EnviarAsync(HttpMethod.Post, $"{Rota}/propostas/{propostaId}/votos", quem, new { sentido }, chave);

    internal Task<HttpResponseMessage> EncerrarAsync(DesignacaoNaBanca quem, Guid propostaId) =>
        EnviarAsync(HttpMethod.Post, $"{Rota}/propostas/{propostaId}/encerramento", quem);

    internal Task<HttpResponseMessage> DevolverAsync(DesignacaoNaBanca quem, Guid propostaId, string? justificativa = Justificativa) =>
        EnviarAsync(HttpMethod.Post, $"{Rota}/propostas/{propostaId}/devolucao", quem, new { justificativa });

    internal Task<HttpResponseMessage> DecidirAsync(DesignacaoNaBanca quem, Guid propostaId, Guid? motivoId,
        string? justificativa = Justificativa, string? chave = null, IReadOnlyList<string>? itensDoEdital = null) =>
        EnviarAsync(HttpMethod.Post, $"{Rota}/decisao", quem, new { propostaId, motivoId, justificativa, itensDoEdital }, chave);

    internal async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, DesignacaoNaBanca quem, object? corpo = null, string? chave = null,
        WebApplicationFactory<HostAssemblyMarker>? api = null)
    {
        using HttpClient cliente = (api ?? _fixture.Factory).CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.RelativeOrAbsolute));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, quem.Pessoa.ContaId);
        if (metodo == HttpMethod.Post) { pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString()); }
        if (corpo is not null) { pedido.Content = JsonContent.Create(corpo); }
        return await cliente.SendAsync(pedido);
    }

    internal static async Task<JsonElement> LerAsync(Task<HttpResponseMessage> envio, HttpStatusCode esperado)
    {
        using HttpResponseMessage resposta = await envio;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(esperado, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        return documento.RootElement.Clone();
    }

    /// <summary>Confere que o pedido foi recusado com o status e o código, como primeira causa.</summary>
    internal static async Task ExigirRecusaAsync(Task<HttpResponseMessage> envio, HttpStatusCode status, string codigo) =>
        (await LerAsync(envio, status)).GetProperty("code").GetString().Should().Be(codigo);

    /// <summary>Os códigos de todas as recusas da resposta, na ordem.</summary>
    internal static IEnumerable<string?> Codigos(JsonElement recusa) =>
        recusa.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("code").GetString());

    public ValueTask DisposeAsync() => Processo.DisposeAsync();

    private async Task<T> GravarAsync<T>(Func<JulgamentoDeRecurso, T> ato)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        IJulgamentosDeRecurso julgamentos = escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>();
        JulgamentoDeRecurso julgamento = await LerAsync(julgamentos);
        T gravado = ato(julgamento);
        await julgamentos.PrepararGravacaoAsync(julgamento);
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return gravado;
    }

    private async Task<JulgamentoDeRecurso> LerAsync(IJulgamentosDeRecurso julgamentos) =>
        (await julgamentos.ObterAsync(Processo.ProcessoId, Banca.BancaId, Julgamento.Id))!;
}
