namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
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

/// <summary>
/// Um recurso apresentado e a banca que o julga, com cada ato praticado em um contexto próprio, como em requisições separadas.
/// A presidência encerra a votação com dois votos dos três integrantes.
/// </summary>
internal sealed class CenarioDoJulgamentoEmCurso
{
    internal static readonly TextoSensivelCifrado JustificativaCifrada = TextoSensivelCifrado.Reidratar([1, 2, 3]);
    private const string Justificativa = "Justificativa fictícia.";
    private static readonly PessoaDaBanca Autora = new("emissor", "autora");

    private readonly Func<UniPlusDbContext> _criarContexto;
    private readonly IUniPlusEncryptionService _cifra;
    private readonly IUniPlusBlindIndexService _indice;
    private readonly CenarioDoRecursoGravado? _recurso;
    private readonly PrazoDeRecurso _prazo;
    private readonly RecursoApresentado _apresentado;

    private CenarioDoJulgamentoEmCurso(InscricaoDbFixture fixture, CenarioDoRecursoGravado recurso, RecursoApresentado apresentado,
        SentidoDoMotivo sentidoDoMotivo)
    {
        (_criarContexto, _cifra, _indice, _recurso, _prazo, _apresentado) =
            (fixture.CreateDbContext, fixture.Encryption, fixture.BlindIndex, recurso, recurso.Prazo, apresentado);
        Presidencia = Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Titular("integrante", FuncaoNaBanca.Integrante);
        Motivo = MotivoFicticioDeTeste.Novo(apresentado.Decisoes[0].TipoDeDecisao, sentidoDoMotivo);
    }

    private CenarioDoJulgamentoEmCurso(Func<UniPlusDbContext> criarContexto, IUniPlusEncryptionService cifra,
        IUniPlusBlindIndexService indice, PrazoDeRecurso prazo, RecursoApresentado apresentado, SentidoDoMotivo? sentido = null)
    {
        (_criarContexto, _cifra, _indice, _prazo, _apresentado) = (criarContexto, cifra, indice, prazo, apresentado);
        Presidencia = Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Titular("integrante", FuncaoNaBanca.Integrante);
        Motivo = MotivoFicticioDeTeste.Novo(apresentado.Decisoes[0].TipoDeDecisao, sentido ?? SentidoQueSeDecide(apresentado.Decisoes[0].TipoDeDecisao));
    }

