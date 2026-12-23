namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os votos de uma banca de três integrantes, com a presidência, a vice-presidência, um integrante e um suplente. As datas são
/// contadas em dias.
/// </summary>
internal sealed class VotacaoDeTeste
{
    /// <summary>Quórum 2, maioria simples, e a presidência encerra e desempata.</summary>
    internal static readonly RegraDeDeliberacao PresidenciaEncerra = Regra(2, EncerramentoDaVotacao.PresidenciaNoQuorum);

    internal static readonly RegraDeDeliberacao TodosVotam = Regra(3, EncerramentoDaVotacao.TodosOsTitulares);

    private readonly List<IRegistroDeVoto> _registros = [];
    private readonly RegraDeDeliberacao _regra;

    internal VotacaoDeTeste(RegraDeDeliberacao? regra = null)
    {
        _regra = regra ?? PresidenciaEncerra;
        Presidencia = Banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        Vice = Banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        Integrante = Banca.Titular("integrante");
        Suplente = Banca.Suplente("suplente");
    }

    internal BancaDeTeste Banca { get; } = new();
    internal DesignacaoNaBanca Presidencia { get; }
    internal DesignacaoNaBanca Vice { get; }
    internal DesignacaoNaBanca Integrante { get; }
    internal DesignacaoNaBanca Suplente { get; }
    internal IReadOnlyList<IRegistroDeVoto> Registros => _registros;

    /// <summary>Quem vota pelo lugar e com qual sentido, nos votos que contam.</summary>
    internal IEnumerable<(Guid LugarId, string Conta, SentidoDoMotivo? Sentido)> VotosQueContam =>
        VotosDaVotacao.QueContam(Registros).Select(static voto => (voto.LugarId, voto.RegistradoPorContaId, voto.Sentido));

    internal AtuacaoNaVotacao Atuacao(DesignacaoNaBanca quem, int dia = 2) =>
        new(quem.Pessoa, Banca.LugaresNoDia(dia), _regra, BancaDeTeste.Dia(dia));

    internal LugarDeVoto? LugarDe(DesignacaoNaBanca quem, int dia = 2) => VotosDaVotacao.LugarDe(Registros, Atuacao(quem, dia));

    internal ConflitoNoLugar Conflito(DesignacaoNaBanca quem, SentidoDoMotivo sentido, int dia = 2) =>
        VotosDaVotacao.ConflitoEm(Registros, LugarDe(quem, dia)!, quem.Pessoa, sentido);

    /// <summary>Registra um voto aceito e devolve o registro do voto, que é o último dos acrescentados.</summary>
    internal IRegistroDeVoto Votar(DesignacaoNaBanca quem, SentidoDoMotivo sentido, int dia = 2)
    {
        ConflitoNoLugar conflito = Conflito(quem, sentido, dia);
        if (conflito != ConflitoNoLugar.Nenhum) { throw new InvalidOperationException($"O voto não seria aceito: {conflito}."); }

        _registros.AddRange(VotosDaVotacao.RegistrosDoVoto(Registros, Atuacao(quem, dia), sentido)
            .Select(static novo => new RegistroDeVotoDeTeste(novo)));
        return _registros[^1];
    }

    internal ResultadoDaContagem Contar(DesignacaoNaBanca quem, int dia = 2) => VotosDaVotacao.Contar(Registros, Atuacao(quem, dia));

    /// <summary>A função, os votos registrados e os que faltam em cada uma.</summary>
    internal IEnumerable<(FuncaoNaBanca Funcao, int Registrados, int Faltam)> VotosPorFuncao(int dia = 2, bool aberta = true) =>
        VotosDaVotacao.PorFuncao(Registros, Atuacao(Integrante, dia), aberta)
            .Select(static votos => (votos.Funcao, votos.Registrados, votos.Faltam));

    private static RegraDeDeliberacao Regra(int quorum, EncerramentoDaVotacao encerramento) => RegrasEVotosDeTeste.Criar(
        ModoDeDeliberacao.ColegiadaComVotacao, 3,
        new(quorum, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(), encerramento.Codigo(), null),
        temVicePresidente: true);
}
