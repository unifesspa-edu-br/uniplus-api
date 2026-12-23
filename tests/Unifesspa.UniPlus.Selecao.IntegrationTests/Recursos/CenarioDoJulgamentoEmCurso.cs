namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// Um recurso apresentado e a banca que o julga, com cada ato praticado em um contexto próprio, como em requisições separadas.
/// A presidência encerra a votação com dois votos dos três integrantes.
/// </summary>
internal sealed class CenarioDoJulgamentoEmCurso
{
    internal static readonly TextoSensivelCifrado JustificativaCifrada = TextoSensivelCifrado.Reidratar([1, 2, 3]);
    private const string Justificativa = "Justificativa fictícia.";
    private static readonly PessoaDaBanca Autora = new("emissor", "autora");

    private readonly InscricaoDbFixture _fixture;
    private readonly CenarioDoRecursoGravado _recurso;
    private readonly RecursoApresentado _apresentado;
    private readonly Guid _bancaId = Guid.CreateVersion7();

    private CenarioDoJulgamentoEmCurso(InscricaoDbFixture fixture, CenarioDoRecursoGravado recurso, RecursoApresentado apresentado)
    {
        (_fixture, _recurso, _apresentado) = (fixture, recurso, apresentado);
        Presidencia = Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Titular("integrante", FuncaoNaBanca.Integrante);
        Motivo = NovoMotivo(apresentado.Decisoes[0].TipoDeDecisao);
    }

    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }
    internal DesignacaoNaBanca Integrante { get; }
    internal MotivoDeDecisao Motivo { get; }
    internal RecursoApresentado Apresentado => _apresentado;

    private DateTimeOffset FimDoPrazo => _recurso.Prazo.FimExclusivo;

    /// <summary>O recurso contra a decisão do tipo informado e a banca já gravados, ainda sem julgamento.</summary>
    internal static async Task<CenarioDoJulgamentoEmCurso> CriarAsync(InscricaoDbFixture fixture, TipoMotivoDeDecisao tipo)
    {
        CenarioDoRecursoGravado recurso = await CenarioDoRecursoGravado.CriarAsync(fixture);
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), tipo, alvo: null, chamadaId: null);
        RecursoApresentado apresentado = await recurso.GravarAsync(CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, contestada));
        CenarioDoJulgamentoEmCurso cenario = new(fixture, recurso, apresentado);
        await recurso.ExecutarAsync(cenario.InserirBanca());
        await using UniPlusDbContext contexto = recurso.CriarContexto();
        contexto.Add(cenario.Motivo);
        await contexto.SaveChangesAsync();
        return cenario;
    }

    internal UniPlusDbContext CriarContexto() => _recurso.CriarContexto();

    internal JulgamentosDeRecursoRepository Repositorio(UniPlusDbContext contexto) => new(contexto, _fixture.Encryption, _fixture.BlindIndex);

    internal Task ExecutarAsync(string sql) => _recurso.ExecutarAsync(sql);

    /// <summary>Abre o julgamento da decisão recorrida, já encaminhado à banca, e o grava.</summary>
    internal async Task<Guid> AbrirAsync()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            _apresentado.ProcessoSeletivoId, _apresentado.InscricaoId, _apresentado.Decisoes[0].Decisao, FimDoPrazo);
        julgamento.Receber(_apresentado.Decisoes[0]);
        Encaminhar(julgamento);
        await AdicionarAsync(julgamento);
        return julgamento.Id;
    }

    /// <summary>Abre o julgamento e o leva até a decisão, com dois votos favoráveis.</summary>
    internal async Task<Guid> AbrirEDecidirAsync()
    {
        Guid id = await AbrirAsync();
        await PraticarAsync(id, julgamento => Propor(julgamento, itemMelhora: true));
        await PraticarAsync(id, julgamento => Votar(julgamento, Presidencia, SentidoDoMotivo.Favoravel));
        await PraticarAsync(id, julgamento => Votar(julgamento, Integrante, SentidoDoMotivo.Favoravel));
        await PraticarAsync(id, Encerrar);
        await PraticarAsync(id, Decidir);
        return id;
    }

    /// <summary>A mesma inscrição recorre da mesma decisão em outro prazo.</summary>
    internal async Task<RecursoApresentado> RecorrerEmOutroPrazoAsync() => await (await _recurso.EmOutroPrazoAsync())
        .GravarAsync(CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, _apresentado.Decisoes[0].Decisao));

    internal async Task AdicionarAsync(JulgamentoDeRecurso julgamento)
    {
        await using UniPlusDbContext contexto = CriarContexto();
        await Repositorio(contexto).AdicionarAsync(julgamento);
        await contexto.SaveChangesAsync();
    }

    /// <summary>Relê o julgamento em um contexto novo, pratica o ato e grava.</summary>
    internal async Task PraticarAsync(Guid julgamentoId, Action<JulgamentoDeRecurso> ato)
    {
        await using UniPlusDbContext contexto = CriarContexto();
        JulgamentosDeRecursoRepository repositorio = Repositorio(contexto);
        JulgamentoDeRecurso julgamento = await ObterAsync(repositorio, julgamentoId);
        ato(julgamento);
        await repositorio.PrepararGravacaoAsync(julgamento);
        await contexto.SaveChangesAsync();
    }

    internal static async Task ExigirChaveRepetidaAsync(Func<Task> gravar, string chave) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada((await gravar.Should().ThrowAsync<DbUpdateException>()).Which)
            .Should().Be(chave);

    internal async Task<JulgamentoDeRecurso> LerAsync(Guid julgamentoId)
    {
        await using UniPlusDbContext contexto = CriarContexto();
        return await ObterAsync(Repositorio(contexto), julgamentoId);
    }

    internal async Task<JulgamentoDeRecurso> ObterAsync(JulgamentosDeRecursoRepository repositorio, Guid julgamentoId) =>
        (await repositorio.ObterAsync(_apresentado.ProcessoSeletivoId, julgamentoId))!;

    internal Result<EncaminhamentoDoRecurso> Encaminhar(JulgamentoDeRecurso julgamento) =>
        Aceito(julgamento.Encaminhar(_bancaId, _recurso.Prazo.VersaoConfiguracaoId, null, FimDoPrazo));

    internal void Propor(JulgamentoDeRecurso julgamento, bool itemMelhora) =>
        Aceito(julgamento.Propor(itemMelhora, new AutoriaDoRegistro("conta-de-teste", "Pessoa de Teste", FimDoPrazo)));

    internal void Votar(JulgamentoDeRecurso julgamento, DesignacaoNaBanca quem, SentidoDoMotivo sentido) =>
        Aceito(julgamento.Votar(Atuacao(quem), julgamento.PropostaAtual!.Id, sentido));

    internal void Encerrar(JulgamentoDeRecurso julgamento) =>
        Aceito(julgamento.Encerrar(Atuacao(Presidencia), julgamento.PropostaAtual!.Id));

    internal void Devolver(JulgamentoDeRecurso julgamento) =>
        Aceito(julgamento.Devolver(Atuacao(Presidencia), julgamento.PropostaAtual!.Id, Justificativa, JustificativaCifrada));

    internal void Decidir(JulgamentoDeRecurso julgamento) => Aceito(julgamento.Decidir(
        Atuacao(Presidencia), new(julgamento.PropostaAtual!.Id, Motivo.Id, Justificativa), [MotivoEscolhidoPara(julgamento)], JustificativaCifrada));

    /// <summary>
    /// Inclui um voto desfavorável do integrante diretamente no banco, com <paramref name="resultado"/> dando valor às colunas
    /// <c>sentido</c>, <c>resultado_cifrado</c> e <c>resultado_hmac</c>, nessa ordem.
    /// </summary>
    internal Task IncluirVotoDoIntegranteAsync(Guid votoId, Guid propostaId, string resultado) => ExecutarAsync($"""
        INSERT INTO selecao.votos_do_julgamento (id, proposta_id, lugar_id, numero_no_lugar, designacao_de_quem_votou_id, funcao_do_voto,
            deixou_o_lugar, registrado_por_emissor, registrado_por_conta_id, registrado_em, sentido, resultado_cifrado, resultado_hmac)
        VALUES ('{votoId}', '{propostaId}', '{Integrante.Id}', 1, '{Integrante.Id}', 'INTEGRANTE',
            false, 'emissor', 'integrante', now(), {resultado});
        """);

    private static Result<T> Aceito<T>(Result<T> resultado)
    {
        resultado.IsSuccess.Should().BeTrue();
        return resultado;
    }

    /// <summary>O motivo como o processo o escolheria no rascunho, para a fase que tomou a decisão contestada.</summary>
    private MotivoDeDecisaoDoProcesso MotivoEscolhidoPara(JulgamentoDeRecurso julgamento)
    {
        LugarDaDecisao lugar = julgamento.Contestada.Lugar;
        ProcessoSeletivo rascunho = ProcessosQueCitamCadastroReaderTests.NovoProcesso($"ps-{Guid.NewGuid():N}");
        rascunho.DefinirCronogramaFases([Fase(lugar.TipoFaseOrigemId!.Value)], [], new([])).IsSuccess.Should().BeTrue();
        return Aceito(EscolhaDosMotivos.Incluir(new(rascunho, lugar, [], Motivo))).Value!.ParaOProcesso(julgamento.ProcessoSeletivoId);
    }

    private static FaseCronograma Fase(Guid tipo) => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(tipo, "ANALISE_DOCUMENTAL", OrigemDataFase.NaExecucao, false, false, true, false),
        new DecisoesDeCronogramaDaFase(1, null, null, new UnidadeResponsavelSnapshot(Guid.NewGuid(), "CEPS", "CEPS", "Centro")),
        new PublicacoesDaFase([], null), []).Value!;

    private AtuacaoNoJulgamento Atuacao(DesignacaoNaBanca quem)
    {
        ComposicaoDaBanca composicao = new(_bancaId, [Presidencia, Vice, Integrante], []);
        return new(quem.Pessoa, LugaresDaBanca.Em(composicao, FimDoPrazo), Regra(), FimDoPrazo, Impedida: false, FimDoPrazo);
    }

    private static RegraDeDeliberacao Regra() => RegraDeDeliberacao.Criar(new(
        ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), Integrantes: 3, Suplentes: 0,
        new(2, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null),
        TemVicePresidente: true)).Value!;

    private DesignacaoNaBanca Titular(string conta, FuncaoNaBanca funcao)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_bancaId, new("emissor", conta), TitularidadeNaBanca.Titular, funcao, FimDoPrazo.AddDays(-1));
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), Autora, FimDoPrazo.AddDays(-1));
        return designacao;
    }

    private static MotivoDeDecisao NovoMotivo(TipoMotivoDeDecisao tipo) => MotivoDeDecisao.Criar(new CamposDoMotivo(
        tipo.Codigo(), $"TESTE_{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício", null, SentidoDoMotivo.Favoravel)).Value!;

    // O banco só aceita, sem a declaração dela na fase ou na etapa, a banca já retirada; e só aceita designação antes da retirada.
    private string InserirBanca() => $"""
        INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado)
        VALUES ('{_bancaId}', '{_apresentado.ProcessoSeletivoId}', 'banca_de_recurso', 'FASE', false);
        INSERT INTO selecao.designacoes_na_banca
            (id, banca_id, pessoa_emissor, pessoa_conta_id, titularidade, funcao_na_banca, vigente_de, created_at)
        VALUES {string.Join(", ", new[] { Presidencia, Vice, Integrante }.Select(LinhaDaDesignacao))};
        UPDATE selecao.bancas SET retirada_na_versao = 1 WHERE id = '{_bancaId}';
        """;

    private string LinhaDaDesignacao(DesignacaoNaBanca designacao) =>
        $"('{designacao.Id}', '{_bancaId}', '{designacao.Pessoa.Emissor}', '{designacao.Pessoa.ContaId}', 'TITULAR', '{designacao.FuncaoNaBanca.Codigo()}', now(), now())";
}