    internal Guid BancaId { get; } = Guid.CreateVersion7();
    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }
    internal DesignacaoNaBanca Integrante { get; }
    internal MotivoDeDecisao Motivo { get; }
    internal RecursoApresentado Apresentado => _apresentado;

    /// <summary>Os itens do edital que a decisão cita; só a desfavorável os admite.</summary>
    internal IReadOnlyList<string> ItensDoEdital { get; set; } = [];

    private DateTimeOffset FimDoPrazo => _prazo.FimExclusivo;

    private CenarioDoRecursoGravado Recurso => _recurso
        ?? throw new InvalidOperationException("Este cenário não foi montado sobre a base dos recursos gravados.");

    internal static async Task<CenarioDoJulgamentoEmCurso> CriarAsync(Func<UniPlusDbContext> criarContexto,
        IUniPlusEncryptionService cifra, IUniPlusBlindIndexService indice, PrazoDeRecurso prazo, InscricaoDoRecurso inscricao, Guid fase)
        => await CriarParaDecisaoAsync(criarContexto, cifra, indice, prazo, inscricao,
            DecisaoContestada.Criar(LugarDaDecisao.DaFase(fase), TipoMotivoDeDecisao.Classificacao, alvo: null, chamadaId: null));

    internal static async Task<CenarioDoJulgamentoEmCurso> CriarParaDecisaoAsync(Func<UniPlusDbContext> criarContexto,
        IUniPlusEncryptionService cifra, IUniPlusBlindIndexService indice, PrazoDeRecurso prazo, InscricaoDoRecurso inscricao,
        DecisaoContestada contestada, SentidoDoMotivo? sentido = null)
    {
        RecursoApresentado apresentado = RecursoApresentado.Criar(prazo, inscricao, CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, contestada), prazo.InicioDaAdmissao);
        CenarioDoJulgamentoEmCurso cenario = new(criarContexto, cifra, indice, prazo, apresentado, sentido);
        await using UniPlusDbContext contexto = criarContexto();
        await new RecursosApresentadosRepository(contexto, cifra, indice).AdicionarAsync(apresentado);
        await contexto.SaveChangesAsync();
        await contexto.Database.ExecuteSqlRawAsync(cenario.InserirBanca());
        contexto.Add(cenario.Motivo);
        await contexto.SaveChangesAsync();
        return cenario;
    }

    /// <summary>
    /// O recurso contra a decisão do tipo informado e a banca já gravados, ainda sem julgamento, com um motivo do cadastro no
    /// sentido em que a banca vai decidir.
    /// </summary>
    internal static async Task<CenarioDoJulgamentoEmCurso> CriarAsync(
        InscricaoDbFixture fixture, TipoMotivoDeDecisao tipo, SentidoDoMotivo? sentidoDoMotivo = null, Guid? chamadaId = null)
    {
        CenarioDoRecursoGravado recurso = await CenarioDoRecursoGravado.CriarAsync(fixture);
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), tipo, alvo: null, chamadaId);
        RecursoApresentado apresentado = await recurso.GravarAsync(CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, contestada));
        CenarioDoJulgamentoEmCurso cenario = new(fixture, recurso, apresentado, sentidoDoMotivo ?? SentidoQueSeDecide(tipo));
        await recurso.ExecutarAsync(cenario.InserirBanca());
        await using UniPlusDbContext contexto = recurso.CriarContexto();
        contexto.Add(cenario.Motivo);
        await contexto.SaveChangesAsync();
        return cenario;
    }

    // Onde dar razão não basta para melhorar o resultado, o deferimento exige correção de nota, que o cenário não faz.
    private static SentidoDoMotivo SentidoQueSeDecide(TipoMotivoDeDecisao tipo) =>
        tipo is TipoMotivoDeDecisao.Classificacao or TipoMotivoDeDecisao.GabaritoDaProva or TipoMotivoDeDecisao.NotaDaEtapa
            ? SentidoDoMotivo.Desfavoravel
            : SentidoDoMotivo.Favoravel;

    internal UniPlusDbContext CriarContexto() => _criarContexto();

    internal JulgamentosDeRecursoRepository Repositorio(UniPlusDbContext contexto) => new(contexto, _cifra, _indice);

    internal Task ExecutarAsync(string sql) => Recurso.ExecutarAsync(sql);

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

    /// <summary>Abre o julgamento e o leva até a decisão, com dois votos no sentido do motivo.</summary>
    internal async Task<Guid> AbrirEDecidirAsync()
    {
        Guid id = await AbrirAsync();
        await PraticarAsync(id, Propor);
        await PraticarAsync(id, julgamento => Votar(julgamento, Presidencia, Motivo.Sentido));
        await PraticarAsync(id, julgamento => Votar(julgamento, Integrante, Motivo.Sentido));
        await PraticarAsync(id, Encerrar);
        await PraticarAsync(id, Decidir);
        return id;
    }

    /// <summary>A mesma inscrição recorre da mesma decisão em outro prazo.</summary>
    internal async Task<RecursoApresentado> RecorrerEmOutroPrazoAsync() => await (await Recurso.EmOutroPrazoAsync())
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
        (await repositorio.ObterAsync(_apresentado.ProcessoSeletivoId, BancaId, julgamentoId))!;

    internal Result<EncaminhamentoDoRecurso> Encaminhar(JulgamentoDeRecurso julgamento) =>
        Aceito(julgamento.Encaminhar(BancaId, _prazo.VersaoConfiguracaoId, FimDoPrazo));

    internal void Propor(JulgamentoDeRecurso julgamento) => Aceito(julgamento.Propor(Atuacao(Presidencia)));

    internal void Votar(JulgamentoDeRecurso julgamento, DesignacaoNaBanca quem, SentidoDoMotivo sentido) =>
        Aceito(julgamento.Votar(Atuacao(quem), julgamento.PropostaAtual!.Id, sentido));

    internal void Encerrar(JulgamentoDeRecurso julgamento) =>
        Aceito(julgamento.Encerrar(Atuacao(Presidencia), julgamento.PropostaAtual!.Id));

    internal void Devolver(JulgamentoDeRecurso julgamento) =>
        Aceito(julgamento.Devolver(Atuacao(Presidencia), julgamento.PropostaAtual!.Id, Justificativa, JustificativaCifrada));

    internal void Decidir(JulgamentoDeRecurso julgamento) => Aceito(julgamento.Decidir(
        Atuacao(Presidencia), new(julgamento.PropostaAtual!.Id, Motivo.Id, Justificativa, ItensDoEdital),
        new([MotivoFicticioDeTeste.EscolhidoPara(julgamento, Motivo)], false), JustificativaCifrada));

    internal void DecidirPorFaltaDeEnvio(JulgamentoDeRecurso julgamento, MotivoDeDecisao motivo)
    {
        MotivoDeDecisaoDoProcesso escolhido = MotivoFicticioDeTeste.EscolhidoPara(julgamento, motivo);
        Aceito(julgamento.Decidir(Atuacao(Presidencia), new(julgamento.PropostaAtual!.Id, null, Justificativa) { Sentido = SentidoDoMotivo.Desfavoravel },
            new([escolhido], true), JustificativaCifrada));
    }

    private static Result<T> Aceito<T>(Result<T> resultado)
    {
        resultado.IsSuccess.Should().BeTrue("o ato foi recusado com {0}", resultado.Error?.Code);
        return resultado;
    }

    private AtuacaoNoJulgamento Atuacao(DesignacaoNaBanca quem)
    {
        ComposicaoDaBanca composicao = new(BancaId, [Presidencia, Vice, Integrante], []);
        return new(new(quem.Pessoa, LugaresDaBanca.Em(composicao, FimDoPrazo), Regra(), Instante: FimDoPrazo),
            new(FimDoPrazo, DocumentosPorConcluir: 0));
    }

    internal static RegraDeDeliberacao Regra() => RegraDeDeliberacao.Criar(new(
        ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), Integrantes: 3, Suplentes: 0,
        new(2, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null),
        TemVicePresidente: true)).Value!;

    private DesignacaoNaBanca Titular(string conta, FuncaoNaBanca funcao)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(BancaId, new("emissor", conta), TitularidadeNaBanca.Titular, funcao, FimDoPrazo.AddDays(-1));
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), Autora, FimDoPrazo.AddDays(-1));
        return designacao;
    }

    // O banco só aceita, sem a declaração dela na fase ou na etapa, a banca já retirada; e só aceita designação antes da retirada.
    private string InserirBanca() => $"""
        INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado)
        VALUES ('{BancaId}', '{_apresentado.ProcessoSeletivoId}', 'banca_de_recurso', 'FASE', false);
        INSERT INTO selecao.designacoes_na_banca
            (id, banca_id, pessoa_emissor, pessoa_conta_id, titularidade, funcao_na_banca, vigente_de, created_at)
        VALUES {string.Join(", ", new[] { Presidencia, Vice, Integrante }.Select(LinhaDaDesignacao))};
        UPDATE selecao.bancas SET retirada_na_versao = 1 WHERE id = '{BancaId}';
        """;

    private string LinhaDaDesignacao(DesignacaoNaBanca designacao) =>
        $"('{designacao.Id}', '{BancaId}', '{designacao.Pessoa.Emissor}', '{designacao.Pessoa.ContaId}', 'TITULAR', '{designacao.FuncaoNaBanca.Codigo()}', now(), now())";
}
