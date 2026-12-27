namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um julgamento encaminhado a uma banca de três integrantes, com a presidência, a vice-presidência, um integrante e um
/// suplente. O prazo de recurso termina no dia 1. Sem tipo informado, a decisão contestada é a da análise documental, em que a
/// proposta melhora o resultado; na da classificação ela não melhora. Onde uma só pessoa decide, o edital declara que o
/// avaliador escolhe o que julga, e o recurso nasce livre.
/// </summary>
internal sealed class JulgamentoDeTeste
{
    internal const int FimDoPrazo = 1;
    internal const string Justificativa = "Justificativa de teste.";

    internal static readonly TextoSensivelCifrado JustificativaCifrada = TextoSensivelCifrado.Reidratar([1]);

    internal static readonly DistribuicaoDosCadastrosDaBanca EscolhaDoAvaliador = Distribuicao("ESCOLHA_DO_AVALIADOR");

    /// <summary>Quórum 2, maioria simples, e a presidência encerra e desempata.</summary>
    internal static readonly RegraDeDeliberacao PresidenciaEncerra = Regra(2, EncerramentoDaVotacao.PresidenciaNoQuorum);

    internal static readonly RegraDeDeliberacao PresidenciaEncerraComQuorumDeTres = Regra(3, EncerramentoDaVotacao.PresidenciaNoQuorum);

    internal static readonly RegraDeDeliberacao TodosVotam = Regra(3, EncerramentoDaVotacao.TodosOsTitulares);

    /// <summary>Quórum 2, maioria simples, a presidência encerra e o empate manda votar de novo.</summary>
    internal static readonly RegraDeDeliberacao EmpateExigeNovaVotacao =
        Regra(2, EncerramentoDaVotacao.PresidenciaNoQuorum, DesempateDaVotacao.NovaVotacao);

    /// <summary>Os três votam: quórum 3, e o empate, que três votos não formam, mandaria votar de novo.</summary>
    internal static readonly RegraDeDeliberacao QuorumDeTresComNovaVotacao =
        Regra(3, EncerramentoDaVotacao.PresidenciaNoQuorum, DesempateDaVotacao.NovaVotacao);

    /// <summary>Ato individual sem votação: uma só pessoa decide o recurso.</summary>
    internal static readonly RegraDeDeliberacao UmaSoPessoaDecide = RegrasEVotosDeTeste.Criar(
        ModoDeDeliberacao.AtoIndividual, 3, new(null, null, null, null, null), temVicePresidente: true);

    /// <summary>A mesma forma em uma banca sem número fixo de titulares.</summary>
    internal static readonly RegraDeDeliberacao UmaSoPessoaDecideComFaixa = RegraDeDeliberacao.Criar(new(
        ModoDeDeliberacao.AtoIndividual.Codigo(), Integrantes: null, Suplentes: 1, new(null, null, null, null, null), new(2, 3),
        TemVicePresidente: true)).Value!;

    private readonly RegraDeDeliberacao _regra;

    internal JulgamentoDeTeste(RegraDeDeliberacao? regra = null, TipoMotivoDeDecisao tipo = TipoMotivoDeDecisao.AnaliseDocumental)
    {
        _regra = regra ?? PresidenciaEncerra;
        Julgamento = Aberto(tipo);
        Presidencia = Banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Banca.Titular("integrante");
        Suplente = Banca.Suplente("suplente");
        Julgamento.Encaminhar(Banca.Id, Guid.CreateVersion7(), BancaDeTeste.Dia(FimDoPrazo));
    }

