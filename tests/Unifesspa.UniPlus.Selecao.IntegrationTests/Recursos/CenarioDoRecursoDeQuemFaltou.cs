namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;

internal sealed class CenarioDoRecursoDeQuemFaltou(CascadingFixture fixture, CenarioDeDesignacaoParaAutorizacao processo,
    TipoMotivoDeDecisao materia, Guid etapa, Guid[] avaliadoras, Guid[] julgadoras) : IAsyncDisposable
{
    private Guid _inscricao;
    private Guid _chamada;
    private Guid _convocacao;
    private Guid _avaliacao;
    private Guid _participacao;
    private int _numeroDoRegistro;
    private JulgamentoDeRecurso _julgamento = null!;
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-de-teste");

    internal Guid[] Julgadoras { get; } = julgadoras;

    internal CenarioDeDesignacaoParaAutorizacao Processo => processo;

    internal Guid InscricaoId => _inscricao;
    internal Guid BancaAvaliadoraId => avaliadoras[0];
    internal VinculosDaBanca BancaAvaliadora => VinculosDaBanca.From(processo.Banca.FaseId, avaliadoras[0], etapa).ValorEsperado();
    internal VinculosDaBanca BancaDeRecurso(Guid bancaId) => VinculosDaBanca.From(processo.Banca.FaseId, bancaId, etapa).ValorEsperado();

    internal AvaliacaoDaConvocacao Avaliacao => processo.Contexto.Set<AvaliacaoDaConvocacao>().Local.Single(item => item.Id == _avaliacao);

    internal Guid UltimaPresenca { get; private set; }

    internal static async Task<CenarioDoRecursoDeQuemFaltou> CriarAsync(CascadingFixture fixture, TipoMotivoDeDecisao materia,
        bool bancaDeRecurso = false, bool comporJulgadoras = true)
    {
        // A banca de recurso da fase julgaria também o recurso da etapa; sem ela, vale o que as bancas da etapa declaram.
        ProcessoSeletivo processo = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme(
            $"Recurso de chamada {Guid.CreateVersion7()}", fase: CenarioDasFormasDeEncaminhamento.FaseEmChamadas(2, bancasDeRecurso: 0));
        (Guid etapa, Guid[] avaliadoras, Guid[] julgadoras) = DeclararEtapa(processo, materia, bancaDeRecurso);
        ProcessoSeletivoPublicacaoSeeder.Resultado publicado = await ProcessoSeletivoPublicacaoSeeder.PublicarAsync(
            () => CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), processo);
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.SobrePublicadoAsync(
            CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), publicado.ProcessoId, 3650);
        CenarioDoRecursoDeQuemFaltou cenario = new(fixture, designacoes, materia, etapa, avaliadoras, julgadoras);
        await cenario.PrepararAsync(comporJulgadoras);
        return cenario;
    }

    private static (Guid, Guid[], Guid[]) DeclararEtapa(ProcessoSeletivo processo, TipoMotivoDeDecisao materia, bool bancaDeRecurso)
    {
        TipoDeBanca tipo = materia == TipoMotivoDeDecisao.Heteroidentificacao ? TipoDeBanca.Heteroidentificacao : TipoDeBanca.AvaliacaoBiopsicossocial;
        BancaDaEtapa[] avaliadoras = [Banca("avaliadora_1", tipo), Banca("avaliadora_2", tipo)];
        BancaDaEtapa[] julgadoras = materia == TipoMotivoDeDecisao.Heteroidentificacao
            ? [Banca("recursos_etapa_1", TipoDeBanca.AnaliseDeRecursos), Banca("recursos_etapa_2", TipoDeBanca.AnaliseDeRecursos)]
            : bancaDeRecurso ? [Banca("recursos_etapa_1", TipoDeBanca.AnaliseDeRecursos)] : [];
        if (julgadoras.Length == 0) { DeclararOutraBanca(avaliadoras); }
        foreach (BancaDaEtapa banca in julgadoras) { banca.DeclararImpedimentoDeQuemAvaliou(true); }
        EtapaProcesso etapa = processo.Etapas.Single();
        etapa.DefinirBancas([.. avaliadoras, .. julgadoras]);
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
        PassosDaChamadaContestadaDeTeste.DeclararORecursoDaEtapa(processo, materia, hashDaConferencia: '8');
        return (etapa.Id, [.. avaliadoras.Select(static banca => banca.Id)], [.. julgadoras.Select(static banca => banca.Id)]);
    }

    private static void DeclararOutraBanca(BancaDaEtapa[] avaliadoras)
    {
        foreach (BancaDaEtapa banca in avaliadoras)
        {
            banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
            banca.DeclararImpedimentoDeQuemAvaliou(true);
        }
    }

    private static BancaDaEtapa Banca(string chave, TipoDeBanca tipo)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar(chave).Value!, TiposDeBancaCopiadosDeTeste.Com(tipo,
            tipo == TipoDeBanca.AnaliseDeRecursos ? PapelDaBanca.JulgaAPrimeiraInstancia : PapelDaBanca.AvaliaOMerito), BancasDeTeste.Regra());
        if (tipo != TipoDeBanca.AnaliseDeRecursos)
        {
            SessaoDaBanca sessao = SessaoDaBanca.Criar("PRESENCIAL", "Sala de teste", null, "banca").Value!;
            banca.DeclararSessaoELiberacao(sessao, null);
        }
        return banca;
    }

    private async Task PrepararAsync(bool comporJulgadoras)
    {
        foreach (Guid banca in comporJulgadoras ? (Julgadoras.Length == 0 ? avaliadoras : Julgadoras) : []) { await ComporAsync(banca); }
        _inscricao = await InscreverAsync();
        Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(processo.ProcessoId, processo.VersaoId, "fase", 1);
        _chamada = chamada.Id;
        _convocacao = (await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(processo.Contexto, chamada,
            () => ProcessoComHabilitacaoDeTeste.Grupo(Guid.CreateVersion7(), "AC"), [_inscricao])).Single();
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(_chamada, NumeroDaChamada.Criar(1).Value!, processo.ProcessoId, processo.VersaoId),
            new(_convocacao, _inscricao, "AC"), avaliadoras[0], avaliadoras[0], DateTimeOffset.UtcNow);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        _avaliacao = avaliacao.Id;
        processo.Contexto.AddRange(encaminhamento, avaliacao);
        await processo.Contexto.SaveChangesAsync();
    }

    private async Task<Guid> InscreverAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, processo.ProcessoId);
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, Guid.NewGuid().ToString("N")[..12]).ValorEsperado();
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await escopo.ServiceProvider.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(comprovante);
        await escopo.ServiceProvider.GetRequiredService<Unifesspa.UniPlus.Infrastructure.Core.Persistence.UniPlusDbContext>().SaveChangesAsync();
        return inscricao.Id;
    }

    private async Task ComporAsync(Guid bancaId)
    {
        VinculosDaBanca banca = VinculosDaBanca.From(processo.Banca.FaseId, bancaId, etapa).ValorEsperado();
        await processo.DesignarAsync(banca, new(TestAuthHandler.DefaultIssuer, $"presidencia-{Guid.NewGuid():N}"), FuncaoNaBanca.Presidencia);
        await processo.DesignarAsync(banca, new(TestAuthHandler.DefaultIssuer, $"vice-{Guid.NewGuid():N}"), FuncaoNaBanca.VicePresidencia);
        await processo.DesignarAsync(banca, new(TestAuthHandler.DefaultIssuer, $"integrante-{Guid.NewGuid():N}"), FuncaoNaBanca.Integrante);
    }

    internal async Task RegistrarAsync(SituacaoDaPresenca situacao, Guid? motivo = null)
    {
        if (_participacao == Guid.Empty) { await AgendarAsync(); }
        int numero = ++_numeroDoRegistro;
        PresencaNaSessao presenca = PresencaNaSessao.Registrar(new(_participacao, numero, situacao,
            situacao == SituacaoDaPresenca.Falta ? motivo ?? Guid.CreateVersion7() : null, numero > 1), 0,
            numero > 1 ? TextoSensivelCifrado.Reidratar([1, 2, 3]) : null, Autora, DateTimeOffset.UtcNow);
        await CifrarAsync(presenca);
        UltimaPresenca = presenca.Id;
        processo.Contexto.Add(presenca);
        await processo.Contexto.SaveChangesAsync();
    }

    private async Task CifrarAsync(PresencaNaSessao presenca)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        SituacaoGuardadaDaPresenca guarda = new(escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(),
            escopo.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>());
        await guarda.GuardarAsync(presenca, CancellationToken.None);
    }

    private async Task AgendarAsync()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        BancaNaChamada banca = new(processo.ProcessoId, avaliadoras[0], _chamada);
        SessaoPedida pedida = new(new(agora.AddDays(10), agora.AddDays(10).AddHours(1)), "Sala de teste");
        RegrasDaChamada regras = new(processo.VersaoId, FormaDaSessao.Presencial, PrimeiroDiaPermitido.DepoisDoEnvio(agora, TimeZoneInfo.Utc));
        AgendamentoConferido conferido = SessaoAgendada.ConferirAgendamento(banca, pedida, new([new(_convocacao, null)], false),
            [new(_avaliacao, _convocacao, avaliadoras[0], _chamada, null)], regras, [], agora).ValorEsperado();
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = SessaoAgendada.Agendar(conferido, null, Autora);
        _participacao = participantes.Single().Id;
        processo.Contexto.Add(sessao);
        processo.Contexto.AddRange(participantes);
        await processo.Contexto.SaveChangesAsync();
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(processo.Contexto, sessao.Id);
    }

    internal async Task RecorrerAsync()
    {
        (EtapaProcesso etapaPublicada, IdentidadeDoItemDoEdital item) = await PassosDaChamadaContestadaDeTeste.ItemComRecursoAsync(processo);
        DecisaoContestada decisao = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(etapaPublicada.Id), materia, null, _chamada);
        (_julgamento, _) = await JulgamentoComRecursoNoBanco.GravarDaInscricaoAsync(fixture.Factory.Services, processo, _inscricao, (decisao, item));
    }

    /// <summary>
    /// Grava direto no banco o ato que publica o resultado, o recurso contra ele e a ligação do resultado com o parecer, sem passar
    /// pela rota da publicação nem pela do recurso.
    /// </summary>
    internal async Task PublicarParecerERecorrerAsync(Guid parecerId)
    {
        (EtapaProcesso publicada, IdentidadeDoItemDoEdital item) = await PassosDaChamadaContestadaDeTeste.ItemComRecursoAsync(processo);
        DecisaoContestada decisao = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(publicada.Id), materia, null, _chamada);
        (JulgamentoDeRecurso julgamento, Guid ato) = await JulgamentoComRecursoNoBanco.GravarDaInscricaoAsync(
            fixture.Factory.Services, processo, _inscricao, (decisao, item));
        _julgamento = julgamento;
        processo.Contexto.Add(ResultadoDaAvaliacao.DoParecerVigente(ato, _avaliacao, parecerId));
        await processo.Contexto.SaveChangesAsync();
    }

    internal Task<MotivoDeDecisao> OferecerMotivoDaFaltaAsync() => OferecerMotivoAsync("FALTA", "A pessoa não compareceu à sessão.");

    internal async Task<MotivoDeDecisao> OferecerMotivoAsync(string prefixo, string descricao)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(materia.Codigo(),
            $"{prefixo}_{Guid.NewGuid():N}"[..30].ToUpperInvariant(), descricao, null, SentidoDoMotivo.Desfavoravel)).ValorEsperado();
        processo.Contexto.Add(motivo);
        await processo.Contexto.SaveChangesAsync();
        await processo.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao,
                subclassificacao, sentido, etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {processo.ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido, {etapa}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo.Id}
            """);
        return motivo;
    }

    internal async Task<HttpResponseMessage> ConsultarResultadoContestadoAsync()
    {
        VinculosDaBanca banca = VinculosDaBanca.From(processo.Banca.FaseId, Julgadoras[0], etapa).ValorEsperado();
        (EtapaProcesso publicada, IdentidadeDoItemDoEdital item) = await PassosDaChamadaContestadaDeTeste.ItemComRecursoAsync(processo);
        DecisaoContestada decisao = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(publicada.Id), materia, null, _chamada);
        (JulgamentoDeRecurso julgamento, Guid ato) = await JulgamentoComRecursoNoBanco.GravarDaInscricaoAsync(
            fixture.Factory.Services, processo, _inscricao, (decisao, item), banca.BancaId);
        processo.Contexto.Add(ResultadoDaAvaliacao.DaFaltaVigente(ato, _avaliacao, UltimaPresenca));
        await processo.Contexto.SaveChangesAsync();
        string conta = await PassosDaChamadaContestadaDeTeste.IncluirNaBancaDeRecursoAsync(fixture, processo, banca);
        string rota = $"{PassosDaChamadaContestadaDeTeste.RotaDoJulgamento(processo.ProcessoId, banca, julgamento.Id)}/conteudo";
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = PassosDaChamadaContestadaDeTeste.Pedido(HttpMethod.Get, rota, conta);
        return await cliente.SendAsync(pedido);
    }

    internal async Task DefinirAutomaticoAsync()
    {
        FormaEmVigor emVigor = (await ApoioDasFormasDeEncaminhamento.Repositorio(processo.Contexto, ApoioDoBloqueioDaBanca.EsperaMaxima)
            .ObterEmVigorAsync(processo.ProcessoId, [avaliadoras[0]], default))[avaliadoras[0]];
        processo.Contexto.Add(DefinicaoDaFormaDeEncaminhamento.Registrar(processo.ProcessoId, avaliadoras[0], emVigor,
            FormaDeEncaminhamento.Automatica, ApoioDasFormasDeEncaminhamento.Autora, ApoioDasFormasDeEncaminhamento.Instante));
        await processo.Contexto.SaveChangesAsync();
    }

    internal async Task<ParecerDaDecisaoContestada> ParecerAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        QuemAvaliouAPessoa leitura = new(servicos.GetRequiredService<IAvaliacoesDaConvocacaoRepository>(),
            servicos.GetRequiredService<IResultadosDasAvaliacoesRepository>(), servicos.GetRequiredService<IConvocacaoReader>(),
            servicos.GetRequiredService<IAgendaDasBancasRepository>());
        ConfiguracaoPublicada configuracao = await JulgamentoComRecursoNoBanco.EditalDaVersaoAsync(processo);
        return (await leitura.UltimoParecerAsync([new(_julgamento, processo.VersaoId, configuracao)], default))[_julgamento.Id];
    }

    internal async Task EncaminharAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(new EncaminharRecursoSemBanca(processo.ProcessoId, _julgamento.Id));
    }

    internal async Task<SituacaoDoEncaminhamentoDaChamada> SituacaoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        DistribuicaoDoRecursoDeChamada distribuicao = escopo.ServiceProvider.GetRequiredService<DistribuicaoDoRecursoDeChamada>();
        JulgamentoDeRecurso julgamento = await GravadoAsync();
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = await distribuicao.ReunirAsync([julgamento], CancellationToken.None);
        return (await distribuicao.DecidirAsync(processo.ProcessoId, reunidas, CancellationToken.None))[julgamento].Situacao;
    }

    internal async Task<JulgamentoDeRecurso> GravadoAsync()
    {
        processo.Contexto.ChangeTracker.Clear();
        return await processo.Contexto.JulgamentosDeRecurso.AsNoTracking().Include(static julgamento => julgamento.Encaminhamentos)
            .SingleAsync(julgamento => julgamento.Id == _julgamento.Id);
    }

    public ValueTask DisposeAsync() => processo.DisposeAsync();
}
