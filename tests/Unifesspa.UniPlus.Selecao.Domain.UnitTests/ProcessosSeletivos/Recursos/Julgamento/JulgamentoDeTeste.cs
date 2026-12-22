namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um julgamento encaminhado a uma banca de três integrantes, com a presidência, a vice-presidência, um integrante e um
/// suplente. O prazo de recurso termina no dia 1.
/// </summary>
internal sealed class JulgamentoDeTeste
{
    internal const int FimDoPrazo = 1;

    /// <summary>Quórum 2, maioria simples, e a presidência encerra e desempata.</summary>
    internal static readonly RegraDeDeliberacao PresidenciaEncerra = Regra(2, EncerramentoDaVotacao.PresidenciaNoQuorum);

    internal static readonly RegraDeDeliberacao PresidenciaEncerraComQuorumDeTres = Regra(3, EncerramentoDaVotacao.PresidenciaNoQuorum);

    internal static readonly RegraDeDeliberacao TodosVotam = Regra(3, EncerramentoDaVotacao.TodosOsTitulares);

    /// <summary>A forma das bancas de recurso que desempatam por nova votação: todos votam, por maioria absoluta.</summary>
    internal static readonly RegraDeDeliberacao TodosVotamComNovaVotacao = RegrasEVotosDeTeste.Criar(
        ModoDeDeliberacao.ColegiadaComVotacao, 3,
        new(3, CriterioDeVotacao.MaioriaAbsoluta.Codigo(), DesempateDaVotacao.NovaVotacao.Codigo(), EncerramentoDaVotacao.TodosOsTitulares.Codigo(), null),
        temVicePresidente: true);

    private readonly RegraDeDeliberacao _regra;

    internal JulgamentoDeTeste(RegraDeDeliberacao? regra = null)
    {
        _regra = regra ?? PresidenciaEncerra;
        Presidencia = Banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Banca.Titular("integrante");
        Suplente = Banca.Suplente("suplente");
        Julgamento.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), null, BancaDeTeste.Dia(FimDoPrazo));
    }

    internal BancaDeTeste Banca { get; } = new();
    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }
    internal DesignacaoNaBanca Integrante { get; }
    internal DesignacaoNaBanca Suplente { get; }
    internal JulgamentoDeRecurso Julgamento { get; } = Aberto();

    internal static AutoriaDoRegistro Autoria => new("conta-de-teste", "Pessoa de Teste", BancaDeTeste.Dia(FimDoPrazo));

    internal static JulgamentoDeRecurso Aberto() => JulgamentoDeRecurso.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(),
        DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), TipoMotivoDeDecisao.Classificacao, null, null), BancaDeTeste.Dia(0));

    internal PropostaDoJulgamento Propor() => Julgamento.Propor(true, Autoria).Value!;

    internal Result<VotoDoJulgamento> Votar(DesignacaoNaBanca quem, SentidoDoMotivo? sentido, int dia = 2, bool impedida = false, Guid? propostaId = null) =>
        Julgamento.Votar(Atuacao(quem, dia, impedida), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7(), sentido);

    internal Result<VotacaoDoJulgamento> Encerrar(DesignacaoNaBanca quem, int dia = 2, bool impedida = false, Guid? propostaId = null) =>
        Julgamento.Encerrar(Atuacao(quem, dia, impedida), propostaId ?? Julgamento.PropostaAtual?.Id ?? Guid.CreateVersion7());

    /// <summary>Quem vota pelo lugar e com qual sentido, nos votos que contam.</summary>
    internal IEnumerable<(Guid LugarId, string Conta, SentidoDoMotivo? Sentido)> VotosQueContam =>
        Julgamento.PropostaAtual!.VotosRegistrados.QueContam.Select(voto => (voto.LugarId, voto.RegistradoPorContaId, voto.Sentido));

    private AtuacaoNoJulgamento Atuacao(DesignacaoNaBanca quem, int dia, bool impedida) =>
        new(quem.Pessoa, Banca.LugaresNoDia(dia), _regra, BancaDeTeste.Dia(FimDoPrazo), impedida, BancaDeTeste.Dia(dia));

    private static RegraDeDeliberacao Regra(int quorum, EncerramentoDaVotacao encerramento) => RegrasEVotosDeTeste.Criar(
        ModoDeDeliberacao.ColegiadaComVotacao, 3,
        new(quorum, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(), encerramento.Codigo(), null),
        temVicePresidente: true);
}