    internal BancaDeTeste Banca { get; } = new();
    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }
    internal DesignacaoNaBanca Integrante { get; }
    internal DesignacaoNaBanca Suplente { get; }
    internal JulgamentoDeRecurso Julgamento { get; }

    /// <summary>Quantos documentos reenviados esperam o reexame nos próximos atos.</summary>
    internal int DocumentosPorConcluir { get; set; }

    internal static JulgamentoDeRecurso Aberto(TipoMotivoDeDecisao tipo = TipoMotivoDeDecisao.Classificacao) => JulgamentoDeRecurso.Abrir(
        Guid.CreateVersion7(), Guid.CreateVersion7(), DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), tipo, null, null),
        BancaDeTeste.Dia(0));

    internal static DistribuicaoDosCadastrosDaBanca Distribuicao(string? forma) =>
        DistribuicaoDosCadastrosDaBanca.Criar(null, forma, "banca").Value!;

    internal PropostaDoJulgamento Propor(DesignacaoNaBanca? quem = null) => RegistrarProposta(quem: quem).Value!;

    /// <summary>
    /// Sem a pessoa informada, quem registra é a presidência; sem dia informado, no instante em que o prazo de recurso termina.
    /// </summary>
    internal Result<PropostaDoJulgamento> RegistrarProposta(int dia = FimDoPrazo, DesignacaoNaBanca? quem = null) =>
        Julgamento.Propor(Atuacao(quem ?? Presidencia, dia));

    internal Result<AtribuicaoDoJulgamento> Assumir(DesignacaoNaBanca quem, DistribuicaoDosCadastrosDaBanca? distribuicao = null) =>
        Julgamento.Assumir(Atuacao(quem) with { Distribuicao = distribuicao ?? EscolhaDoAvaliador });

    /// <summary>A presidência passa o recurso, informando a atribuição que viu; sem informá-la, a que vale.</summary>
    internal Result<AtribuicaoDoJulgamento> Atribuir(DesignacaoNaBanca destino, Guid? vistaId = null, bool viuLivre = false) =>
        Julgamento.Atribuir(Atuacao(Presidencia), destino, viuLivre ? null : vistaId ?? Julgamento.AtribuicaoVigente?.Id,
            JustificativaCifrada);

    /// <summary>A presidência e o integrante votam no mesmo sentido, e a presidência encerra.</summary>
    internal void EncerrarVotacao(SentidoDoMotivo sentido)
    {
        Votar(Presidencia, sentido);
        Votar(Integrante, sentido);
        Encerrar(Presidencia).IsSuccess.Should().BeTrue();
    }

    /// <summary>Uma proposta votada favoravelmente e deferida; só serve ao tipo de decisão em que a proposta melhora.</summary>
    internal DecisaoDeRecurso Concluir()
    {
        Propor();
        EncerrarVotacao(SentidoDoMotivo.Favoravel);
        MotivoDeDecisaoDoProcesso motivo = Motivo(SentidoDoMotivo.Favoravel);
        return Decidir(Pedido(motivo), [motivo]).Value!;
    }

    /// <summary>Um motivo que o processo escolheu; sem tipo e lugar informados, é o da decisão contestada.</summary>
    internal MotivoDeDecisaoDoProcesso Motivo(SentidoDoMotivo sentido, TipoMotivoDeDecisao? tipo = null, LugarDaDecisao? lugar = null) =>
        MotivoDeDecisaoDoProcesso.Copiar(Julgamento.ProcessoSeletivoId, lugar ?? Julgamento.Contestada.Lugar,
            ProcessoParaMotivos.Motivo(tipo ?? Julgamento.Contestada.TipoDeDecisao, "MOTIVO_DE_TESTE", sentido), versaoDeEntrada: 1, justificativa: null);

    internal PedidoDeDecisao Pedido(MotivoDeDecisaoDoProcesso? motivo, string? justificativa = Justificativa) =>
        new(Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7(), motivo?.MotivoDeDecisaoOrigemId, justificativa);

    /// <summary>Sem a pessoa informada, quem decide é a presidência.</summary>
    internal Result<DecisaoDeRecurso> Decidir(
        PedidoDeDecisao pedido, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos, int dia = 2, DesignacaoNaBanca? quem = null) =>
        Julgamento.Decidir(Atuacao(quem ?? Presidencia, dia), pedido, new(motivos, false), JustificativaCifrada);

    internal Result<DevolucaoDaProposta> Devolver(
        string? justificativa = Justificativa, int dia = 2, Guid? propostaId = null, DesignacaoNaBanca? quem = null) =>
        Julgamento.Devolver(Atuacao(quem ?? Presidencia, dia), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7(),
            justificativa, JustificativaCifrada);

    internal Result<VotoDoJulgamento> Votar(DesignacaoNaBanca quem, SentidoDoMotivo? sentido, int dia = 2, Guid? propostaId = null) =>
        Julgamento.Votar(Atuacao(quem, dia), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7(), sentido);

    internal Result<VotacaoDoJulgamento> Encerrar(DesignacaoNaBanca quem, int dia = 2, Guid? propostaId = null) =>
        Julgamento.Encerrar(Atuacao(quem, dia), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7());

    internal AndamentoDaVotacao? Andamento(int dia = 2) => Julgamento.AndamentoPara(Atuacao(Integrante, dia));

    internal IEnumerable<string> Impedimentos(DesignacaoNaBanca quem, int dia = 2) =>
        Julgamento.ImpedimentosDoEncerramento(Atuacao(quem, dia)).Select(static recusa => recusa.Error.Code);

    internal ParticipacaoNaVotacao Participacao(DesignacaoNaBanca quem, int dia = 2) => Julgamento.ParticipacaoDe(Atuacao(quem, dia));

    /// <summary>Quem vota pelo lugar e com qual sentido, nos votos que contam.</summary>
    internal IEnumerable<(Guid LugarId, string Conta, SentidoDoMotivo? Sentido)> VotosQueContam =>
        VotosDaVotacao.QueContam(Julgamento.PropostaAtual!.Votos).Select(voto => (voto.LugarId, voto.RegistradoPorContaId, voto.Sentido));

    internal AtuacaoNoJulgamento Atuacao(DesignacaoNaBanca quem, int dia = FimDoPrazo) =>
        new(new(quem.Pessoa, Banca.LugaresNoDia(dia), _regra, BancaDeTeste.Dia(dia)),
            new(BancaDeTeste.Dia(FimDoPrazo), DocumentosPorConcluir))
        {
            DesignacaoDeQuemAtuaId = quem.Id,
            Distribuicao = EscolhaDoAvaliador,
        };

    private static RegraDeDeliberacao Regra(
        int quorum, EncerramentoDaVotacao encerramento, DesempateDaVotacao desempate = DesempateDaVotacao.VotoDaPresidencia) => RegrasEVotosDeTeste.Criar(
        ModoDeDeliberacao.ColegiadaComVotacao, 3,
        new(quorum, CriterioDeVotacao.MaioriaSimples.Codigo(), desempate.Codigo(), encerramento.Codigo(), null),
        temVicePresidente: true);
}
